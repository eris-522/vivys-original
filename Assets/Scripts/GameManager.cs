using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Central state machine governing Crosshair Clash: Mode Selection (Progression vs. Freeplay),
/// Active Gameplay, Stage Transitions, Pause, Win/Lose conditions, and Restart.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState
    {
        Initializing,
        ModeSelection,
        Playing,
        StageTransition,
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

    // Cumulative totals tracked across Progression stages 1 -> 4
    private int progressionTotalEliminations;
    private int progressionTotalHeadshots;
    private int progressionTotalScore;
    private int progressionTotalShotsFired;
    private int progressionTotalShotsHit;

    private bool lastRoundWon;
    private Coroutine stageAdvanceCoroutine;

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
        ShowModeSelection();
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (CurrentState == GameState.ModeSelection || CurrentState == GameState.StageTransition)
            return;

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
            if (GameSettings.IsProgression)
            {
                if (CurrentState == GameState.Playing)
                    uiManager?.ShowPickupToast("DIFFICULTY LOCKED IN PROGRESSION");
                return;
            }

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
            HandlePrimaryReplayAction();
        }
    }

    /// <summary>
    /// Displays the Progression vs. Freeplay mode selector when entering the arena.
    /// </summary>
    public void ShowModeSelection()
    {
        if (stageAdvanceCoroutine != null)
        {
            StopCoroutine(stageAdvanceCoroutine);
            stageAdvanceCoroutine = null;
        }

        CurrentState = GameState.ModeSelection;
        Time.timeScale = 1f;
        timerManager?.StopTimer();

        if (playerSpawnPoint != null && playerController != null)
        {
            playerController.ResetToSpawn(playerSpawnPoint.position, playerSpawnPoint.rotation);
            mouseLook?.ResetLook(playerSpawnPoint.eulerAngles.y, 0f);
        }

        weaponController?.SetUnlockedWeapons(true, true, true, false);
        weaponController?.ResetWeapon(false, true);

        uiManager?.HideResults();
        uiManager?.HideStageBanner();
        uiManager?.SetPauseVisible(false);
        uiManager?.SetModeSelectVisible(true);
        SetCursorLocked(false);
    }

    /// <summary>
    /// Starts Freeplay mode with full customizable rules and all 3 weapons unlocked.
    /// </summary>
    public void StartFreeplayMode()
    {
        GameSettings.ActiveGameMode = GameSettings.GameMode.Freeplay;
        uiManager?.SetModeSelectVisible(false);
        StartNewRound(true);
    }

    /// <summary>
    /// Starts Progression mode from Stage 1 (Difficulty 1, Rifle only).
    /// </summary>
    public void StartProgressionMode()
    {
        GameSettings.ActiveGameMode = GameSettings.GameMode.Progression;
        GameSettings.ProgressionStage = 1;
        progressionTotalEliminations = 0;
        progressionTotalHeadshots = 0;
        progressionTotalScore = 0;
        progressionTotalShotsFired = 0;
        progressionTotalShotsHit = 0;
        uiManager?.SetModeSelectVisible(false);
        StartNewRound(true);
    }

    /// <summary>
    /// Retries the current Progression stage without resetting cumulative progress from earlier stages.
    /// </summary>
    public void RetryCurrentProgressionStage()
    {
        if (!GameSettings.IsProgression)
        {
            StartNewRound(true);
            return;
        }
        StartNewRound(true);
    }

    public void HandlePrimaryReplayAction()
    {
        if (GameSettings.IsProgression)
        {
            if (lastRoundWon)
                StartProgressionMode();
            else
                RetryCurrentProgressionStage();
        }
        else
        {
            StartNewRound(true);
        }
    }

    public void OpenModeSelectionFromMenu()
    {
        ShowModeSelection();
    }

    public void StartNewRound()
    {
        StartNewRound(true);
    }

    /// <summary>
    /// Resets player, targets, pickups, timer, weapon unlocks, stats, and cursor state to begin a fresh round.
    /// </summary>
    public void StartNewRound(bool resetToRifle)
    {
        if (stageAdvanceCoroutine != null)
        {
            StopCoroutine(stageAdvanceCoroutine);
            stageAdvanceCoroutine = null;
        }

        CurrentState = GameState.Initializing;
        Time.timeScale = 1f;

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

        targetHitQuota = GameSettings.EffectiveEnemyQuota;
        roundDuration = GameSettings.GetRecommendedRoundDuration();

        if (playerSpawnPoint != null && playerController != null)
        {
            playerController.ResetToSpawn(playerSpawnPoint.position, playerSpawnPoint.rotation);
            mouseLook?.ResetLook(playerSpawnPoint.eulerAngles.y, 0f);
        }

        playerHealth?.ResetHealth();
        ApplyModeWeaponUnlocks(resetToRifle);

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
        uiManager?.HideStageBanner();
        uiManager?.SetModeSelectVisible(false);
        uiManager?.SetPauseVisible(false);
        uiManager?.UpdateScore(eliminations, targetHitQuota, score);
        uiManager?.UpdateModeAndStage(GameSettings.IsProgression, GameSettings.ProgressionStage, GameSettings.EffectiveDifficulty);

        CurrentState = GameState.Playing;
        SetCursorLocked(true);

        if (timerManager != null)
        {
            if (GameSettings.EffectiveInfiniteTime)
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

    private void ApplyModeWeaponUnlocks(bool resetToRifle)
    {
        if (weaponController == null) return;

        bool unlockRevolver = !GameSettings.IsProgression || GameSettings.ProgressionStage >= 3;
        bool unlockKnife = !GameSettings.IsProgression || GameSettings.ProgressionStage >= 2;

        weaponController.ResetWeapon(true, resetToRifle);
        weaponController.SetUnlockedWeapons(true, unlockRevolver, unlockKnife, true);
    }

    /// <summary>
    /// Applies updated difficulty, quota, ammo, life, and timer preferences in Freeplay.
    /// </summary>
    public void ApplyLiveMatchSettings()
    {
        if (GameSettings.IsProgression) return;

        targetHitQuota = GameSettings.EffectiveEnemyQuota;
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
        weaponController?.ResetWeapon(false, false);
        uiManager?.UpdateScore(eliminations, targetHitQuota, score);
        uiManager?.UpdateModeAndStage(false, GameSettings.ProgressionStage, GameSettings.EffectiveDifficulty);

        if (timerManager != null)
        {
            if (GameSettings.EffectiveInfiniteTime)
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
            if (GameSettings.IsProgression && GameSettings.ProgressionStage < GameSettings.ProgressionMaxStage)
            {
                AccumulateProgressionStats();
                GameSettings.ProgressionStage++;
                stageAdvanceCoroutine = StartCoroutine(AdvanceProgressionStageRoutine());
            }
            else
            {
                if (GameSettings.IsProgression)
                    AccumulateProgressionStats();
                EndRound(true, GameOverReason.QuotaReached);
            }
        }
    }

    private void AccumulateProgressionStats()
    {
        progressionTotalEliminations += eliminations;
        progressionTotalHeadshots += headshots;
        progressionTotalScore += score;
        progressionTotalShotsFired += shotsFired;
        progressionTotalShotsHit += shotsHit;
    }

    private IEnumerator AdvanceProgressionStageRoutine()
    {
        CurrentState = GameState.StageTransition;
        timerManager?.StopTimer();
        AudioManager.Instance?.PlayVictory();

        int nextStage = GameSettings.ProgressionStage;
        string title = $"STAGE {nextStage - 1} CLEARED!";
        string subtitle = $"ADVANCING TO DIFFICULTY {nextStage}: {GameSettings.GetDifficultyDescription(nextStage)}";
        string unlockMsg = GameSettings.GetProgressionUnlockSummary(nextStage);

        uiManager?.ShowStageBanner(title, subtitle, unlockMsg);

        yield return new WaitForSecondsRealtime(2.6f);

        uiManager?.HideStageBanner();
        stageAdvanceCoroutine = null;
        StartNewRound(false);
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
        lastRoundWon = won;
        Time.timeScale = 1f;

        timerManager?.StopTimer();
        SetCursorLocked(false);
        uiManager?.SetPauseVisible(false);

        if (won)
            AudioManager.Instance?.PlayVictory();
        else
            AudioManager.Instance?.PlayDefeat();

        int finalElims = (GameSettings.IsProgression && won) ? progressionTotalEliminations : eliminations;
        int finalQuota = (GameSettings.IsProgression && won) ? (GameSettings.ProgressionMaxStage * GameSettings.ProgressionTargetsPerStage) : targetHitQuota;
        int finalHeadshots = (GameSettings.IsProgression && won) ? progressionTotalHeadshots : headshots;
        int finalScore = (GameSettings.IsProgression && won) ? progressionTotalScore : score;
        int finalFired = (GameSettings.IsProgression && won) ? progressionTotalShotsFired : shotsFired;
        int finalHit = (GameSettings.IsProgression && won) ? progressionTotalShotsHit : shotsHit;

        float accuracy = finalFired > 0 ? Mathf.Clamp((finalHit / (float)finalFired) * 100f, 0f, 100f) : 0f;
        float remaining = timerManager != null ? timerManager.TimeRemaining : 0f;

        string customTitle = null;
        string primaryBtnLabel = "PLAY AGAIN";
        string subtitle;

        if (GameSettings.IsProgression)
        {
            if (won)
            {
                customTitle = "PROGRESSION COMPLETE!";
                subtitle = "All 4 escalating stages conquered with the full arsenal!";
                primaryBtnLabel = "PLAY AGAIN (STAGE 1)";
            }
            else
            {
                customTitle = $"STAGE {GameSettings.ProgressionStage} FAILED";
                subtitle = reason switch
                {
                    GameOverReason.TimeExpired => $"Time expired on Difficulty {GameSettings.ProgressionStage}.",
                    GameOverReason.HealthDepleted => $"Operative eliminated on Difficulty {GameSettings.ProgressionStage}.",
                    _ => "Stage terminated."
                };
                primaryBtnLabel = $"RETRY STAGE {GameSettings.ProgressionStage}";
            }
        }
        else
        {
            subtitle = reason switch
            {
                GameOverReason.QuotaReached => $"Target quota ({targetHitQuota}) eliminated before time expired!",
                GameOverReason.TimeExpired => "Time expired before reaching the target quota.",
                GameOverReason.HealthDepleted => "Operative eliminated (HP reached 0).",
                _ => "Session ended."
            };
        }

        uiManager?.ShowResults(won, subtitle, finalElims, finalQuota, finalHeadshots, finalScore, accuracy, remaining, customTitle, primaryBtnLabel);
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
