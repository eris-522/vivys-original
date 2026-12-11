using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Drives the Start Screen video backdrop, navigation buttons, and persisted Settings menu.
/// </summary>
public class StartScreenController : MonoBehaviour
{
    [Header("Scene Navigation")]
    public string gameSceneName = "ShootingGame";

    [Header("Video Background")]
    public VideoPlayer backgroundVideo;
    public AudioSource backgroundAudioSource;

    [Header("Main Menu Buttons")]
    public Button playButton;
    public Button settingsButton;
    public Button quitButton;

    [Header("Settings Panel")]
    public GameObject settingsPanel;
    public Slider mainVolumeSlider;
    public Slider soundVolumeSlider;
    public Slider sfxVolumeSlider;
    public Slider sensitivitySlider;
    public TextMeshProUGUI mainVolumeValueText;
    public TextMeshProUGUI soundVolumeValueText;
    public TextMeshProUGUI sfxVolumeValueText;
    public TextMeshProUGUI sensitivityValueText;
    public Button resetSettingsButton;
    public Button closeSettingsButton;

    void Awake()
    {
        GameSettings.ApplyAll();
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (backgroundVideo != null)
        {
            backgroundVideo.isLooping = true;
            if (backgroundAudioSource != null)
            {
                backgroundVideo.audioOutputMode = VideoAudioOutputMode.AudioSource;
                backgroundVideo.SetTargetAudioSource(0, backgroundAudioSource);
            }
        }

        if (backgroundAudioSource != null)
            backgroundAudioSource.volume = GameSettings.SoundVolume;
    }

    void Start()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(OnPlayClicked);
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(ToggleSettingsPanel);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);
        }

        if (resetSettingsButton != null)
        {
            resetSettingsButton.onClick.RemoveAllListeners();
            resetSettingsButton.onClick.AddListener(OnResetDefaultsClicked);
        }

        if (closeSettingsButton != null)
        {
            closeSettingsButton.onClick.RemoveAllListeners();
            closeSettingsButton.onClick.AddListener(() => SetSettingsVisible(false));
        }

        WireSliders();
        SyncSlidersFromSettings();

        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (backgroundVideo != null && !backgroundVideo.isPlaying)
            backgroundVideo.Play();
    }

    void Update()
    {
        if (settingsPanel != null && settingsPanel.activeSelf &&
            Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SetSettingsVisible(false);
        }
    }

    private void WireSliders()
    {
        if (mainVolumeSlider != null)
        {
            mainVolumeSlider.minValue = 0f;
            mainVolumeSlider.maxValue = 1f;
            mainVolumeSlider.onValueChanged.RemoveAllListeners();
            mainVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.MainVolume = v;
                UpdatePercentLabel(mainVolumeValueText, v);
            });
        }

        if (soundVolumeSlider != null)
        {
            soundVolumeSlider.minValue = 0f;
            soundVolumeSlider.maxValue = 1f;
            soundVolumeSlider.onValueChanged.RemoveAllListeners();
            soundVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.SoundVolume = v;
                if (backgroundAudioSource != null)
                    backgroundAudioSource.volume = GameSettings.SoundVolume;
                UpdatePercentLabel(soundVolumeValueText, v);
            });
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.minValue = 0f;
            sfxVolumeSlider.maxValue = 1f;
            sfxVolumeSlider.onValueChanged.RemoveAllListeners();
            sfxVolumeSlider.onValueChanged.AddListener(v =>
            {
                GameSettings.SfxVolume = v;
                UpdatePercentLabel(sfxVolumeValueText, v);
            });
        }

        if (sensitivitySlider != null)
        {
            sensitivitySlider.minValue = GameSettings.MinSensitivity;
            sensitivitySlider.maxValue = GameSettings.MaxSensitivity;
            sensitivitySlider.onValueChanged.RemoveAllListeners();
            sensitivitySlider.onValueChanged.AddListener(v =>
            {
                GameSettings.MouseSensitivity = v;
                UpdateSensitivityLabel(sensitivityValueText, v);
            });
        }
    }

    private void SyncSlidersFromSettings()
    {
        if (mainVolumeSlider != null)
            mainVolumeSlider.SetValueWithoutNotify(GameSettings.MainVolume);
        UpdatePercentLabel(mainVolumeValueText, GameSettings.MainVolume);

        if (soundVolumeSlider != null)
            soundVolumeSlider.SetValueWithoutNotify(GameSettings.SoundVolume);
        UpdatePercentLabel(soundVolumeValueText, GameSettings.SoundVolume);
        if (backgroundAudioSource != null)
            backgroundAudioSource.volume = GameSettings.SoundVolume;

        if (sfxVolumeSlider != null)
            sfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        UpdatePercentLabel(sfxVolumeValueText, GameSettings.SfxVolume);

        if (sensitivitySlider != null)
            sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        UpdateSensitivityLabel(sensitivityValueText, GameSettings.MouseSensitivity);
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

    public void OnPlayClicked()
    {
        GameSettings.Save();
        SceneManager.LoadScene(gameSceneName);
    }

    public void ToggleSettingsPanel()
    {
        if (settingsPanel == null) return;
        SetSettingsVisible(!settingsPanel.activeSelf);
    }

    public void SetSettingsVisible(bool visible)
    {
        if (settingsPanel == null) return;
        if (visible)
            SyncSlidersFromSettings();
        else
            GameSettings.Save();

        settingsPanel.SetActive(visible);
    }

    public void OnResetDefaultsClicked()
    {
        GameSettings.ResetDefaults();
        SyncSlidersFromSettings();
    }

    public void OnQuitClicked()
    {
        GameSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
