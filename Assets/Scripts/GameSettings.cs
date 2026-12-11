using System;
using UnityEngine;

/// <summary>
/// Persists and applies player audio and mouse sensitivity preferences via PlayerPrefs.
/// </summary>
public static class GameSettings
{
    public const float DefaultMainVolume = 1.0f;
    public const float DefaultSoundVolume = 0.7f;
    public const float DefaultSfxVolume = 1.0f;
    public const float DefaultMouseSensitivity = 0.16f;

    public const float MinSensitivity = 0.05f;
    public const float MaxSensitivity = 0.60f;

    private const string KeyMainVolume = "CC_MainVolume";
    private const string KeySoundVolume = "CC_SoundVolume";
    private const string KeySfxVolume = "CC_SfxVolume";
    private const string KeyMouseSensitivity = "CC_MouseSensitivity";

    private static bool loaded;
    private static float mainVolume;
    private static float soundVolume;
    private static float sfxVolume;
    private static float mouseSensitivity;

    public static event Action OnSettingsChanged;

    public static float MainVolume
    {
        get
        {
            EnsureLoaded();
            return mainVolume;
        }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp01(value);
            mainVolume = clamped;
            PlayerPrefs.SetFloat(KeyMainVolume, clamped);
            AudioListener.volume = clamped;
            OnSettingsChanged?.Invoke();
        }
    }

    public static float SoundVolume
    {
        get
        {
            EnsureLoaded();
            return soundVolume;
        }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp01(value);
            soundVolume = clamped;
            PlayerPrefs.SetFloat(KeySoundVolume, clamped);
            OnSettingsChanged?.Invoke();
        }
    }

    public static float SfxVolume
    {
        get
        {
            EnsureLoaded();
            return sfxVolume;
        }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp01(value);
            sfxVolume = clamped;
            PlayerPrefs.SetFloat(KeySfxVolume, clamped);
            OnSettingsChanged?.Invoke();
        }
    }

    public static float MouseSensitivity
    {
        get
        {
            EnsureLoaded();
            return mouseSensitivity;
        }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            mouseSensitivity = clamped;
            PlayerPrefs.SetFloat(KeyMouseSensitivity, clamped);
            OnSettingsChanged?.Invoke();
        }
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        mainVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMainVolume, DefaultMainVolume));
        soundVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySoundVolume, DefaultSoundVolume));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, DefaultSfxVolume));
        mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeyMouseSensitivity, DefaultMouseSensitivity), MinSensitivity, MaxSensitivity);
        loaded = true;
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    public static void ApplyAll()
    {
        EnsureLoaded();
        AudioListener.volume = mainVolume;
        OnSettingsChanged?.Invoke();
    }

    public static void ResetDefaults()
    {
        loaded = true;
        mainVolume = DefaultMainVolume;
        soundVolume = DefaultSoundVolume;
        sfxVolume = DefaultSfxVolume;
        mouseSensitivity = DefaultMouseSensitivity;

        PlayerPrefs.SetFloat(KeyMainVolume, mainVolume);
        PlayerPrefs.SetFloat(KeySoundVolume, soundVolume);
        PlayerPrefs.SetFloat(KeySfxVolume, sfxVolume);
        PlayerPrefs.SetFloat(KeyMouseSensitivity, mouseSensitivity);

        Save();
        ApplyAll();
    }
}
