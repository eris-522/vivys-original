using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Central state machine governing Crosshair Clash: Initialization, Active Gameplay, Pause, Win/Lose conditions, and Restart.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState
    {
        Initializing,
        Playing,
        Paused,
        Terminated
    }

    public enum GameOverReason
    {
        None,
        QuotaReached,
        TimeExpired,
        HealthDepleted
    }

    public static GameManager Instance { get; private set; }

    [Header("Round Objectives & Scoring")]
    public int targetHitQuota = 10;
    public int bodyKillPoints = 10;
    public int headshotKillPoints = 20;
    public float roundDuration = 30f;

    [Header("Scene References")]
    public TimerManager timerManager;
    public UIManager uiManager;
    public PlayerController playerController;
    public MouseLook mouseLook;
    public WeaponController weaponController;
    public PlayerHealth playerHealth;
    public Transform playerSpawnPoint;
    public Transform[] targetSpawnPoints;
    public Target[] targets;
    public AmmoPickup[] ammoPickups;

    public GameState CurrentState { get; private set; } = GameState.Initializing;
    public bool IsPlaying => CurrentState == GameState.Playing;

    private int eliminations;
    private int headshots;
    private int score;
    private int shotsFired;
    private int shotsHit;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    void OnEnable()
    {
        if (timerManager != null)
        {
            timerManager.OnTimeChanged += HandleTimeChanged;
            timerManager.OnTimerExpired += HandleTimerExpired;
        }
    }

    void OnDisable()
    {
        if (timerManager != null)
        {
            timerManager.OnTimeChanged -= HandleTimeChanged;
            timerManager.OnTimerExpired -= HandleTimerExpired;
        }
    }

    void Start()
    {
        StartNewRound();
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (CurrentState == GameState.Playing)
                SetPaused(true);
            else if (CurrentState == GameState.Paused)
            {
                if (uiManager != null && uiManager.IsInGameSettingsOpen)
                    uiManager.SetInGameSettingsVisible(false);
                else if (uiManager != null && uiManager.IsInGameDifficultyOpen)
                    uiManager.SetInGameDifficultyVisible(false);
                else
                    SetPaused(false);
            }
        }
        else if (Keyboard.current.pKey.wasPressedThisFrame)
        {
            if (CurrentState == GameState.Playing)
                SetPaused(true);
            else if (CurrentState == GameState.Paused)
                SetPaused(false);
        }
        else if (Keyboard.current.oKey.wasPressedThisFrame)
        {
            if (CurrentState == GameState.Playing)
            {
                SetPaused(true);
                uiManager?.SetInGameSettingsVisible(true);
            }
            else if (CurrentState == GameState.Paused)
            {
                if (uiManager != null && uiManager.IsInGameSettingsOpen)
                    SetPaused(false);
                else
                    uiManager?.SetInGameSettingsVisible(true);
            }
        }
        else if (Keyboard.current.gKey.wasPressedThisFrame)
        {
            if (CurrentState == GameState.Playing)
            {
                SetPaused(true);
                uiManager?.SetInGameDifficultyVisible(true);
            }
            else if (CurrentState == GameState.Paused)
            {
                if (uiManager != null && uiManager.IsInGameDifficultyOpen)
                    SetPaused(false);
                else
                    uiManager?.SetInGameDifficultyVisible(true);
            }
        }

        if (CurrentState == GameState.Terminated && Keyboard.current.rKey.wasPressedThisFrame)
        {
            StartNewRound();
        }
    }

    /// <summary>
    /// Resets player, targets, pickups, timer, stats, and cursor state to begin a fresh round.
    /// </summary>
    public void StartNewRound()
    {
        CurrentState = GameState.Initializing;
        Time.timeScale = 1f;

        // Clean up any leftover enemy projectiles
        EnemyProjectile[] projectiles = FindObjectsByType<EnemyProjectile>();
        foreach (var proj in projectiles)
        {
            if (proj != null) Destroy(proj.gameObject);
        }

        eliminations = 0;
        headshots = 0;
        score = 0;
        shotsFired = 0;
        shotsHit = 0;

        targetHitQuota = GameSettings.EnemyQuota;
        roundDuration = GameSettings.GetRecommendedRoundDuration();

        if (playerSpawnPoint != null && playerController != null)
        {
            playerController.ResetToSpawn(playerSpawnPoint.position, playerSpawnPoint.rotation);
            mouseLook?.ResetLook(playerSpawnPoint.eulerAngles.y, 0f);
        }

        playerHealth?.ResetHealth();
        weaponController?.ResetWeapon(true);

        if (ammoPickups != null)
        {
            foreach (var pickup in ammoPickups)
            {
                if (pickup != null) pickup.ResetPickup();
            }
        }

        Target.SetSharedSpawnPoints(targetSpawnPoints);
        if (targets != null)
        {
            Vector3 nearestPos = playerSpawnPoint != null ? playerSpawnPoint.position : Vector3.zero;
            float bestDistSq = float.MaxValue;
            bool foundTarget = false;
            Vector3 origin = nearestPos;

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null)
                {
                    targets[i].ResetForNewRound(i);
                    float d = (targets[i].transform.position - origin).sqrMagnitude;
                    if (!foundTarget || d < bestDistSq)
                    {
                        bestDistSq = d;
                        nearestPos = targets[i].transform.position;
                        foundTarget = true;
                    }
                }
            }

            if (foundTarget)
                AudioManager.Instance?.PlayEnemySpawnAt(nearestPos);
        }

        uiManager?.HideResults();
        uiManager?.SetPauseVisible(false);
        uiManager?.UpdateScore(eliminations, targetHitQuota, score);

        CurrentState = GameState.Playing;
        SetCursorLocked(true);

        if (timerManager != null)
        {
            if (GameSettings.InfiniteTime)
            {
                timerManager.StartInfiniteTimer();
                uiManager?.UpdateTimer(-1f, true);
            }
            else
            {
                timerManager.roundDuration = roundDuration;
                timerManager.StartTimer(roundDuration);
            }
        }
    }

    /// <summary>
    /// Applies updated difficulty, quota, ammo, life, and timer preferences to the active session.
    /// </summary>
    public void ApplyLiveMatchSettings()
    {
        targetHitQuota = GameSettings.EnemyQuota;
        roundDuration = GameSettings.GetRecommendedRoundDuration();

        if (targets != null)
        {
            foreach (var target in targets)
            {
                if (target != null)
                    target.ApplyDifficultyRules(false);
            }
        }

        playerHealth?.RefreshHealthHud();
        weaponController?.ResetWeapon(false);
        uiManager?.UpdateScore(eliminations, targetHitQuota, score);

        if (timerManager != null)
        {
            if (GameSettings.InfiniteTime)
            {
                timerManager.StartInfiniteTimer();
                uiManager?.UpdateTimer(-1f, true);
            }
            else if (timerManager.isInfiniteTime)
            {
                timerManager.roundDuration = roundDuration;
                timerManager.StartTimer(roundDuration);
            }
        }
    }

    public void SetPaused(bool paused)
    {
        if (paused && CurrentState == GameState.Playing)
        {
            CurrentState = GameState.Paused;
            Time.timeScale = 0f;
            SetCursorLocked(false);
            uiManager?.SetPauseVisible(true);
        }
        else if (!paused && CurrentState == GameState.Paused)
        {
            CurrentState = GameState.Playing;
            Time.timeScale = 1f;
            SetCursorLocked(true);
            uiManager?.SetPauseVisible(false);
        }
    }

    public void RegisterShotFired()
    {
        if (CurrentState != GameState.Playing) return;
        shotsFired++;
    }

    public void RegisterShotHit(bool isHeadshot, bool eliminated)
    {
        if (CurrentState != GameState.Playing) return;
        shotsHit++;
        uiManager?.ShowHitMarker(isHeadshot, eliminated);
    }

    public void RegisterTargetEliminated(bool isHeadshot)
    {
        if (CurrentState != GameState.Playing) return;

        eliminations++;
        if (isHeadshot) headshots++;

        int points = isHeadshot ? headshotKillPoints : bodyKillPoints;
        score += points;

        uiManager?.UpdateScore(eliminations, targetHitQuota, score);
        uiManager?.ShowScorePopup(
            isHeadshot ? $"HEADSHOT +{points}" : $"+{points}",
            isHeadshot ? new Color(1f, 0.82f, 0.18f, 1f) : new Color(0.42f, 0.96f, 0.56f, 1f));

        if (eliminations >= targetHitQuota)
        {
            EndRound(true, GameOverReason.QuotaReached);
        }
    }

    public void TriggerLose(GameOverReason reason)
    {
        if (CurrentState == GameState.Terminated) return;
        EndRound(false, reason);
    }

    private void HandleTimeChanged(float remaining)
    {
        uiManager?.UpdateTimer(remaining, timerManager != null && timerManager.isInfiniteTime);
    }

    private void HandleTimerExpired()
    {
        if (CurrentState == GameState.Playing)
        {
            EndRound(false, GameOverReason.TimeExpired);
        }
    }

    private void EndRound(bool won, GameOverReason reason)
    {
        if (CurrentState == GameState.Terminated) return;
        CurrentState = GameState.Terminated;
        Time.timeScale = 1f;

        timerManager?.StopTimer();
        SetCursorLocked(false);
        uiManager?.SetPauseVisible(false);

        if (won)
            AudioManager.Instance?.PlayVictory();
        else
            AudioManager.Instance?.PlayDefeat();

        float accuracy = shotsFired > 0 ? Mathf.Clamp((shotsHit / (float)shotsFired) * 100f, 0f, 100f) : 0f;
        float remaining = timerManager != null ? timerManager.TimeRemaining : 0f;

        string subtitle = reason switch
        {
            GameOverReason.QuotaReached => $"Target quota ({targetHitQuota}) eliminated before time expired!",
            GameOverReason.TimeExpired => "Time expired before reaching the target quota.",
            GameOverReason.HealthDepleted => "Operative eliminated (HP reached 0).",
            _ => "Session ended."
        };

        uiManager?.ShowResults(won, subtitle, eliminations, targetHitQuota, headshots, score, accuracy, remaining);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    public bool IsRoundActive() => CurrentState == GameState.Playing;

    /// <summary>
    /// Unlocks the cursor and returns to the Start Screen scene.
    /// </summary>
    public void ReturnToStartScreen()
    {
        Time.timeScale = 1f;
        SetCursorLocked(false);
        SceneManager.LoadScene("StartScreen");
    }
}
