using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Centralizes all HUD elements, dynamic crosshair/hit-markers, damage vignette, pause menu, and results screen.
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Top-Center HUD")]
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI hitsText;
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI modeStageBadgeText;

    [Header("Weapon Hotbar & Stance HUD")]
    public Image[] weaponSlotBackgrounds;
    public TextMeshProUGUI[] weaponSlotLabels;
    public GameObject stanceBadgeRoot;
    public TextMeshProUGUI stanceBadgeText;

    [Header("Mode Selection & Stage Banner")]
    public GameObject modeSelectPanel;
    public Button progressionModeButton;
    public Button freeplayModeButton;
    public Button modeSelectMainMenuButton;
    public GameObject stageBannerPanel;
    public TextMeshProUGUI stageBannerTitleText;
    public TextMeshProUGUI stageBannerSubtitleText;
    public TextMeshProUGUI stageBannerUnlockText;

    [Header("Health HUD (Bottom-Left)")]
    public Slider healthSlider;
    public Image healthFillImage;
    public TextMeshProUGUI healthValueText;

    [Header("Ammo HUD (Bottom-Right)")]
    public TextMeshProUGUI ammoCurrentText;
    public TextMeshProUGUI ammoReserveText;
    public TextMeshProUGUI ammoStatusText;
    public GameObject reloadBarRoot;
    public Image reloadFillImage;
    public TextMeshProUGUI pickupToastText;

    [Header("Crosshair & Combat Feedback")]
    public RectTransform crosshairTop;
    public RectTransform crosshairBottom;
    public RectTransform crosshairLeft;
    public RectTransform crosshairRight;
    public float baseCrosshairGap = 9f;
    public float moveSpreadBonus = 7f;
    public float maxBloomBonus = 20f;
    public float bloomDecaySpeed = 48f;

    public CanvasGroup hitMarkerGroup;
    public Image[] hitMarkerImages;
    public TextMeshProUGUI scorePopupText;
    public Image damageVignette;

    [Header("Overlay Panels")]
    public GameObject pausePanel;
    public GameObject pauseCard;
    public GameObject inGameSettingsPanel;
    public Slider inGameMainVolumeSlider;
    public Slider inGameSoundVolumeSlider;
    public Slider inGameSfxVolumeSlider;
    public Slider inGameSensitivitySlider;
    public TextMeshProUGUI inGameMainVolumeValueText;
    public TextMeshProUGUI inGameSoundVolumeValueText;
    public TextMeshProUGUI inGameSfxVolumeValueText;
    public TextMeshProUGUI inGameSensitivityValueText;
    public Button inGameResetSettingsButton;
    public Button inGameCloseSettingsButton;
    public GameObject resultsPanel;
    public TextMeshProUGUI resultsTitleText;
    public TextMeshProUGUI resultsSubtitleText;
    public TextMeshProUGUI statsHitsText;
    public TextMeshProUGUI statsHeadshotsText;
    public TextMeshProUGUI statsScoreText;
    public TextMeshProUGUI statsAccuracyText;
    public TextMeshProUGUI statsTimeText;
    public Button playAgainButton;
    public TextMeshProUGUI playAgainButtonLabel;
    public Button resultsChangeModeButton;
    public Button resultsMainMenuButton;
    public Button resumeButton;
    public Button pauseDifficultyButton;
    public Button pauseSettingsButton;
    public Button pauseChangeModeButton;
    public Button pauseRestartButton;
    public Button pauseMainMenuButton;

    [Header("In-Game Difficulty Panel")]
    public GameObject inGameDifficultyPanel;
    public Button diffCycleButton;
    public TextMeshProUGUI diffValueText;
    public TextMeshProUGUI diffDescText;
    public Button ammoModeButton;
    public TextMeshProUGUI ammoModeValueText;
    public Button lifeModeButton;
    public TextMeshProUGUI lifeModeValueText;
    public Button timeModeButton;
    public TextMeshProUGUI timeModeValueText;
    public Button enemyQuotaButton;
    public TextMeshProUGUI enemyQuotaValueText;
    public TextMeshProUGUI computedTimerPreviewText;
    public Button difficultyApplyRestartButton;
    public Button difficultyBackButton;

    public bool IsInGameSettingsOpen => inGameSettingsPanel != null && inGameSettingsPanel.activeSelf;
    public bool IsInGameDifficultyOpen => inGameDifficultyPanel != null && inGameDifficultyPanel.activeSelf;

    private float currentBloom;
    private bool isMovingSpread;
    private bool isCrouchingSpread;
    private float hitMarkerTimer;
    private float hitMarkerDuration = 0.16f;
    private float scorePopupTimer;
    private float scorePopupDuration = 0.75f;
    private Vector2 scorePopupStartPos;
    private float pickupToastTimer;
    private float pickupToastDuration = 1.4f;
    private float damageFlashAlpha;
    private float ammoCurrentDefaultFontSize = 40f;
    private float ammoStatusDefaultFontSize = 14f;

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

        if (scorePopupText != null)
            scorePopupStartPos = scorePopupText.rectTransform.anchoredPosition;

        if (ammoCurrentText != null)
            ammoCurrentDefaultFontSize = ammoCurrentText.fontSize;

        if (ammoStatusText != null)
            ammoStatusDefaultFontSize = ammoStatusText.fontSize;
    }

    void Start()
    {
        if (playAgainButton != null)
        {
            playAgainButton.onClick.RemoveAllListeners();
            playAgainButton.onClick.AddListener(() => GameManager.Instance?.HandlePrimaryReplayAction());
        }

        if (progressionModeButton != null)
        {
            progressionModeButton.onClick.RemoveAllListeners();
            progressionModeButton.onClick.AddListener(() => GameManager.Instance?.StartProgressionMode());
        }

        if (freeplayModeButton != null)
        {
            freeplayModeButton.onClick.RemoveAllListeners();
            freeplayModeButton.onClick.AddListener(() => GameManager.Instance?.StartFreeplayMode());
        }

        if (modeSelectMainMenuButton != null)
        {
            modeSelectMainMenuButton.onClick.RemoveAllListeners();
            modeSelectMainMenuButton.onClick.AddListener(() => GameManager.Instance?.ReturnToStartScreen());
        }

        if (pauseChangeModeButton != null)
        {
            pauseChangeModeButton.onClick.RemoveAllListeners();
            pauseChangeModeButton.onClick.AddListener(() => GameManager.Instance?.OpenModeSelectionFromMenu());
        }

        if (resultsChangeModeButton != null)
        {
            resultsChangeModeButton.onClick.RemoveAllListeners();
            resultsChangeModeButton.onClick.AddListener(() => GameManager.Instance?.OpenModeSelectionFromMenu());
        }

        if (resumeButton != null)
        {
            resumeButton.onClick.RemoveAllListeners();
            resumeButton.onClick.AddListener(() => GameManager.Instance?.SetPaused(false));
        }

        if (pauseRestartButton != null)
        {
            pauseRestartButton.onClick.RemoveAllListeners();
            pauseRestartButton.onClick.AddListener(() => GameManager.Instance?.StartNewRound());
        }

        if (pauseMainMenuButton != null)
        {
            pauseMainMenuButton.onClick.RemoveAllListeners();
            pauseMainMenuButton.onClick.AddListener(() => GameManager.Instance?.ReturnToStartScreen());
        }

        if (pauseSettingsButton != null)
        {
            pauseSettingsButton.onClick.RemoveAllListeners();
            pauseSettingsButton.onClick.AddListener(() => SetInGameSettingsVisible(true));
        }

        if (pauseDifficultyButton != null)
        {
            pauseDifficultyButton.onClick.RemoveAllListeners();
            pauseDifficultyButton.onClick.AddListener(() => SetInGameDifficultyVisible(true));
        }

        WireInGameDifficultyControls();
        RefreshDifficultyUI();
        if (inGameDifficultyPanel != null) inGameDifficultyPanel.SetActive(false);

        if (inGameResetSettingsButton != null)
        {
            inGameResetSettingsButton.onClick.RemoveAllListeners();
            inGameResetSettingsButton.onClick.AddListener(() =>
            {
                GameSettings.ResetDefaults();
                SyncInGameSettingsSliders();
            });
        }

        if (inGameCloseSettingsButton != null)
        {
            inGameCloseSettingsButton.onClick.RemoveAllListeners();
            inGameCloseSettingsButton.onClick.AddListener(() => SetInGameSettingsVisible(false));
        }

        WireInGameSettingsSliders();
        SyncInGameSettingsSliders();
        if (inGameSettingsPanel != null) inGameSettingsPanel.SetActive(false);

        if (resultsMainMenuButton != null)
        {
            resultsMainMenuButton.onClick.RemoveAllListeners();
            resultsMainMenuButton.onClick.AddListener(() => GameManager.Instance?.ReturnToStartScreen());
        }

        if (hitMarkerGroup != null) hitMarkerGroup.alpha = 0f;
        if (scorePopupText != null) scorePopupText.gameObject.SetActive(false);
        if (pickupToastText != null) pickupToastText.gameObject.SetActive(false);
        if (reloadBarRoot != null) reloadBarRoot.SetActive(false);
        if (stanceBadgeRoot != null) stanceBadgeRoot.SetActive(false);
        if (stageBannerPanel != null) stageBannerPanel.SetActive(false);
        if (damageVignette != null) SetImageAlpha(damageVignette, 0f);
    }

    void Update()
    {
        UpdateCrosshairVisual();
        UpdateHitMarker();
        UpdateScorePopup();
        UpdatePickupToast();
        UpdateDamageVignette();
    }

    private void UpdateCrosshairVisual()
    {
        if (currentBloom > 0f)
            currentBloom = Mathf.Max(0f, currentBloom - bloomDecaySpeed * Time.unscaledDeltaTime);

        float crouchBonus = isCrouchingSpread ? -3.5f : 0f;
        float gap = Mathf.Max(4f, baseCrosshairGap + crouchBonus + (isMovingSpread ? moveSpreadBonus : 0f) + currentBloom);
        if (crosshairTop != null) crosshairTop.anchoredPosition = new Vector2(0f, gap);
        if (crosshairBottom != null) crosshairBottom.anchoredPosition = new Vector2(0f, -gap);
        if (crosshairLeft != null) crosshairLeft.anchoredPosition = new Vector2(-gap, 0f);
        if (crosshairRight != null) crosshairRight.anchoredPosition = new Vector2(gap, 0f);
    }

    private void UpdateHitMarker()
    {
        if (hitMarkerGroup == null || hitMarkerTimer <= 0f) return;

        hitMarkerTimer -= Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(hitMarkerTimer / hitMarkerDuration);
        hitMarkerGroup.alpha = t;
    }

    private void UpdateScorePopup()
    {
        if (scorePopupText == null || scorePopupTimer <= 0f) return;

        scorePopupTimer -= Time.unscaledDeltaTime;
        float progress = 1f - Mathf.Clamp01(scorePopupTimer / scorePopupDuration);
        scorePopupText.rectTransform.anchoredPosition = scorePopupStartPos + new Vector2(0f, progress * 34f);

        Color c = scorePopupText.color;
        c.a = 1f - progress;
        scorePopupText.color = c;

        if (scorePopupTimer <= 0f)
            scorePopupText.gameObject.SetActive(false);
    }

    private void UpdatePickupToast()
    {
        if (pickupToastText == null || pickupToastTimer <= 0f) return;

        pickupToastTimer -= Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(pickupToastTimer / pickupToastDuration);
        Color c = pickupToastText.color;
        c.a = t;
        pickupToastText.color = c;

        if (pickupToastTimer <= 0f)
            pickupToastText.gameObject.SetActive(false);
    }

    private void UpdateDamageVignette()
    {
        if (damageVignette == null || damageFlashAlpha <= 0f) return;

        damageFlashAlpha = Mathf.Max(0f, damageFlashAlpha - 1.75f * Time.unscaledDeltaTime);
        SetImageAlpha(damageVignette, damageFlashAlpha);
    }

    private static void SetImageAlpha(Image img, float alpha)
    {
        Color c = img.color;
        c.a = alpha;
        img.color = c;
    }

    public void UpdateTimer(float timeRemaining, bool isInfinite = false)
    {
        if (timerText == null) return;
        if (isInfinite || timeRemaining < 0f)
        {
            timerText.text = "TIME: INF";
            timerText.color = new Color(0.45f, 0.86f, 0.84f, 1f);
            return;
        }

        int ceilSeconds = Mathf.CeilToInt(Mathf.Max(0f, timeRemaining));
        timerText.text = $"TIME: {ceilSeconds}s";
        if (ceilSeconds <= 5)
            timerText.color = new Color(0.96f, 0.34f, 0.28f, 1f);
        else if (ceilSeconds <= 10)
            timerText.color = new Color(0.98f, 0.78f, 0.28f, 1f);
        else
            timerText.color = new Color(0.97f, 0.92f, 0.82f, 1f);
    }

    public void UpdateScore(int hits, int quota, int score)
    {
        if (hitsText != null)
            hitsText.text = $"HITS: {hits} / {quota}";

        if (scoreText != null)
            scoreText.text = $"SCORE: {score}";
    }

    public void UpdateHealth(float current, float max, bool isInfinite = false)
    {
        if (isInfinite)
        {
            if (healthSlider != null)
            {
                healthSlider.maxValue = max;
                healthSlider.value = max;
            }
            if (healthFillImage != null)
                healthFillImage.color = new Color(0.45f, 0.86f, 0.84f);
            if (healthValueText != null)
                healthValueText.text = "INF / INF";
            return;
        }

        float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;

        if (healthSlider != null)
        {
            healthSlider.maxValue = max;
            healthSlider.value = Mathf.Clamp(current, 0f, max);
        }

        if (healthFillImage != null)
        {
            if (ratio > 0.5f)
                healthFillImage.color = Color.Lerp(new Color(0.95f, 0.72f, 0.16f), new Color(0.22f, 0.82f, 0.42f), (ratio - 0.5f) * 2f);
            else
                healthFillImage.color = Color.Lerp(new Color(0.88f, 0.2f, 0.2f), new Color(0.95f, 0.72f, 0.16f), ratio * 2f);
        }

        if (healthValueText != null)
            healthValueText.text = $"{Mathf.CeilToInt(Mathf.Max(0f, current))} / {Mathf.CeilToInt(max)}";
    }

    public void UpdateAmmo(int current, int reserve, bool isReloading, bool isInfinite = false)
    {
        UpdateWeaponAmmo(WeaponController.WeaponType.Rifle, current, reserve, isReloading, isInfinite);
    }

    public void UpdateWeaponAmmo(WeaponController.WeaponType weaponType, int current, int reserve, bool isReloading, bool isInfinite = false)
    {
        if (ammoStatusText != null)
        {
            ammoStatusText.textWrappingMode = TextWrappingModes.NoWrap;
            ammoStatusText.enableAutoSizing = true;
            ammoStatusText.fontSizeMin = 8.5f;
            ammoStatusText.fontSizeMax = ammoStatusDefaultFontSize;
        }

        if (weaponType == WeaponController.WeaponType.Knife)
        {
            if (ammoCurrentText != null)
            {
                ammoCurrentText.text = "MELEE";
                ammoCurrentText.color = new Color(0.96f, 0.80f, 0.34f);
                ammoCurrentText.textWrappingMode = TextWrappingModes.NoWrap;
                ammoCurrentText.enableAutoSizing = true;
                ammoCurrentText.fontSizeMin = 11f;
                ammoCurrentText.fontSizeMax = Mathf.Min(ammoCurrentDefaultFontSize * 0.56f, 22f);
            }
            if (ammoReserveText != null)
            {
                ammoReserveText.text = "KNIFE";
                ammoReserveText.textWrappingMode = TextWrappingModes.NoWrap;
            }
            if (ammoStatusText != null)
            {
                ammoStatusText.text = "[LMB] SLASH  [RMB] HEAVY  [F] SPIN";
                ammoStatusText.color = new Color(0.90f, 0.83f, 0.68f);
            }
            return;
        }

        if (ammoCurrentText != null)
        {
            ammoCurrentText.enableAutoSizing = false;
            ammoCurrentText.fontSize = ammoCurrentDefaultFontSize;
            ammoCurrentText.textWrappingMode = TextWrappingModes.NoWrap;
        }
        if (ammoReserveText != null)
            ammoReserveText.textWrappingMode = TextWrappingModes.NoWrap;

        string inspectHint = weaponType == WeaponController.WeaponType.Revolver ? "  [F] SPIN" : "  [F] INSPECT";

        if (isInfinite)
        {
            if (ammoCurrentText != null)
            {
                ammoCurrentText.text = "INF";
                ammoCurrentText.color = new Color(0.45f, 0.86f, 0.84f);
            }
            if (ammoReserveText != null)
                ammoReserveText.text = "/ INF";
            if (ammoStatusText != null)
            {
                ammoStatusText.text = $"INFINITE AMMO  [LMB] FIRE{inspectHint}";
                ammoStatusText.color = new Color(0.45f, 0.86f, 0.84f);
            }
            return;
        }

        int lowThreshold = weaponType == WeaponController.WeaponType.Revolver ? 2 : 8;

        if (ammoCurrentText != null)
        {
            ammoCurrentText.text = current.ToString();
            ammoCurrentText.color = current <= lowThreshold ? new Color(0.96f, 0.42f, 0.30f) : new Color(0.97f, 0.92f, 0.82f);
        }

        if (ammoReserveText != null)
            ammoReserveText.text = $"/ {reserve}";

        if (ammoStatusText != null)
        {
            if (isReloading)
            {
                ammoStatusText.text = "RELOADING...";
                ammoStatusText.color = new Color(0.98f, 0.78f, 0.28f);
            }
            else if (current == 0 && reserve == 0)
            {
                ammoStatusText.text = "OUT OF AMMO - FIND CRATES";
                ammoStatusText.color = new Color(0.96f, 0.36f, 0.28f);
            }
            else if (current <= lowThreshold && reserve > 0)
            {
                ammoStatusText.text = "PRESS [R] TO RELOAD";
                ammoStatusText.color = new Color(0.98f, 0.76f, 0.28f);
            }
            else
            {
                ammoStatusText.text = $"[LMB] FIRE  [R] RELOAD{inspectHint}";
                ammoStatusText.color = new Color(0.80f, 0.72f, 0.58f);
            }
        }
    }

    public void UpdateWeaponSlots(WeaponController.WeaponType active, bool rifleUnlocked, bool revolverUnlocked, bool knifeUnlocked)
    {
        if (weaponSlotBackgrounds == null || weaponSlotLabels == null) return;

        bool[] unlocked = { rifleUnlocked, revolverUnlocked, knifeUnlocked };
        string[] baseNames = { "[1] RIFLE", "[2] REVOLVER", "[3] KNIFE" };

        Color activeBg = new Color(0.76f, 0.52f, 0.16f, 0.95f);
        Color readyBg = new Color(0.18f, 0.12f, 0.08f, 0.88f);
        Color lockedBg = new Color(0.10f, 0.07f, 0.05f, 0.65f);

        Color activeText = new Color(1f, 0.96f, 0.82f, 1f);
        Color readyText = new Color(0.84f, 0.76f, 0.60f, 1f);
        Color lockedText = new Color(0.45f, 0.38f, 0.30f, 0.85f);

        int count = Mathf.Min(3, Mathf.Min(weaponSlotBackgrounds.Length, weaponSlotLabels.Length));
        for (int i = 0; i < count; i++)
        {
            bool isUnl = unlocked[i];
            bool isSel = (int)active == i;
            if (weaponSlotBackgrounds[i] != null)
                weaponSlotBackgrounds[i].color = !isUnl ? lockedBg : (isSel ? activeBg : readyBg);
            if (weaponSlotLabels[i] != null)
            {
                weaponSlotLabels[i].text = isUnl ? baseNames[i] : $"{baseNames[i]} LOCKED";
                weaponSlotLabels[i].color = !isUnl ? lockedText : (isSel ? activeText : readyText);
            }
        }
    }

    public void SetStance(bool isCrouching, bool isSliding)
    {
        if (stanceBadgeRoot == null) return;
        bool visible = isCrouching || isSliding;
        stanceBadgeRoot.SetActive(visible);
        if (visible && stanceBadgeText != null)
        {
            stanceBadgeText.text = isSliding ? "SLIDING" : "CROUCHING";
            stanceBadgeText.color = isSliding ? new Color(1f, 0.82f, 0.25f) : new Color(0.90f, 0.84f, 0.70f);
        }
    }

    public void SetCrouchingSpread(bool isCrouching)
    {
        isCrouchingSpread = isCrouching;
    }

    public void SetModeSelectVisible(bool visible)
    {
        if (modeSelectPanel != null)
            modeSelectPanel.SetActive(visible);
    }

    public void UpdateModeAndStage(bool isProgression, int stage, int difficulty)
    {
        if (modeStageBadgeText != null)
        {
            modeStageBadgeText.text = isProgression
                ? $"PROGRESSION  |  STAGE {stage} / {GameSettings.ProgressionMaxStage}  (DIFF {difficulty})"
                : $"FREEPLAY  |  DIFFICULTY {difficulty}";
            modeStageBadgeText.color = isProgression ? new Color(0.98f, 0.80f, 0.34f) : new Color(0.45f, 0.86f, 0.84f);
        }

        if (pauseDifficultyButton != null)
            pauseDifficultyButton.interactable = !isProgression;
    }

    public void ShowStageBanner(string title, string subtitle, string unlockNotice)
    {
        if (stageBannerPanel == null) return;
        stageBannerPanel.SetActive(true);
        if (stageBannerTitleText != null) stageBannerTitleText.text = title;
        if (stageBannerSubtitleText != null) stageBannerSubtitleText.text = subtitle;
        if (stageBannerUnlockText != null) stageBannerUnlockText.text = unlockNotice;
    }

    public void HideStageBanner()
    {
        if (stageBannerPanel != null)
            stageBannerPanel.SetActive(false);
    }

    public void SetReloadProgress(float normalized01, bool visible)
    {
        if (reloadBarRoot != null)
            reloadBarRoot.SetActive(visible);

        if (reloadFillImage != null)
            reloadFillImage.fillAmount = Mathf.Clamp01(normalized01);
    }

    public void ShowHitMarker(bool isHeadshot, bool eliminated)
    {
        if (hitMarkerGroup == null) return;

        hitMarkerDuration = isHeadshot ? 0.22f : 0.14f;
        hitMarkerTimer = hitMarkerDuration;
        hitMarkerGroup.alpha = 1f;
        hitMarkerGroup.transform.localScale = Vector3.one * (isHeadshot ? 1.35f : (eliminated ? 1.15f : 0.95f));

        Color markerColor = isHeadshot
            ? new Color(1f, 0.78f, 0.16f, 1f)
            : (eliminated ? new Color(1f, 0.36f, 0.28f, 1f) : Color.white);

        if (hitMarkerImages != null)
        {
            foreach (var img in hitMarkerImages)
            {
                if (img != null) img.color = markerColor;
            }
        }
    }

    public void ShowScorePopup(string text, Color color)
    {
        if (scorePopupText == null) return;

        scorePopupText.gameObject.SetActive(true);
        scorePopupText.text = text;
        scorePopupText.color = color;
        scorePopupText.rectTransform.anchoredPosition = scorePopupStartPos;
        scorePopupTimer = scorePopupDuration;
    }

    public void ShowPickupToast(string text)
    {
        if (pickupToastText == null) return;

        pickupToastText.gameObject.SetActive(true);
        pickupToastText.text = text;
        pickupToastText.color = new Color(0.35f, 0.96f, 0.56f, 1f);
        pickupToastTimer = pickupToastDuration;
    }

    public void TriggerDamageFlash(float intensity = 0.55f)
    {
        damageFlashAlpha = Mathf.Clamp(Mathf.Max(damageFlashAlpha, intensity), 0f, 0.85f);
        if (damageVignette != null)
            SetImageAlpha(damageVignette, damageFlashAlpha);
    }

    public void AddCrosshairBloom(float amount)
    {
        currentBloom = Mathf.Min(maxBloomBonus, currentBloom + amount);
    }

    public void SetMovingSpread(bool isMoving)
    {
        isMovingSpread = isMoving;
    }

    public void SetPauseVisible(bool visible)
    {
        if (visible)
        {
            if (inGameSettingsPanel != null)
                inGameSettingsPanel.SetActive(false);
            if (inGameDifficultyPanel != null)
                inGameDifficultyPanel.SetActive(false);
            if (pauseCard != null)
                pauseCard.SetActive(true);
        }
        else
        {
            if (inGameSettingsPanel != null && inGameSettingsPanel.activeSelf)
            {
                inGameSettingsPanel.SetActive(false);
                GameSettings.Save();
            }
            if (inGameDifficultyPanel != null && inGameDifficultyPanel.activeSelf)
            {
                inGameDifficultyPanel.SetActive(false);
                GameSettings.Save();
            }
            if (pauseCard != null)
                pauseCard.SetActive(true);
        }

        if (pausePanel != null)
            pausePanel.SetActive(visible);
    }

    public void SetInGameSettingsVisible(bool visible)
    {
        if (visible)
        {
            SyncInGameSettingsSliders();
            if (pauseCard != null) pauseCard.SetActive(false);
            if (inGameDifficultyPanel != null) inGameDifficultyPanel.SetActive(false);
            if (inGameSettingsPanel != null) inGameSettingsPanel.SetActive(true);
        }
        else
        {
            GameSettings.Save();
            if (inGameSettingsPanel != null) inGameSettingsPanel.SetActive(false);
            if (pauseCard != null) pauseCard.SetActive(true);
        }
    }

    public void SetInGameDifficultyVisible(bool visible)
    {
        if (visible)
        {
            RefreshDifficultyUI();
            if (pauseCard != null) pauseCard.SetActive(false);
            if (inGameSettingsPanel != null) inGameSettingsPanel.SetActive(false);
            if (inGameDifficultyPanel != null) inGameDifficultyPanel.SetActive(true);
        }
        else
        {
            GameSettings.Save();
            GameManager.Instance?.ApplyLiveMatchSettings();
            if (inGameDifficultyPanel != null) inGameDifficultyPanel.SetActive(false);
            if (pauseCard != null) pauseCard.SetActive(true);
        }
    }

    private void WireInGameDifficultyControls()
    {
        if (diffCycleButton != null)
        {
            diffCycleButton.onClick.RemoveAllListeners();
            diffCycleButton.onClick.AddListener(() =>
            {
                GameSettings.Difficulty = (GameSettings.Difficulty % 4) + 1;
                GameSettings.Save();
                RefreshDifficultyUI();
                GameManager.Instance?.ApplyLiveMatchSettings();
            });
        }

        if (ammoModeButton != null)
        {
            ammoModeButton.onClick.RemoveAllListeners();
            ammoModeButton.onClick.AddListener(() =>
            {
                GameSettings.InfiniteAmmo = !GameSettings.InfiniteAmmo;
                GameSettings.Save();
                RefreshDifficultyUI();
                GameManager.Instance?.ApplyLiveMatchSettings();
            });
        }

        if (lifeModeButton != null)
        {
            lifeModeButton.onClick.RemoveAllListeners();
            lifeModeButton.onClick.AddListener(() =>
            {
                GameSettings.InfiniteLife = !GameSettings.InfiniteLife;
                GameSettings.Save();
                RefreshDifficultyUI();
                GameManager.Instance?.ApplyLiveMatchSettings();
            });
        }

        if (timeModeButton != null)
        {
            timeModeButton.onClick.RemoveAllListeners();
            timeModeButton.onClick.AddListener(() =>
            {
                GameSettings.InfiniteTime = !GameSettings.InfiniteTime;
                GameSettings.Save();
                RefreshDifficultyUI();
                GameManager.Instance?.ApplyLiveMatchSettings();
            });
        }

        if (enemyQuotaButton != null)
        {
            enemyQuotaButton.onClick.RemoveAllListeners();
            enemyQuotaButton.onClick.AddListener(() =>
            {
                int q = GameSettings.EnemyQuota;
                GameSettings.EnemyQuota = q == 10 ? 20 : (q == 20 ? 30 : 10);
                GameSettings.Save();
                RefreshDifficultyUI();
                GameManager.Instance?.ApplyLiveMatchSettings();
            });
        }

        if (difficultyApplyRestartButton != null)
        {
            difficultyApplyRestartButton.onClick.RemoveAllListeners();
            difficultyApplyRestartButton.onClick.AddListener(() =>
            {
                GameSettings.Save();
                GameManager.Instance?.StartNewRound();
            });
        }

        if (difficultyBackButton != null)
        {
            difficultyBackButton.onClick.RemoveAllListeners();
            difficultyBackButton.onClick.AddListener(() => SetInGameDifficultyVisible(false));
        }
    }

    public void RefreshDifficultyUI()
    {
        int diff = GameSettings.Difficulty;
        if (diffValueText != null)
            diffValueText.text = $"LEVEL {diff}";
        if (diffDescText != null)
            diffDescText.text = GameSettings.GetDifficultyDescription(diff);
        if (ammoModeValueText != null)
            ammoModeValueText.text = GameSettings.InfiniteAmmo ? "INFINITE" : "LIMITED";
        if (lifeModeValueText != null)
            lifeModeValueText.text = GameSettings.InfiniteLife ? "INFINITE" : "LIMITED";
        if (timeModeValueText != null)
            timeModeValueText.text = GameSettings.InfiniteTime ? "INFINITE" : "TIMED";
        if (enemyQuotaValueText != null)
            enemyQuotaValueText.text = $"{GameSettings.EnemyQuota} ENEMIES";
        if (computedTimerPreviewText != null)
        {
            computedTimerPreviewText.text = GameSettings.InfiniteTime
                ? "ROUND TIMER: INFINITE"
                : $"ROUND TIMER: {Mathf.RoundToInt(GameSettings.GetRecommendedRoundDuration())}s ({GameSettings.EnemyQuota} TARGETS)";
        }
    }

    private void WireInGameSettingsSliders()
    {
        if (inGameMainVolumeSlider != null)
        {
            inGameMainVolumeSlider.minValue = 0f;
            inGameMainVolumeSlider.maxValue = 1f;
            inGameMainVolumeSlider.onValueChanged.RemoveAllListeners();
            inGameMainVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.MainVolume = v;
                UpdatePercentLabel(inGameMainVolumeValueText, v);
            });
        }

        if (inGameSoundVolumeSlider != null)
        {
            inGameSoundVolumeSlider.minValue = 0f;
            inGameSoundVolumeSlider.maxValue = 1f;
            inGameSoundVolumeSlider.onValueChanged.RemoveAllListeners();
            inGameSoundVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.SoundVolume = v;
                UpdatePercentLabel(inGameSoundVolumeValueText, v);
            });
        }

        if (inGameSfxVolumeSlider != null)
        {
            inGameSfxVolumeSlider.minValue = 0f;
            inGameSfxVolumeSlider.maxValue = 1f;
            inGameSfxVolumeSlider.onValueChanged.RemoveAllListeners();
            inGameSfxVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.SfxVolume = v;
                UpdatePercentLabel(inGameSfxVolumeValueText, v);
            });
        }

        if (inGameSensitivitySlider != null)
        {
            inGameSensitivitySlider.minValue = GameSettings.MinSensitivity;
            inGameSensitivitySlider.maxValue = GameSettings.MaxSensitivity;
            inGameSensitivitySlider.onValueChanged.RemoveAllListeners();
            inGameSensitivitySlider.onValueChanged.AddListener(v =>
            {
                GameSettings.MouseSensitivity = v;
                UpdateSensitivityLabel(inGameSensitivityValueText, v);
            });
        }
    }

    private void SyncInGameSettingsSliders()
    {
        if (inGameMainVolumeSlider != null)
            inGameMainVolumeSlider.SetValueWithoutNotify(GameSettings.MainVolume);
        UpdatePercentLabel(inGameMainVolumeValueText, GameSettings.MainVolume);

        if (inGameSoundVolumeSlider != null)
            inGameSoundVolumeSlider.SetValueWithoutNotify(GameSettings.SoundVolume);
        UpdatePercentLabel(inGameSoundVolumeValueText, GameSettings.SoundVolume);

        if (inGameSfxVolumeSlider != null)
            inGameSfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        UpdatePercentLabel(inGameSfxVolumeValueText, GameSettings.SfxVolume);

        if (inGameSensitivitySlider != null)
            inGameSensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        UpdateSensitivityLabel(inGameSensitivityValueText, GameSettings.MouseSensitivity);
    }

    private static void UpdatePercentLabel(TextMeshProUGUI label, float value)
    {
        if (label != null)
            label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
    }

    private static void UpdateSensitivityLabel(TextMeshProUGUI label, float value)
    {
        if (label != null)
            label.text = $"{value:F2}";
    }

    public void ShowResults(
        bool won,
        string reason,
        int hits,
        int quota,
        int headshots,
        int score,
        float accuracyPercent,
        float timeRemaining,
        string customTitle = null,
        string primaryButtonText = "PLAY AGAIN")
    {
        if (resultsPanel != null)
            resultsPanel.SetActive(true);

        if (resultsTitleText != null)
        {
            resultsTitleText.text = string.IsNullOrEmpty(customTitle)
                ? (won ? "MISSION COMPLETE" : "SESSION TERMINATED")
                : customTitle;
            resultsTitleText.color = won ? new Color(0.96f, 0.80f, 0.34f) : new Color(0.94f, 0.36f, 0.28f);
        }

        if (playAgainButtonLabel != null)
            playAgainButtonLabel.text = primaryButtonText;

        if (resultsSubtitleText != null)
            resultsSubtitleText.text = reason;

        if (statsHitsText != null)
            statsHitsText.text = $"{hits} / {quota}";

        if (statsHeadshotsText != null)
            statsHeadshotsText.text = headshots.ToString();

        if (statsScoreText != null)
            statsScoreText.text = score.ToString();

        if (statsAccuracyText != null)
            statsAccuracyText.text = $"{accuracyPercent:F1}%";

        if (statsTimeText != null)
            statsTimeText.text = (timeRemaining < 0f || GameSettings.EffectiveInfiniteTime) ? "INF" : $"{timeRemaining:F1}s";
    }

    public void HideResults()
    {
        if (resultsPanel != null)
            resultsPanel.SetActive(false);
    }
}
