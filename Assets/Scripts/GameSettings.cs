using System;
using UnityEngine;

/// <summary>
/// Persists and applies player audio and mouse sensitivity preferences via PlayerPrefs,
/// and tracks session mode state for Progression vs. Freeplay.
/// </summary>
public static class GameSettings
{
    public enum GameMode
    {
        Freeplay = 0,
        Progression = 1
    }

    public const int ProgressionMaxStage = 4;
    public const int ProgressionTargetsPerStage = 10;

    public const float DefaultMainVolume = 1.0f;
    public const float DefaultSoundVolume = 0.7f;
    public const float DefaultSfxVolume = 1.0f;
    public const float DefaultMouseSensitivity = 0.16f;

    public const int DefaultDifficulty = 2;
    public const bool DefaultInfiniteAmmo = false;
    public const bool DefaultInfiniteLife = false;
    public const bool DefaultInfiniteTime = false;
    public const int DefaultEnemyQuota = 10;

    public const float MinSensitivity = 0.05f;
    public const float MaxSensitivity = 0.60f;

    private const string KeyMainVolume = "CC_MainVolume";
    private const string KeySoundVolume = "CC_SoundVolume";
    private const string KeySfxVolume = "CC_SfxVolume";
    private const string KeyMouseSensitivity = "CC_MouseSensitivity";
    private const string KeyDifficulty = "CC_Difficulty";
    private const string KeyInfiniteAmmo = "CC_InfiniteAmmo";
    private const string KeyInfiniteLife = "CC_InfiniteLife";
    private const string KeyInfiniteTime = "CC_InfiniteTime";
    private const string KeyEnemyQuota = "CC_EnemyQuota";

    private static bool loaded;
    private static float mainVolume;
    private static float soundVolume;
    private static float sfxVolume;
    private static float mouseSensitivity;
    private static int difficulty;
    private static bool infiniteAmmo;
    private static bool infiniteLife;
    private static bool infiniteTime;
    private static int enemyQuota;

    public static event Action OnSettingsChanged;

    private static GameMode activeGameMode = GameMode.Freeplay;
    private static int progressionStage = 1;

    /// <summary>
    /// Current session mode chosen after pressing Play (Freeplay vs. Progression).
    /// </summary>
    public static GameMode ActiveGameMode
    {
        get => activeGameMode;
        set => activeGameMode = value;
    }

    /// <summary>
    /// Current stage (1..4) when playing Progression mode.
    /// </summary>
    public static int ProgressionStage
    {
        get => progressionStage;
        set => progressionStage = Mathf.Clamp(value, 1, ProgressionMaxStage);
    }

    public static bool IsProgression => activeGameMode == GameMode.Progression;
    public static int EffectiveDifficulty => IsProgression ? Mathf.Clamp(progressionStage, 1, ProgressionMaxStage) : Difficulty;
    public static bool EffectiveInfiniteAmmo => !IsProgression && InfiniteAmmo;
    public static bool EffectiveInfiniteLife => !IsProgression && InfiniteLife;
    public static bool EffectiveInfiniteTime => !IsProgression && InfiniteTime;
    public static int EffectiveEnemyQuota => IsProgression ? ProgressionTargetsPerStage : EnemyQuota;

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

    public static int Difficulty
    {
        get
        {
            EnsureLoaded();
            return difficulty;
        }
        set
        {
            EnsureLoaded();
            int clamped = Mathf.Clamp(value, 1, 4);
            difficulty = clamped;
            PlayerPrefs.SetInt(KeyDifficulty, clamped);
            OnSettingsChanged?.Invoke();
        }
    }

    public static bool InfiniteAmmo
    {
        get
        {
            EnsureLoaded();
            return infiniteAmmo;
        }
        set
        {
            EnsureLoaded();
            infiniteAmmo = value;
            PlayerPrefs.SetInt(KeyInfiniteAmmo, value ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }
    }

    public static bool InfiniteLife
    {
        get
        {
            EnsureLoaded();
            return infiniteLife;
        }
        set
        {
            EnsureLoaded();
            infiniteLife = value;
            PlayerPrefs.SetInt(KeyInfiniteLife, value ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }
    }

    public static bool InfiniteTime
    {
        get
        {
            EnsureLoaded();
            return infiniteTime;
        }
        set
        {
            EnsureLoaded();
            infiniteTime = value;
            PlayerPrefs.SetInt(KeyInfiniteTime, value ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }
    }

    public static int EnemyQuota
    {
        get
        {
            EnsureLoaded();
            return enemyQuota;
        }
        set
        {
            EnsureLoaded();
            int snapped = value <= 10 ? 10 : (value <= 20 ? 20 : 30);
            enemyQuota = snapped;
            PlayerPrefs.SetInt(KeyEnemyQuota, snapped);
            OnSettingsChanged?.Invoke();
        }
    }

    public static float GetRecommendedRoundDuration()
    {
        EnsureLoaded();
        return GetRecommendedRoundDurationFor(EffectiveDifficulty, EffectiveEnemyQuota);
    }

    public static float GetRecommendedRoundDurationFor(int diff, int quota)
    {
        int tier = Mathf.Clamp(quota / 10, 1, 3);
        float baseTime = 30f + (tier - 1) * 25f;
        float diffBonus = diff == 3 ? tier * 10f : (diff == 4 ? tier * 15f : 0f);
        return baseTime + diffBonus;
    }

    public static string GetProgressionUnlockSummary(int stage)
    {
        return stage switch
        {
            1 => "RIFLE ONLY [1]",
            2 => "NEW WEAPON UNLOCKED: KNIFE [3]",
            3 => "NEW WEAPON UNLOCKED: REVOLVER [2]",
            4 => "FINAL STAGE — FULL ARSENAL DEPLOYED",
            _ => "RIFLE ONLY [1]"
        };
    }

    public static string GetDifficultyDescription(int diff)
    {
        return diff switch
        {
            1 => "DIFFICULTY 1: 1-shot all hits, enemies do not shoot back",
            2 => "DIFFICULTY 2: Default (1-shot head / 2-shot body), enemies shoot back",
            3 => "DIFFICULTY 3: Enemies have energy shields & shoot back",
            4 => "DIFFICULTY 4: Moving enemies with shields that shoot back",
            _ => "DIFFICULTY 2: Default"
        };
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        mainVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMainVolume, DefaultMainVolume));
        soundVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySoundVolume, DefaultSoundVolume));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, DefaultSfxVolume));
        mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeyMouseSensitivity, DefaultMouseSensitivity), MinSensitivity, MaxSensitivity);
        difficulty = Mathf.Clamp(PlayerPrefs.GetInt(KeyDifficulty, DefaultDifficulty), 1, 4);
        infiniteAmmo = PlayerPrefs.GetInt(KeyInfiniteAmmo, DefaultInfiniteAmmo ? 1 : 0) != 0;
        infiniteLife = PlayerPrefs.GetInt(KeyInfiniteLife, DefaultInfiniteLife ? 1 : 0) != 0;
        infiniteTime = PlayerPrefs.GetInt(KeyInfiniteTime, DefaultInfiniteTime ? 1 : 0) != 0;
        int q = PlayerPrefs.GetInt(KeyEnemyQuota, DefaultEnemyQuota);
        enemyQuota = q <= 10 ? 10 : (q <= 20 ? 20 : 30);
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
        difficulty = DefaultDifficulty;
        infiniteAmmo = DefaultInfiniteAmmo;
        infiniteLife = DefaultInfiniteLife;
        infiniteTime = DefaultInfiniteTime;
        enemyQuota = DefaultEnemyQuota;

        PlayerPrefs.SetFloat(KeyMainVolume, mainVolume);
        PlayerPrefs.SetFloat(KeySoundVolume, soundVolume);
        PlayerPrefs.SetFloat(KeySfxVolume, sfxVolume);
        PlayerPrefs.SetFloat(KeyMouseSensitivity, mouseSensitivity);
        PlayerPrefs.SetInt(KeyDifficulty, difficulty);
        PlayerPrefs.SetInt(KeyInfiniteAmmo, 0);
        PlayerPrefs.SetInt(KeyInfiniteLife, 0);
        PlayerPrefs.SetInt(KeyInfiniteTime, 0);
        PlayerPrefs.SetInt(KeyEnemyQuota, enemyQuota);

        Save();
        ApplyAll();
    }
}
