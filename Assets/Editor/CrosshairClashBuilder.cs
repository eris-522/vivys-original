using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Automated builder and validator for Crosshair Clash.
/// Generates audio SFX, URP materials, horizontal bullet/enemy/pickup prefabs,
/// upgrades the desert map, player model, head-level camera, rifle rig, and UI,
/// and validates every serialized reference and scene constraint.
/// </summary>
public static class CrosshairClashBuilder
{
    private const string SourceScenePath = "Assets/ShootingGame.unity";
    private const string TargetScenePath = "Assets/Scenes/ShootingGame.unity";
    private const string StartScreenScenePath = "Assets/Scenes/StartScreen.unity";

    private const string StartVideoPath = "Assets/startscreen_bg.mp4";
    private const string StartLogoPath = "Assets/startscreen_logo.png";
    private const string StartPlayBtnPath = "Assets/startscreen_stat 1.png";
    private const string StartSettingsBtnPath = "Assets/startscreen_settings 1.png";
    private const string StartQuitBtnPath = "Assets/startscreen_quit.png";
    private const string StartVideoRTPath = "Assets/Materials/StartScreenVideoRT.renderTexture";
    private const string WesternFontPath = "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/BouWeste SDF.asset";

    private const string AudioDir = "Assets/Audio";
    private const string AnimationsDir = "Assets/Animations/Weapons";
    private const string PlayerAnimationsDir = "Assets/Animations/Player";
    private const string MaterialsDir = "Assets/Materials/Generated";
    private const string StylizedMaterialsDir = "Assets/Materials/Stylized";
    private const string PrefabsDir = "Assets/Prefabs";

    private const string SoldierModelPath = "Assets/LowPolySoldiers_demo/models/Soldier_demo.FBX";
    private const string SoldierIdlePath = "Assets/LowPolySoldiers_demo/animation/demo_combat_idle.FBX";
    private const string SoldierRunPath = "Assets/LowPolySoldiers_demo/animation/demo_combat_run.FBX";
    private const string SoldierShootPath = "Assets/LowPolySoldiers_demo/animation/demo_combat_shoot.FBX";
    private const string UalStandardPath = "Assets/UAL1_Standard.fbx";

    private const int LayerDefault = 0;
    private const int LayerMinimapOnly = 8;
    private const int LayerPlayerBody = 9;

    [MenuItem("Crosshair Clash/Rebuild & Validate Project")]
    public static void BuildAll()
    {
        Debug.Log("[CrosshairClashBuilder] Starting full project rebuild & validation...");

        ConfigureProjectSettingsAndLayers();
        Dictionary<string, AudioClip> audioClips = GenerateAndLoadAudioClips();
        Dictionary<string, Material> mats = CreateGeneratedMaterials();

        GameObject horizontalBulletPrefab = BuildHorizontalBulletPrefab(mats);
        GameObject enemyProjectilePrefab = BuildEnemyProjectilePrefab(mats);
        GameObject enemyTargetPrefab = BuildTacticalEnemyTargetPrefab(mats, enemyProjectilePrefab);
        GameObject ammoPickupPrefab = BuildAmmoPickupPrefab(mats);

        RebuildMainScene(audioClips, mats, horizontalBulletPrefab, enemyTargetPrefab, ammoPickupPrefab);
        if (!File.Exists(StartScreenScenePath))
            BuildStartScreenScene(audioClips);
        ConfigureBuildSettings();

        if (File.Exists(SourceScenePath))
            AssetDatabase.DeleteAsset(SourceScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        ValidateAll();
        Debug.Log("[CrosshairClashBuilder] Rebuild and validation completed successfully with 0 errors!");
    }

    // -------------------------------------------------------------------------
    // 1. Project Settings & Layers
    // -------------------------------------------------------------------------
    private static void ConfigureProjectSettingsAndLayers()
    {
        PlayerSettings.productName = "Crosshair Clash";

        UnityEngine.Object[] tagManagers = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tagManagers != null && tagManagers.Length > 0)
        {
            SerializedObject tagManager = new SerializedObject(tagManagers[0]);
            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp != null && layersProp.isArray)
            {
                SetLayerName(layersProp, LayerMinimapOnly, "MinimapOnly");
                SetLayerName(layersProp, LayerPlayerBody, "PlayerBody");
                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void SetLayerName(SerializedProperty layersProp, int index, string layerName)
    {
        if (index < layersProp.arraySize)
        {
            SerializedProperty prop = layersProp.GetArrayElementAtIndex(index);
            if (prop != null) prop.stringValue = layerName;
        }
    }

    // -------------------------------------------------------------------------
    // 2. Procedural WAV Audio Generation
    // -------------------------------------------------------------------------
    private static Dictionary<string, AudioClip> GenerateAndLoadAudioClips()
    {
        if (!Directory.Exists(AudioDir))
            Directory.CreateDirectory(AudioDir);

        const int sampleRate = 22050;
        var specs = new Dictionary<string, Func<float[]>>
        {
            ["gunshot"] = () => SynthGunshot(sampleRate),
            ["reload_start"] = () => SynthClick(sampleRate, 0.14f, 650f, 340f),
            ["reload_complete"] = () => SynthDoubleClick(sampleRate),
            ["empty_click"] = () => SynthClick(sampleRate, 0.08f, 1200f, 800f),
            ["body_hit"] = () => SynthToneBurst(sampleRate, 0.09f, 520f, 320f, 0.55f),
            ["headshot"] = () => SynthChime(sampleRate, new[] { 1320f, 1760f }, 0.18f, 0.65f),
            ["target_eliminated"] = () => SynthToneBurst(sampleRate, 0.22f, 440f, 880f, 0.6f),
            ["enemy_shot"] = () => SynthLaser(sampleRate, 0.18f, 780f, 220f),
            ["enemy_spawn"] = () => SynthEnemySpawn(sampleRate),
            ["player_hurt"] = () => SynthToneBurst(sampleRate, 0.22f, 190f, 85f, 0.7f),
            ["fall_damage"] = () => SynthThud(sampleRate, 0.26f),
            ["ammo_pickup"] = () => SynthChime(sampleRate, new[] { 660f, 880f, 1180f }, 0.24f, 0.55f),
            ["countdown_10s"] = () => SynthCountdown10s(sampleRate),
            ["countdown_tick"] = () => SynthClick(sampleRate, 0.08f, 1020f, 760f),
            ["shield_break"] = () => SynthShieldBreak(sampleRate),
            ["victory"] = () => SynthVictoryFanfare(sampleRate),
            ["defeat"] = () => SynthDefeatStinger(sampleRate),
            ["ui_hover"] = () => SynthUiHover(sampleRate),
            ["ui_click"] = () => SynthUiClick(sampleRate),
            ["footstep_01"] = () => SynthFootstep(sampleRate, 701),
            ["footstep_02"] = () => SynthFootstep(sampleRate, 702),
            ["footstep_03"] = () => SynthFootstep(sampleRate, 703),
            ["slide_whoosh"] = () => SynthSlideWhoosh(sampleRate)
        };

        foreach (var kv in specs)
        {
            string wavPath = $"{AudioDir}/{kv.Key}.wav";
            if (!File.Exists(wavPath) || new FileInfo(wavPath).Length <= 44)
                WriteWavFile(wavPath, sampleRate, kv.Value());
        }

        AssetDatabase.Refresh();

        var clips = new Dictionary<string, AudioClip>();
        foreach (string key in specs.Keys)
        {
            string wavPath = $"{AudioDir}/{key}.wav";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
            if (clip == null)
                throw new Exception($"[CrosshairClashBuilder] Failed to load generated AudioClip: {wavPath}");
            clips[key] = clip;
        }

        // Load user-provided knife SFX clips extracted into Assets/Audio
        foreach (string knifeKey in new[] { "knife_equip", "knife_slash_01", "knife_slash_02", "knife_heavy" })
        {
            string wavPath = $"{AudioDir}/{knifeKey}.wav";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
            if (clip == null)
                throw new Exception($"[CrosshairClashBuilder] Missing knife AudioClip at {wavPath}");
            clips[knifeKey] = clip;
        }

        return clips;
    }

    private static float[] SynthGunshot(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.22f);
        float[] data = new float[len];
        System.Random rng = new System.Random(101);
        float lp = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 24f);
            float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(170f, 48f, Mathf.Clamp01(t * 9f)) * t) * Mathf.Exp(-t * 32f);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, white, 0.35f);
            data[i] = Mathf.Clamp((lp * 0.72f + punch * 0.65f) * env, -0.95f, 0.95f);
        }
        return data;
    }

    private static float[] SynthClick(int sr, float dur, float fStart, float fEnd)
    {
        int len = Mathf.RoundToInt(sr * dur);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * (8f / dur));
            float freq = Mathf.Lerp(fStart, fEnd, t / dur);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.6f;
        }
        return data;
    }

    private static float[] SynthDoubleClick(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.22f);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float c1 = Mathf.Sin(2f * Mathf.PI * 760f * t) * Mathf.Exp(-t * 45f);
            float t2 = Mathf.Max(0f, t - 0.09f);
            float c2 = t >= 0.09f ? Mathf.Sin(2f * Mathf.PI * 1080f * t2) * Mathf.Exp(-t2 * 40f) : 0f;
            data[i] = Mathf.Clamp((c1 * 0.5f + c2 * 0.65f), -0.9f, 0.9f);
        }
        return data;
    }

    private static float[] SynthToneBurst(int sr, float dur, float fStart, float fEnd, float amp)
    {
        int len = Mathf.RoundToInt(sr * dur);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * (4.5f / dur));
            float freq = Mathf.Lerp(fStart, fEnd, t / dur);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
        }
        return data;
    }

    private static float[] SynthLaser(int sr, float dur, float fStart, float fEnd)
    {
        int len = Mathf.RoundToInt(sr * dur);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 14f);
            float freq = Mathf.Lerp(fStart, fEnd, Mathf.Pow(t / dur, 0.65f));
            float sig = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * freq * t);
            data[i] = Mathf.Clamp(sig * env * 0.5f, -0.9f, 0.9f);
        }
        return data;
    }

    private static float[] SynthThud(int sr, float dur)
    {
        int len = Mathf.RoundToInt(sr * dur);
        float[] data = new float[len];
        System.Random rng = new System.Random(202);
        float lp = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 16f);
            float bass = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 38f, t / dur) * t);
            lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.15f);
            data[i] = Mathf.Clamp((bass * 0.7f + lp * 0.4f) * env, -0.95f, 0.95f);
        }
        return data;
    }

    private static float[] SynthChime(int sr, float[] notes, float dur, float amp)
    {
        int len = Mathf.RoundToInt(sr * dur);
        float[] data = new float[len];
        float seg = dur / notes.Length;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - n * seg * 0.75f;
                if (nt >= 0f)
                {
                    float env = Mathf.Exp(-nt * 9f);
                    sum += Mathf.Sin(2f * Mathf.PI * notes[n] * nt) * env;
                }
            }
            data[i] = Mathf.Clamp(sum * (amp / Mathf.Max(1, notes.Length * 0.5f)), -0.9f, 0.9f);
        }
        return data;
    }

    private static float[] SynthEnemySpawn(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.34f);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Sin(Mathf.Min(1f, t / 0.04f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 7.5f);
            float sweep = Mathf.Lerp(210f, 690f, Mathf.Pow(t / 0.34f, 0.65f));
            float sub = Mathf.Sin(2f * Mathf.PI * sweep * t);
            float overtone = Mathf.Sin(2f * Mathf.PI * (sweep * 1.5f) * t) * 0.45f;
            float pingT = Mathf.Max(0f, t - 0.11f);
            float ping = t >= 0.11f ? Mathf.Sin(2f * Mathf.PI * 980f * pingT) * Mathf.Exp(-pingT * 14f) * 0.55f : 0f;
            data[i] = Mathf.Clamp((sub + overtone) * env * 0.55f + ping, -0.92f, 0.92f);
        }
        return data;
    }

    private static float[] SynthUiHover(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.055f);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 75f);
            float sig = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(620f, 920f, t / 0.055f) * t);
            data[i] = Mathf.Clamp(sig * env * 0.48f, -0.8f, 0.8f);
        }
        return data;
    }

    private static float[] SynthUiClick(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.095f);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float c1 = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 68f) * 0.65f;
            float t2 = Mathf.Max(0f, t - 0.025f);
            float c2 = t >= 0.025f ? Mathf.Sin(2f * Mathf.PI * 1040f * t2) * Mathf.Exp(-t2 * 52f) * 0.55f : 0f;
            data[i] = Mathf.Clamp(c1 + c2, -0.9f, 0.9f);
        }
        return data;
    }

    private static float[] SynthCountdown10s(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.36f);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float p1 = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 24f) * 0.58f;
            float t2 = Mathf.Max(0f, t - 0.14f);
            float p2 = t >= 0.14f ? Mathf.Sin(2f * Mathf.PI * 1318.5f * t2) * Mathf.Exp(-t2 * 16f) * 0.68f : 0f;
            data[i] = Mathf.Clamp(p1 + p2, -0.92f, 0.92f);
        }
        return data;
    }

    private static float[] SynthShieldBreak(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.34f);
        float[] data = new float[len];
        System.Random rng = new System.Random(404);
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 11f);
            float sweep = Mathf.Lerp(1750f, 360f, Mathf.Pow(t / 0.34f, 0.55f));
            float tone = Mathf.Sin(2f * Mathf.PI * sweep * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * (sweep * 1.41f) * t);
            float shatter = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 24f) * 0.45f;
            data[i] = Mathf.Clamp((tone * 0.42f * env) + shatter, -0.92f, 0.92f);
        }
        return data;
    }

    private static float[] SynthVictoryFanfare(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.95f);
        float[] data = new float[len];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
        float[] starts = { 0f, 0.12f, 0.24f, 0.38f };
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - starts[n];
                if (nt >= 0f)
                {
                    float decay = n == notes.Length - 1 ? 3.8f : 7.5f;
                    float env = Mathf.Sin(Mathf.Min(1f, nt / 0.015f) * Mathf.PI * 0.5f) * Mathf.Exp(-nt * decay);
                    float wave = Mathf.Sin(2f * Mathf.PI * notes[n] * nt) + 0.32f * Mathf.Sin(4f * Mathf.PI * notes[n] * nt);
                    sum += wave * env;
                }
            }
            data[i] = Mathf.Clamp(sum * 0.34f, -0.94f, 0.94f);
        }
        return data;
    }

    private static float[] SynthDefeatStinger(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.95f);
        float[] data = new float[len];
        float[] notes = { 349.23f, 311.13f, 261.63f, 196.00f };
        float[] starts = { 0f, 0.16f, 0.32f, 0.48f };
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float nt = t - starts[n];
                if (nt >= 0f)
                {
                    float decay = n == notes.Length - 1 ? 3.6f : 6.5f;
                    float env = Mathf.Sin(Mathf.Min(1f, nt / 0.02f) * Mathf.PI * 0.5f) * Mathf.Exp(-nt * decay);
                    float wave = Mathf.Sin(2f * Mathf.PI * notes[n] * nt) + 0.38f * Mathf.Sin(2f * Mathf.PI * (notes[n] * 0.5f) * nt);
                    sum += wave * env;
                }
            }
            data[i] = Mathf.Clamp(sum * 0.36f, -0.94f, 0.94f);
        }
        return data;
    }

    private static float[] SynthFootstep(int sr, int seed)
    {
        int len = Mathf.RoundToInt(sr * 0.14f);
        float[] data = new float[len];
        System.Random rng = new System.Random(seed);
        float prevNoise = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            // Soft desert boot heel thud + dry sand/gravel grit crunch
            float thudEnv = Mathf.Exp(-t * 36f);
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(118f, 52f, t / 0.14f) * t) * thudEnv * 0.58f;

            float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
            float grit = (raw - prevNoise * 0.65f);
            prevNoise = raw;
            float gritEnv = Mathf.Sin(Mathf.Min(1f, t / 0.012f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 24f);
            data[i] = Mathf.Clamp(thud + grit * gritEnv * 0.32f, -0.85f, 0.85f);
        }
        return data;
    }

    private static float[] SynthSlideWhoosh(int sr)
    {
        int len = Mathf.RoundToInt(sr * 0.62f);
        float[] data = new float[len];
        System.Random rng = new System.Random(905);
        float low = 0f, prev = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Sin(Mathf.Min(1f, t / 0.08f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 3.8f);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            low = Mathf.Lerp(low, white, 0.16f);
            float grit = white - prev * 0.55f;
            prev = white;
            data[i] = Mathf.Clamp((low * 0.55f + grit * 0.25f) * env, -0.85f, 0.85f);
        }
        return data;
    }

    private static void WriteWavFile(string path, int sampleRate, float[] samples)
    {
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            int byteLength = samples.Length * 2;
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + byteLength);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(byteLength);

            for (int i = 0; i < samples.Length; i++)
            {
                short val = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                bw.Write(val);
            }
        }
    }

    // -------------------------------------------------------------------------
    // 3. URP Materials
    // -------------------------------------------------------------------------
    private static Dictionary<string, Material> CreateGeneratedMaterials()
    {
        if (!Directory.Exists(MaterialsDir))
            Directory.CreateDirectory(MaterialsDir);
        if (!Directory.Exists(StylizedMaterialsDir))
            Directory.CreateDirectory(StylizedMaterialsDir);

        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
        Shader particleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlit;
        Shader shieldShader = Shader.Find("Custom/StylizedEnemyShield") ?? unlit;

        var mats = new Dictionary<string, Material>
        {
            // Operative (Player)
            ["PlayerArmor"] = CreateMat("PlayerArmor", lit, new Color(0.22f, 0.28f, 0.21f), 0.1f, 0.45f),
            ["PlayerCloth"] = CreateMat("PlayerCloth", lit, new Color(0.54f, 0.46f, 0.35f), 0f, 0.25f),
            ["PlayerDark"] = CreateMat("PlayerDark", lit, new Color(0.14f, 0.16f, 0.18f), 0.2f, 0.5f),
            ["PlayerVisor"] = CreateMat("PlayerVisor", lit, new Color(0.15f, 0.72f, 0.9f), 0.7f, 0.85f, new Color(0.1f, 0.6f, 0.85f) * 1.4f),

            // First-Person Tactical Soldier Arms (Valorant-style viewmodel)
            ["FpsSleeve"] = CreateMat("FpsSleeve", lit, new Color(0.24f, 0.30f, 0.22f), 0.05f, 0.35f),
            ["FpsCuff"] = CreateMat("FpsCuff", lit, new Color(0.11f, 0.12f, 0.14f), 0.2f, 0.5f),
            ["FpsGlove"] = CreateMat("FpsGlove", lit, new Color(0.16f, 0.17f, 0.19f), 0.1f, 0.45f),
            ["FpsSkin"] = CreateMat("FpsSkin", lit, new Color(0.76f, 0.57f, 0.45f), 0f, 0.35f),

            // Tactical Combat Enemy
            ["EnemyArmor"] = CreateMat("EnemyArmor", lit, new Color(0.18f, 0.2f, 0.24f), 0.45f, 0.55f),
            ["EnemyTrim"] = CreateMat("EnemyTrim", lit, new Color(0.68f, 0.16f, 0.14f), 0.25f, 0.5f),
            ["EnemyHead"] = CreateMat("EnemyHead", lit, new Color(0.24f, 0.26f, 0.3f), 0.5f, 0.6f),
            ["EnemyVisor"] = CreateMat("EnemyVisor", unlit, new Color(1f, 0.28f, 0.12f), 0f, 0f, new Color(1f, 0.28f, 0.12f) * 2.2f),
            ["EnemyTelegraph"] = CreateMat("EnemyTelegraph", lit, new Color(0.6f, 0.12f, 0.08f), 0f, 0.8f, new Color(0.5f, 0.1f, 0.05f)),
            ["EnemyShield"] = CreateStylizedShieldMat(shieldShader),

            // Combat VFX & Projectiles
            ["Tracer"] = CreateMat("Tracer", particleUnlit, new Color(1f, 0.85f, 0.35f, 0.95f), 0f, 0f, new Color(1f, 0.82f, 0.28f) * 2f),
            ["MuzzleFlash"] = CreateMat("MuzzleFlash", unlit, new Color(1f, 0.82f, 0.32f), 0f, 0f, new Color(1f, 0.75f, 0.2f) * 3f),
            ["EnemyBolt"] = CreateMat("EnemyBolt", unlit, new Color(1f, 0.2f, 0.15f), 0f, 0f, new Color(1f, 0.2f, 0.15f) * 2.5f),

            // Pickups
            ["AmmoCrate"] = CreateMat("AmmoCrate", lit, new Color(0.26f, 0.36f, 0.22f), 0.15f, 0.35f),
            ["AmmoGold"] = CreateMat("AmmoGold", unlit, new Color(1f, 0.8f, 0.22f), 0f, 0f, new Color(1f, 0.78f, 0.18f) * 1.5f),

            // Minimap Blips (Unlit bright)
            ["BlipPlayer"] = CreateMat("BlipPlayer", unlit, new Color(0.22f, 0.95f, 0.45f)),
            ["BlipEnemy"] = CreateMat("BlipEnemy", unlit, new Color(1f, 0.22f, 0.22f)),
            ["BlipAmmo"] = CreateMat("BlipAmmo", unlit, new Color(1f, 0.82f, 0.2f)),

            // Stylized Exposed Wall Brick Variations (saved in Assets/Materials/Stylized)
            ["Brick_WarmSandstone"] = CreateStylizedMat("Brick_WarmSandstone", lit, new Color(0.79f, 0.64f, 0.48f), 0f, 0.20f),
            ["Brick_Terracotta"] = CreateStylizedMat("Brick_Terracotta", lit, new Color(0.71f, 0.41f, 0.28f), 0f, 0.22f),
            ["Brick_WeatheredClay"] = CreateStylizedMat("Brick_WeatheredClay", lit, new Color(0.62f, 0.49f, 0.39f), 0f, 0.18f),
            ["Brick_SunbakedOchre"] = CreateStylizedMat("Brick_SunbakedOchre", lit, new Color(0.83f, 0.71f, 0.55f), 0f, 0.24f)
        };

        return mats;
    }

    private static Material CreateStylizedMat(string name, Shader shader, Color baseColor, float metallic, float smoothness)
    {
        string path = $"{StylizedMaterialsDir}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateStylizedShieldMat(Shader shieldShader)
    {
        string path = $"{StylizedMaterialsDir}/EnemyEnergyShield.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shieldShader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shieldShader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.14f, 0.83f, 1.0f, 1.0f));
        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.55f, 0.95f, 1.0f, 1.0f));
        if (mat.HasProperty("_HitColor")) mat.SetColor("_HitColor", new Color(0.88f, 1.0f, 1.0f, 1.0f));
        if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 2.6f);
        if (mat.HasProperty("_FresnelIntensity")) mat.SetFloat("_FresnelIntensity", 1.65f);
        if (mat.HasProperty("_CenterAlpha")) mat.SetFloat("_CenterAlpha", 0.05f);
        if (mat.HasProperty("_GridScale")) mat.SetFloat("_GridScale", 14.0f);
        if (mat.HasProperty("_GridLineWidth")) mat.SetFloat("_GridLineWidth", 0.08f);
        if (mat.HasProperty("_GridIntensity")) mat.SetFloat("_GridIntensity", 0.42f);
        if (mat.HasProperty("_ScanSpeed")) mat.SetFloat("_ScanSpeed", 1.4f);
        if (mat.HasProperty("_ScanFrequency")) mat.SetFloat("_ScanFrequency", 18.0f);
        if (mat.HasProperty("_ScanIntensity")) mat.SetFloat("_ScanIntensity", 0.22f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateMat(string name, Shader shader, Color baseColor, float metallic = 0f, float smoothness = 0.4f, Color? emission = null)
    {
        string path = $"{MaterialsDir}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateTransparentMat(string name, Shader shader, Color baseColor, Color emission)
    {
        Material mat = CreateMat(name, shader, baseColor, 0f, 0f, emission);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // -------------------------------------------------------------------------
    // 4. Prefabs
    // -------------------------------------------------------------------------
    private static GameObject BuildHorizontalBulletPrefab(Dictionary<string, Material> mats)
    {
        if (!Directory.Exists(PrefabsDir))
            Directory.CreateDirectory(PrefabsDir);

        GameObject root = new GameObject("HorizontalBullet");
        BulletVisual bv = root.AddComponent<BulletVisual>();
        bv.speed = 115f;
        bv.maxLifetime = 0.3f;

        TrailRenderer trail = root.AddComponent<TrailRenderer>();
        trail.time = 0.045f;
        trail.startWidth = 0.032f;
        trail.endWidth = 0.004f;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.sharedMaterial = mats["Tracer"];

        string fbxPath = "Assets/- Guns/Low Poly Stylized Machine Guns/Models/5_56x45mm.fbx";
        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbxAsset == null)
            throw new Exception($"[CrosshairClashBuilder] Missing 5_56x45mm.fbx at {fbxPath}");

        GameObject meshChild = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
        meshChild.name = "BulletMesh";
        meshChild.transform.SetParent(root.transform, false);

        // Compute horizontal orientation dynamically from mesh bounds so longest axis aligns with +Z
        MeshFilter mf = meshChild.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            Vector3 size = b.size;
            Quaternion alignRot = Quaternion.identity;

            if (size.y >= size.x && size.y >= size.z)
            {
                // Upright along Y -> lay flat horizontally along +Z
                alignRot = Quaternion.Euler(90f, 0f, 0f);
            }
            else if (size.x >= size.y && size.x >= size.z)
            {
                // Along X -> rotate onto +Z
                alignRot = Quaternion.Euler(0f, -90f, 0f);
            }

            meshChild.transform.localRotation = alignRot;
            meshChild.transform.localScale = Vector3.one * 3.6f;

            // Center mesh locally on root origin
            Vector3 rotatedCenter = alignRot * (b.center * 3.6f);
            meshChild.transform.localPosition = -rotatedCenter;
        }

        Material ammoMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/- Guns/Low Poly Stylized Machine Guns/Materials/AmmoSet_Diffuse.mat");
        if (ammoMat != null)
        {
            foreach (var r in meshChild.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = ammoMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // Remove any accidental colliders
        foreach (var col in root.GetComponentsInChildren<Collider>())
            UnityEngine.Object.DestroyImmediate(col);

        string prefabPath = $"{PrefabsDir}/HorizontalBullet.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static GameObject BuildEnemyProjectilePrefab(Dictionary<string, Material> mats)
    {
        GameObject root = new GameObject("EnemyProjectile");
        EnemyProjectile ep = root.AddComponent<EnemyProjectile>();
        ep.speed = 17f;
        ep.damage = 12f;
        ep.lifeTime = 4f;

        SphereCollider col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.14f;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;

        TrailRenderer trail = root.AddComponent<TrailRenderer>();
        trail.time = 0.14f;
        trail.startWidth = 0.11f;
        trail.endWidth = 0.01f;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.sharedMaterial = mats["EnemyBolt"];

        GameObject boltMesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        boltMesh.name = "BoltMesh";
        UnityEngine.Object.DestroyImmediate(boltMesh.GetComponent<Collider>());
        boltMesh.transform.SetParent(root.transform, false);
        boltMesh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        boltMesh.transform.localScale = new Vector3(0.11f, 0.22f, 0.11f);
        Renderer mr = boltMesh.GetComponent<Renderer>();
        mr.sharedMaterial = mats["EnemyBolt"];
        mr.shadowCastingMode = ShadowCastingMode.Off;

        string prefabPath = $"{PrefabsDir}/EnemyProjectile.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static GameObject BuildTacticalEnemyTargetPrefab(Dictionary<string, Material> mats, GameObject enemyProjectilePrefab)
    {
        GameObject root = new GameObject("TacticalEnemyTarget");
        Target target = root.AddComponent<Target>();
        target.maxHealth = 100f;
        target.bodyDamage = 50f;
        target.headDamage = 100f;
        target.respawnDelay = 1.2f;
        target.canShootBack = true;
        target.detectionRange = 28f;
        target.fireCooldownMin = 2.6f;
        target.fireCooldownMax = 4.6f;
        target.telegraphDuration = 0.75f;
        target.lineOfSightMask = ~(1 << LayerMinimapOnly);
        target.enemyProjectilePrefab = enemyProjectilePrefab;

        GameObject visualRoot = new GameObject("VisualRoot");
        visualRoot.transform.SetParent(root.transform, false);
        target.visualRoot = visualRoot.transform;

        var flashRenderers = new List<Renderer>();

        // Legs / Pedestal
        flashRenderers.Add(CreatePrimitivePart("Leg_L", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(-0.17f, 0.36f, 0f), new Vector3(0.2f, 0.72f, 0.22f), Vector3.zero, mats["EnemyArmor"]));
        flashRenderers.Add(CreatePrimitivePart("Leg_R", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0.17f, 0.36f, 0f), new Vector3(0.2f, 0.72f, 0.22f), Vector3.zero, mats["EnemyArmor"]));

        // Pelvis & Torso
        flashRenderers.Add(CreatePrimitivePart("Pelvis", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 0.76f, 0f), new Vector3(0.52f, 0.14f, 0.3f), Vector3.zero, mats["EnemyTrim"]));
        flashRenderers.Add(CreatePrimitivePart("Torso", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 1.12f, 0f), new Vector3(0.58f, 0.58f, 0.34f), Vector3.zero, mats["EnemyArmor"]));
        flashRenderers.Add(CreatePrimitivePart("ChestPlate", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 1.16f, 0.16f), new Vector3(0.38f, 0.34f, 0.08f), Vector3.zero, mats["EnemyTrim"]));

        // Shoulders & Arms
        flashRenderers.Add(CreatePrimitivePart("Shoulder_L", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(-0.39f, 1.32f, 0f), new Vector3(0.22f, 0.22f, 0.26f), Vector3.zero, mats["EnemyTrim"]));
        flashRenderers.Add(CreatePrimitivePart("Arm_L", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(-0.4f, 1.0f, 0.04f), new Vector3(0.16f, 0.44f, 0.18f), new Vector3(-8f, 0f, 0f), mats["EnemyArmor"]));

        flashRenderers.Add(CreatePrimitivePart("Shoulder_R", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0.39f, 1.32f, 0f), new Vector3(0.22f, 0.22f, 0.26f), Vector3.zero, mats["EnemyTrim"]));
        flashRenderers.Add(CreatePrimitivePart("WeaponArm_R", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0.38f, 1.15f, 0.28f), new Vector3(0.16f, 0.16f, 0.58f), Vector3.zero, mats["EnemyArmor"]));

        // Telegraph emitter & MuzzlePoint
        Renderer telegraphOrb = CreatePrimitivePart("TelegraphOrb", PrimitiveType.Sphere, visualRoot.transform,
            new Vector3(0.38f, 1.15f, 0.59f), new Vector3(0.13f, 0.13f, 0.13f), Vector3.zero, mats["EnemyTelegraph"]);
        target.telegraphRenderer = telegraphOrb;

        GameObject muzzleObj = new GameObject("MuzzlePoint");
        muzzleObj.transform.SetParent(visualRoot.transform, false);
        muzzleObj.transform.localPosition = new Vector3(0.38f, 1.15f, 0.65f);
        Light telLight = muzzleObj.AddComponent<Light>();
        telLight.type = LightType.Point;
        telLight.color = new Color(1f, 0.25f, 0.1f);
        telLight.range = 3.5f;
        telLight.intensity = 0f;
        telLight.enabled = false;
        target.muzzlePoint = muzzleObj.transform;
        target.telegraphLight = telLight;

        // Distinct Head + Glowing Visor (Headshot Target!)
        flashRenderers.Add(CreatePrimitivePart("HeadHelmet", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 1.62f, 0f), new Vector3(0.34f, 0.34f, 0.34f), Vector3.zero, mats["EnemyHead"]));
        flashRenderers.Add(CreatePrimitivePart("HeadCrest", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 1.81f, 0f), new Vector3(0.16f, 0.08f, 0.36f), Vector3.zero, mats["EnemyTrim"]));
        CreatePrimitivePart("HeadVisor", PrimitiveType.Cube, visualRoot.transform,
            new Vector3(0f, 1.63f, 0.16f), new Vector3(0.28f, 0.12f, 0.05f), Vector3.zero, mats["EnemyVisor"]);

        target.flashRenderers = flashRenderers.ToArray();

        // Separate Hitboxes: Body (2 shots) and Head (1 shot)
        GameObject bodyHitObj = new GameObject("BodyHitbox");
        bodyHitObj.transform.SetParent(root.transform, false);
        BoxCollider bodyCol = bodyHitObj.AddComponent<BoxCollider>();
        bodyCol.center = new Vector3(0f, 0.72f, 0f);
        bodyCol.size = new Vector3(0.84f, 1.44f, 0.52f);
        TargetHitbox bodyHb = bodyHitObj.AddComponent<TargetHitbox>();
        bodyHb.ownerTarget = target;
        bodyHb.isHead = false;

        GameObject headHitObj = new GameObject("HeadHitbox");
        headHitObj.transform.SetParent(root.transform, false);
        SphereCollider headCol = headHitObj.AddComponent<SphereCollider>();
        headCol.center = new Vector3(0f, 1.63f, 0f);
        headCol.radius = 0.25f;
        TargetHitbox headHb = headHitObj.AddComponent<TargetHitbox>();
        headHb.ownerTarget = target;
        headHb.isHead = true;

        target.hitColliders = new Collider[] { bodyCol, headCol };

        // Fitted Stylized Energy Shield Capsule (active on Difficulty 3 & 4)
        GameObject shieldObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        shieldObj.name = "ShieldBarrier";
        CapsuleCollider shieldCol = shieldObj.GetComponent<CapsuleCollider>();
        shieldObj.transform.SetParent(visualRoot.transform, false);
        shieldObj.transform.localPosition = new Vector3(0f, 1.08f, 0f);
        shieldObj.transform.localScale = new Vector3(0.94f, 0.96f, 0.72f);

        Renderer shieldRenderer = shieldObj.GetComponent<Renderer>();
        shieldRenderer.sharedMaterial = mats["EnemyShield"];
        shieldRenderer.shadowCastingMode = ShadowCastingMode.Off;
        shieldRenderer.receiveShadows = false;

        TargetHitbox shieldHb = shieldObj.AddComponent<TargetHitbox>();
        shieldHb.ownerTarget = target;
        shieldHb.isHead = false;
        shieldHb.isShield = true;

        EnemyShieldVisual shieldVis = shieldObj.AddComponent<EnemyShieldVisual>();
        shieldVis.shieldRenderer = shieldRenderer;
        shieldVis.shieldCollider = shieldCol;

        shieldObj.SetActive(false);
        target.shieldVisual = shieldObj;
        target.shieldController = shieldVis;

        // World-Space Mini Health Bar (visible after 1 body shot)
        GameObject hpCanvasObj = new GameObject("WorldHealthBar");
        hpCanvasObj.transform.SetParent(root.transform, false);
        hpCanvasObj.transform.localPosition = new Vector3(0f, 2.08f, 0f);
        hpCanvasObj.transform.localScale = Vector3.one * 0.01f;
        Canvas hpCanvas = hpCanvasObj.AddComponent<Canvas>();
        hpCanvas.renderMode = RenderMode.WorldSpace;
        RectTransform hpCanvasRt = hpCanvasObj.GetComponent<RectTransform>();
        hpCanvasRt.sizeDelta = new Vector2(96f, 14f);

        GameObject hpBg = new GameObject("BG");
        hpBg.transform.SetParent(hpCanvasObj.transform, false);
        Image bgImg = hpBg.AddComponent<Image>();
        bgImg.color = new Color(0.08f, 0.08f, 0.1f, 0.85f);
        RectTransform bgRt = hpBg.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;

        GameObject hpFillObj = new GameObject("Fill");
        hpFillObj.transform.SetParent(hpBg.transform, false);
        Image fillImg = hpFillObj.AddComponent<Image>();
        fillImg.color = new Color(1f, 0.35f, 0.2f, 1f);
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        RectTransform fillRt = hpFillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(2f, 2f);
        fillRt.offsetMax = new Vector2(-2f, -2f);

        hpCanvasObj.SetActive(false);
        target.worldHealthBarRoot = hpCanvasObj;
        target.worldHealthFill = fillImg;

        // Minimap Blip (Layer 8 MinimapOnly, no shadow casting)
        GameObject blip = GameObject.CreatePrimitive(PrimitiveType.Quad);
        blip.name = "MinimapBlip";
        UnityEngine.Object.DestroyImmediate(blip.GetComponent<Collider>());
        blip.layer = LayerMinimapOnly;
        blip.transform.SetParent(root.transform, false);
        blip.transform.localPosition = new Vector3(0f, 5f, 0f);
        blip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        blip.transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
        Renderer blipRenderer = blip.GetComponent<Renderer>();
        blipRenderer.sharedMaterial = mats["BlipEnemy"];
        blipRenderer.shadowCastingMode = ShadowCastingMode.Off;
        blipRenderer.receiveShadows = false;
        target.minimapBlip = blip;

        string prefabPath = $"{PrefabsDir}/TacticalEnemyTarget.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static GameObject BuildAmmoPickupPrefab(Dictionary<string, Material> mats)
    {
        GameObject root = new GameObject("AmmoPickup");
        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.45f, 0f);
        trigger.radius = 1.05f;

        AmmoPickup pickup = root.AddComponent<AmmoPickup>();
        pickup.ammoAmount = 19;
        pickup.respawnTime = 12f;
        pickup.triggerCollider = trigger;

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.32f, 0f);
        pickup.visualRoot = visual.transform;

        CreatePrimitivePart("CrateBase", PrimitiveType.Cube, visual.transform,
            Vector3.zero, new Vector3(0.56f, 0.34f, 0.38f), Vector3.zero, mats["AmmoCrate"]);
        CreatePrimitivePart("CrateBand", PrimitiveType.Cube, visual.transform,
            new Vector3(0f, 0.02f, 0f), new Vector3(0.58f, 0.08f, 0.4f), Vector3.zero, mats["AmmoGold"]);
        CreatePrimitivePart("GlowRing", PrimitiveType.Cylinder, visual.transform,
            new Vector3(0f, -0.22f, 0f), new Vector3(0.85f, 0.015f, 0.85f), Vector3.zero, mats["AmmoGold"]);

        // 3 horizontal 5_56x45mm cartridges on top
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Guns/Low Poly Stylized Machine Guns/Models/5_56x45mm.fbx");
        Material ammoMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/- Guns/Low Poly Stylized Machine Guns/Materials/AmmoSet_Diffuse.mat");
        if (fbx != null)
        {
            for (int i = -1; i <= 1; i++)
            {
                GameObject r = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                r.transform.SetParent(visual.transform, false);
                r.transform.localPosition = new Vector3(i * 0.11f, 0.21f, -0.08f);
                r.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                r.transform.localScale = Vector3.one * 2.5f;
                if (ammoMat != null)
                {
                    foreach (var mr in r.GetComponentsInChildren<MeshRenderer>())
                        mr.sharedMaterial = ammoMat;
                }
            }
        }

        GameObject blip = GameObject.CreatePrimitive(PrimitiveType.Quad);
        blip.name = "MinimapBlip";
        UnityEngine.Object.DestroyImmediate(blip.GetComponent<Collider>());
        blip.layer = LayerMinimapOnly;
        blip.transform.SetParent(root.transform, false);
        blip.transform.localPosition = new Vector3(0f, 4.5f, 0f);
        blip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        blip.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
        Renderer blipRenderer = blip.GetComponent<Renderer>();
        blipRenderer.sharedMaterial = mats["BlipAmmo"];
        blipRenderer.shadowCastingMode = ShadowCastingMode.Off;
        blipRenderer.receiveShadows = false;
        pickup.minimapBlip = blip;

        string prefabPath = $"{PrefabsDir}/AmmoPickup.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static Renderer CreatePrimitivePart(
        string name, PrimitiveType type, Transform parent,
        Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localEulerAngles = localEuler;
        Renderer r = go.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        return r;
    }

    // -------------------------------------------------------------------------
    // 5. Rebuild & Upgrade Main Scene -> Assets/Scenes/ShootingGame.unity
    // -------------------------------------------------------------------------
    private static void RebuildMainScene(
        Dictionary<string, AudioClip> audioClips,
        Dictionary<string, Material> mats,
        GameObject horizontalBulletPrefab,
        GameObject enemyTargetPrefab,
        GameObject ammoPickupPrefab)
    {
        string sceneToLoad = File.Exists(SourceScenePath) ? SourceScenePath : TargetScenePath;
        Scene scene = EditorSceneManager.OpenScene(sceneToLoad, OpenSceneMode.Single);

        if (!Directory.Exists("Assets/Scenes"))
            Directory.CreateDirectory("Assets/Scenes");

        // Clean missing scripts on all scene GameObjects
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            }
        }

        // 5A. Lighting cleanup (remove duplicate Directional Light, add desert atmosphere)
        SetupLighting();

        // 5B. Map upgrades (perimeter enclosure, tactical cover, widened bridges, ladder triggers)
        SetupMapUpgrades();
        SetupWallBricks(mats);

        // 5C. Remove old single PracticeTarget if present
        GameObject oldTarget = GameObject.Find("PracticeTarget");
        if (oldTarget != null)
            UnityEngine.Object.DestroyImmediate(oldTarget);

        // 5D. Player, Head-Level Camera, Player Model, Weapon Rig, Minimap Camera
        SetupPlayerAndWeapon(audioClips, mats, horizontalBulletPrefab, out PlayerController playerCtrl, out MouseLook mouseLook,
            out PlayerHealth playerHealth, out WeaponController weaponCtrl, out Transform spawnPoint);

        // 5E. Spawn Points, 6 Multi-Tier Enemy Targets, 5 Ammo Pickups
        SetupTargetsAndPickups(enemyTargetPrefab, ammoPickupPrefab,
            out Transform[] spawnPoints, out Target[] activeTargets, out AmmoPickup[] pickups);

        // 5F. Polished Tactical Canvas UI
        UIManager uiManager = RebuildTacticalUI();

        // 5G. Managers (GameManager, TimerManager, AudioManager)
        SetupManagers(audioClips, uiManager, playerCtrl, mouseLook, weaponCtrl, playerHealth,
            spawnPoint, spawnPoints, activeTargets, pickups);

        // 5H. Modular Stylized-3D Visuals Rig (Lighting, Post-Processing, Height Plaster Variation)
        SetupVisualsRig();

        // Save into Assets/Scenes/ShootingGame.unity
        EditorSceneManager.SaveScene(scene, TargetScenePath);
    }

    private static void SetupLighting()
    {
        Light[] lights = UnityEngine.Object.FindObjectsByType<Light>();
        Light primaryDir = null;
        foreach (Light l in lights)
        {
            if (l.type != LightType.Directional) continue;
            if (primaryDir == null)
            {
                primaryDir = l;
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(l.gameObject);
            }
        }

        if (primaryDir == null)
        {
            GameObject dirObj = new GameObject("Directional Light");
            primaryDir = dirObj.AddComponent<Light>();
            primaryDir.type = LightType.Directional;
        }

        primaryDir.transform.rotation = Quaternion.Euler(44f, -36f, 0f);
        primaryDir.color = new Color(1f, 0.90f, 0.72f);
        primaryDir.intensity = 1.45f;
        primaryDir.shadows = LightShadows.Soft;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.58f, 0.72f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.38f, 0.48f, 0.62f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.29f, 0.37f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.84f, 0.76f, 0.64f);
        RenderSettings.fogStartDistance = 28f;
        RenderSettings.fogEndDistance = 105f;
    }

    private static void SetupVisualsRig()
    {
        GameObject oldRig = GameObject.Find("VisualsRig");
        if (oldRig != null)
            UnityEngine.Object.DestroyImmediate(oldRig);

        GameObject rig = new GameObject("VisualsRig");

        Light sunLight = null;
        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>())
        {
            if (l.type == LightType.Directional && l.enabled)
            {
                sunLight = l;
                break;
            }
        }

        StylizedLightingRig lightingRig = rig.AddComponent<StylizedLightingRig>();
        lightingRig.sunLight = sunLight;

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null)
                camData.renderPostProcessing = true;
        }

        StylizedPostProcessController ppCtrl = rig.AddComponent<StylizedPostProcessController>();
        ppCtrl.targetCamera = mainCam;

        GameObject env = GameObject.Find("Environment");
        HeightBasedPlasterVariation plasterVar = rig.AddComponent<HeightBasedPlasterVariation>();
        plasterVar.environmentRoot = env != null ? env.transform : null;
    }

    private static void SetupMapUpgrades()
    {
        GameObject env = GameObject.Find("Environment");
        if (env == null)
            env = new GameObject("Environment");

        // Remove previous upgrade container if rebuilding
        Transform oldUpgrades = env.transform.Find("MapUpgrades");
        if (oldUpgrades != null)
            UnityEngine.Object.DestroyImmediate(oldUpgrades.gameObject);

        GameObject upgrades = new GameObject("MapUpgrades");
        upgrades.transform.SetParent(env.transform, false);

        // Ensure BG ground plane has clean material
        GameObject bg = GameObject.Find("BG");
        Material bgMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/- Map/Materials/LowPolyFPSLite_BG.mat");
        if (bg != null && bgMat != null)
        {
            Renderer r = bg.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = bgMat;
        }

        // Load map prefabs
        GameObject wall03 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/Wall_03.prefab");
        GameObject wall06 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/Wall_06.prefab");
        GameObject wallPart = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/WallPart_01.prefab");
        GameObject box01 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/Box_01.prefab");
        GameObject plank01 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/WoodPlank_01.prefab");
        GameObject jug01 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/Jug_01.prefab");

        // Perimeter boundary walls around X=+-12.5, Z=+-15.8 with zero gaps
        if (wall03 != null && wall06 != null)
        {
            PlaceMapPrefab(wall03, "Perimeter_N_L", upgrades.transform, new Vector3(-7.5f, 0f, 15.8f), new Vector3(0f, 0f, 0f));
            PlaceMapPrefab(wall06, "Perimeter_N_C", upgrades.transform, new Vector3(0f, 0f, 15.85f), new Vector3(0f, 0f, 0f));
            PlaceMapPrefab(wall03, "Perimeter_N_R", upgrades.transform, new Vector3(7.5f, 0f, 15.8f), new Vector3(0f, 0f, 0f));

            PlaceMapPrefab(wall03, "Perimeter_S_L", upgrades.transform, new Vector3(-7.5f, 0f, -15.8f), new Vector3(0f, 180f, 0f));
            PlaceMapPrefab(wall06, "Perimeter_S_C", upgrades.transform, new Vector3(0f, 0f, -15.85f), new Vector3(0f, 180f, 0f));
            PlaceMapPrefab(wall03, "Perimeter_S_R", upgrades.transform, new Vector3(7.5f, 0f, -15.8f), new Vector3(0f, 180f, 0f));

            PlaceMapPrefab(wall03, "Perimeter_W_1", upgrades.transform, new Vector3(-12.5f, 0f, -10.5f), new Vector3(0f, 90f, 0f));
            PlaceMapPrefab(wall06, "Perimeter_W_2", upgrades.transform, new Vector3(-12.55f, 0f, 0f), new Vector3(0f, 90f, 0f));
            PlaceMapPrefab(wall03, "Perimeter_W_3", upgrades.transform, new Vector3(-12.5f, 0f, 10.5f), new Vector3(0f, 90f, 0f));

            PlaceMapPrefab(wall03, "Perimeter_E_1", upgrades.transform, new Vector3(12.5f, 0f, -10.5f), new Vector3(0f, -90f, 0f));
            PlaceMapPrefab(wall06, "Perimeter_E_2", upgrades.transform, new Vector3(12.55f, 0f, 0f), new Vector3(0f, -90f, 0f));
            PlaceMapPrefab(wall03, "Perimeter_E_3", upgrades.transform, new Vector3(12.5f, 0f, 10.5f), new Vector3(0f, -90f, 0f));
        }

        if (wallPart != null)
        {
            PlaceMapPrefab(wallPart, "CornerPillar_NW", upgrades.transform, new Vector3(-12.2f, 0f, 15.5f), Vector3.zero);
            PlaceMapPrefab(wallPart, "CornerPillar_NE", upgrades.transform, new Vector3(12.2f, 0f, 15.5f), Vector3.zero);
            PlaceMapPrefab(wallPart, "CornerPillar_SW", upgrades.transform, new Vector3(-12.2f, 0f, -15.5f), Vector3.zero);
            PlaceMapPrefab(wallPart, "CornerPillar_SE", upgrades.transform, new Vector3(12.2f, 0f, -15.5f), Vector3.zero);
        }

        // Tactical crate cover stacks in central courtyard & flanks
        if (box01 != null)
        {
            PlaceMapPrefab(box01, "CoverCrate_CenterW_1", upgrades.transform, new Vector3(-1.35f, 0.37f, -2.0f), new Vector3(0f, 12f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_CenterW_2", upgrades.transform, new Vector3(-1.35f, 1.11f, -2.0f), new Vector3(0f, 25f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_CenterE_1", upgrades.transform, new Vector3(1.45f, 0.37f, 1.6f), new Vector3(0f, -15f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_North_1", upgrades.transform, new Vector3(-0.2f, 0.37f, 9.2f), new Vector3(0f, 8f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_North_2", upgrades.transform, new Vector3(0.58f, 0.37f, 9.2f), new Vector3(0f, -6f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_North_Top", upgrades.transform, new Vector3(0.2f, 1.11f, 9.2f), new Vector3(0f, 18f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_AlleyE", upgrades.transform, new Vector3(8.2f, 0.37f, -0.5f), new Vector3(0f, 30f, 0f));
            PlaceMapPrefab(box01, "CoverCrate_AlleyW", upgrades.transform, new Vector3(-8.2f, 0.37f, 0.8f), new Vector3(0f, -22f, 0f));
        }

        if (jug01 != null)
        {
            PlaceMapPrefab(jug01, "PropJug_1", upgrades.transform, new Vector3(-2.1f, 0f, -8.5f), Vector3.zero);
            PlaceMapPrefab(jug01, "PropJug_2", upgrades.transform, new Vector3(2.2f, 0f, 8.6f), new Vector3(0f, 45f, 0f));
        }

        // Reinforced bridge planks so rooftop crossings at Z=+-5.25 are wide and smooth
        if (plank01 != null)
        {
            PlaceMapPrefab(plank01, "BridgeWalk_N1", upgrades.transform, new Vector3(0f, 3.51f, 5.25f), Vector3.zero, new Vector3(3.1f, 1.2f, 4.5f));
            PlaceMapPrefab(plank01, "BridgeWalk_S1", upgrades.transform, new Vector3(0f, 3.51f, -5.25f), Vector3.zero, new Vector3(3.1f, 1.2f, 4.5f));
        }

        // Add climbable Ladder triggers on every Stairs_01 in scene
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>())
        {
            if (t == null || !t.name.StartsWith("Stairs_01")) continue;
            Transform existingTrigger = t.Find("LadderClimbTrigger");
            if (existingTrigger != null)
                UnityEngine.Object.DestroyImmediate(existingTrigger.gameObject);

            GameObject trigObj = new GameObject("LadderClimbTrigger");
            trigObj.transform.SetParent(t, false);
            trigObj.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            BoxCollider bc = trigObj.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.1f, 4.0f, 1.15f);
            trigObj.AddComponent<Ladder>();
        }
    }

    private static GameObject PlaceMapPrefab(GameObject prefab, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3? scale = null)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = name;
        inst.transform.SetParent(parent, false);
        inst.transform.localPosition = pos;
        inst.transform.localEulerAngles = euler;
        if (scale.HasValue)
            inst.transform.localScale = scale.Value;
        return inst;
    }

    private static void SetupWallBricks(Dictionary<string, Material> mats)
    {
        GameObject env = GameObject.Find("Environment");
        if (env == null) return;

        Transform oldBricks = env.transform.Find("Environment_WallBricks");
        if (oldBricks != null)
            UnityEngine.Object.DestroyImmediate(oldBricks.gameObject);

        Material[] brickMats =
        {
            mats["Brick_WarmSandstone"],
            mats["Brick_Terracotta"],
            mats["Brick_WeatheredClay"],
            mats["Brick_SunbakedOchre"]
        };

        // Randomize stylized brick materials across pre-existing Brick_01 clusters in the scene
        int existingIdx = 0;
        foreach (MeshRenderer mr in env.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr == null || !mr.name.Contains("Brick")) continue;
            mr.sharedMaterial = brickMats[existingIdx % brickMats.Length];
            existingIdx++;
        }

        GameObject brickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/- Map/Prefabs/Brick_01.prefab");
        if (brickPrefab == null) return;

        GameObject brickParent = new GameObject("Environment_WallBricks");
        brickParent.transform.SetParent(env.transform, false);

        Physics.SyncTransforms();

        // Determine Brick_01's longest horizontal axis so each brick lies flush along the wall tangent
        bool brickLongAlongX = true;
        MeshFilter prefabMf = brickPrefab.GetComponentInChildren<MeshFilter>();
        if (prefabMf != null && prefabMf.sharedMesh != null)
        {
            Vector3 mSize = prefabMf.sharedMesh.bounds.size;
            brickLongAlongX = mSize.x >= mSize.z;
        }

        List<MeshRenderer> wallRenderers = new List<MeshRenderer>();
        foreach (MeshRenderer mr in env.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr == null || !mr.enabled) continue;
            string n = mr.name;
            if (n.Contains("Brick")) continue;
            if (n.Contains("Wall_0") || n.Contains("Building_0") || n.Contains("WallPart_") || n.Contains("Perimeter_"))
            {
                if (mr.bounds.size.y >= 1.8f && (mr.bounds.size.x >= 0.8f || mr.bounds.size.z >= 0.8f))
                    wallRenderers.Add(mr);
            }
        }

        System.Random rng = new System.Random(5151);
        Vector3[] cardinals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        int spawnedCount = 0;
        const int maxSpawnedBricks = 145;

        foreach (MeshRenderer wall in wallRenderers)
        {
            if (spawnedCount >= maxSpawnedBricks) break;
            Bounds b = wall.bounds;
            float wallHeight = Mathf.Max(1.8f, b.size.y);

            float[] yNorms = { 0.14f, 0.48f, 0.82f };
            float[] uFactors = { 0.15f, 0.50f, 0.85f };

            foreach (Vector3 outward in cardinals)
            {
                if (spawnedCount >= maxSpawnedBricks) break;

                Vector3 tangent = Vector3.Cross(Vector3.up, outward).normalized;
                float faceDist = Mathf.Abs(Vector3.Dot(b.extents, outward));
                float tangentSpan = Mathf.Abs(Vector3.Dot(b.size, tangent));
                if (tangentSpan < 1.4f) continue;

                foreach (float yN in yNorms)
                {
                    if (spawnedCount >= maxSpawnedBricks) break;
                    foreach (float u in uFactors)
                    {
                        if (spawnedCount >= maxSpawnedBricks) break;
                        if (rng.NextDouble() > 0.36) continue;

                        float yJitter = (float)(rng.NextDouble() * 0.44 - 0.22);
                        float y = Mathf.Clamp(b.min.y + wallHeight * yN + yJitter, b.min.y + 0.35f, b.max.y - 0.48f);

                        float hJitter = (float)(rng.NextDouble() * 0.70 - 0.35);
                        float tOffset = (u - 0.5f) * (tangentSpan - 1.10f) + hJitter;
                        Vector3 probeStart = new Vector3(b.center.x, y, b.center.z)
                                           + outward * (faceDist + 0.24f)
                                           + tangent * tOffset;

                        // Confirm solid masonry exists directly behind probe so windows/doorways stay clear
                        if (!Physics.Raycast(probeStart, -outward, out RaycastHit hit, 0.58f, ~0, QueryTriggerInteraction.Ignore))
                            continue;

                        string hitName = hit.collider.name;
                        if (!hitName.Contains("Wall") && !hitName.Contains("Building") && !hitName.Contains("Perimeter"))
                            continue;

                        Vector3 baseTang = Vector3.Cross(Vector3.up, hit.normal).normalized;
                        Quaternion baseRot = brickLongAlongX
                            ? Quaternion.LookRotation(hit.normal, Vector3.up)
                            : Quaternion.LookRotation(baseTang, Vector3.up);

                        int clusterSize = 1 + rng.Next(0, 3);
                        Vector2[] pattern =
                        {
                            new Vector2( 0.00f, 0.00f),
                            new Vector2( 0.41f, 0.01f),
                            new Vector2(-0.19f, 0.22f)
                        };

                        for (int k = 0; k < clusterSize && spawnedCount < maxSpawnedBricks; k++)
                        {
                            Vector2 p = pattern[k];
                            Vector3 brickAnchor = hit.point + baseTang * p.x + Vector3.up * p.y;
                            Vector3 brickProbe = brickAnchor + hit.normal * 0.22f;

                            // Per-brick raycast check prevents overhanging corners or window frames
                            if (!Physics.Raycast(brickProbe, -hit.normal, out RaycastHit brickHit, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                                continue;
                            if (brickHit.collider != hit.collider)
                                continue;

                            // Recess center slightly inside wall with compressed Z depth so ~1cm peeks flush
                            Vector3 spawnPos = brickHit.point - brickHit.normal * 0.010f;

                            GameObject brickObj = (GameObject)PrefabUtility.InstantiatePrefab(brickPrefab);
                            brickObj.name = $"WallBrick_{spawnedCount + 1:000}";
                            brickObj.transform.SetParent(brickParent.transform, false);
                            brickObj.transform.position = spawnPos;
                            brickObj.transform.rotation = baseRot * Quaternion.Euler(0f, 0f, (float)(rng.NextDouble() * 3.0 - 1.5));

                            float s = 0.88f + (float)rng.NextDouble() * 0.22f;
                            brickObj.transform.localScale = brickLongAlongX
                                ? new Vector3(s, s * 0.90f, s * 0.20f)
                                : new Vector3(s * 0.20f, s * 0.90f, s);

                            foreach (Collider c in brickObj.GetComponentsInChildren<Collider>(true))
                                UnityEngine.Object.DestroyImmediate(c);

                            Material chosenMat = brickMats[rng.Next(0, brickMats.Length)];
                            foreach (MeshRenderer mr in brickObj.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                mr.sharedMaterial = chosenMat;
                                mr.shadowCastingMode = ShadowCastingMode.Off;
                            }

                            spawnedCount++;
                        }
                    }
                }
            }
        }
    }

    private static void SetupPlayerAndWeapon(
        Dictionary<string, AudioClip> audioClips,
        Dictionary<string, Material> mats,
        GameObject horizontalBulletPrefab,
        out PlayerController playerCtrl,
        out MouseLook mouseLook,
        out PlayerHealth playerHealth,
        out WeaponController weaponCtrl,
        out Transform spawnPoint)
    {
        // PlayerSpawnPoint at south sunlit corridor looking +Z
        GameObject spawnObj = GameObject.Find("PlayerSpawnPoint");
        if (spawnObj == null)
            spawnObj = new GameObject("PlayerSpawnPoint");
        spawnObj.transform.position = new Vector3(0f, 0.1f, -11.5f);
        spawnObj.transform.rotation = Quaternion.identity;
        spawnPoint = spawnObj.transform;

        GameObject player = GameObject.Find("Player");
        if (player == null)
            throw new Exception("[CrosshairClashBuilder] Player GameObject missing in scene!");

        player.tag = "Player";
        player.layer = LayerPlayerBody;
        player.transform.position = spawnPoint.position;
        player.transform.rotation = spawnPoint.rotation;
        player.transform.localScale = Vector3.one;

        // CharacterController properly proportioned for 1.8m operative
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc == null) cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.4f;
        cc.slopeLimit = 45f;

        // Remove old Body capsule and instantiate Low Poly Soldier with Humanoid retargeted animations
        Transform oldBody = player.transform.Find("Body");
        if (oldBody != null) UnityEngine.Object.DestroyImmediate(oldBody.gameObject);
        Transform oldModel = player.transform.Find("PlayerModel");
        if (oldModel != null) UnityEngine.Object.DestroyImmediate(oldModel.gameObject);

        Animator characterAnimator = BuildHumanoidSoldierOnPlayer(player.transform);

        // Head-level Main Camera at Y=1.62
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            Transform camT = player.transform.Find("Main Camera");
            if (camT != null) mainCam = camT.GetComponent<Camera>();
        }
        if (mainCam == null)
            throw new Exception("[CrosshairClashBuilder] Main Camera missing!");

        mainCam.transform.SetParent(player.transform, false);
        mainCam.transform.localPosition = new Vector3(0f, 1.62f, 0.04f);
        mainCam.transform.localRotation = Quaternion.identity;
        mainCam.transform.localScale = Vector3.one;
        mainCam.nearClipPlane = 0.05f;
        mainCam.fieldOfView = 62f;
        // Exclude MinimapOnly (8) and PlayerBody (9) from FPS camera
        mainCam.cullingMask = ~((1 << LayerMinimapOnly) | (1 << LayerPlayerBody));

        // Player Scripts
        playerCtrl = player.GetComponent<PlayerController>() ?? player.AddComponent<PlayerController>();
        mouseLook = player.GetComponent<MouseLook>() ?? player.AddComponent<MouseLook>();
        playerHealth = player.GetComponent<PlayerHealth>() ?? player.AddComponent<PlayerHealth>();

        PlayerFootstepAudio footsteps = player.GetComponent<PlayerFootstepAudio>() ?? player.AddComponent<PlayerFootstepAudio>();
        footsteps.playerController = playerCtrl;
        footsteps.characterController = cc;
        footsteps.footstepClips = new[]
        {
            audioClips["footstep_01"],
            audioClips["footstep_02"],
            audioClips["footstep_03"]
        };

        playerCtrl.playerHealth = playerHealth;
        playerCtrl.characterAnimator = characterAnimator;
        playerCtrl.cameraTransform = mainCam.transform;
        playerCtrl.fpsCamera = mainCam;
        playerCtrl.mouseLook = mouseLook;
        playerCtrl.ceilingCheckMask = ~((1 << LayerMinimapOnly) | (1 << LayerPlayerBody));
        mouseLook.playerBody = player.transform;
        mouseLook.cameraTransform = mainCam.transform;

        // Weapon Setup under Main Camera -> WeaponPivot -> Ak47AnimRoot / RevolverAnimRoot / KnifeAnimRoot
        for (int i = mainCam.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = mainCam.transform.GetChild(i);
            if (child.name.Contains("AssaultRifle") || child.name.Contains("Ak47") ||
                child.name.Contains("Revolver") || child.name.Contains("Knife") ||
                child.name == "WeaponPivot" || PrefabUtility.IsPrefabAssetMissing(child.gameObject))
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        GameObject weaponPivot = new GameObject("WeaponPivot");
        weaponPivot.transform.SetParent(mainCam.transform, false);
        weaponPivot.transform.localPosition = new Vector3(0.20f, -0.19f, 0.44f);
        weaponPivot.transform.localRotation = Quaternion.Euler(0f, -4.5f, 0f);
        weaponPivot.transform.localScale = Vector3.one;

        GameObject animRoot = new GameObject("Ak47AnimRoot");
        animRoot.transform.SetParent(weaponPivot.transform, false);
        animRoot.transform.localPosition = Vector3.zero;
        animRoot.transform.localRotation = Quaternion.identity;
        animRoot.transform.localScale = Vector3.one;

        GameObject modelWrap = new GameObject("Ak47ModelWrap");
        modelWrap.transform.SetParent(animRoot.transform, false);
        modelWrap.transform.localPosition = Vector3.zero;
        modelWrap.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // Ak47.fbx barrel is along local -X; +90 Y aligns barrel with +Z
        modelWrap.transform.localScale = Vector3.one * 1.1f;

        GameObject ak47Asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolyOne/Free Gun/Model/Ak47.fbx");
        if (ak47Asset == null)
            throw new Exception("[CrosshairClashBuilder] Missing Assets/PolyOne/Free Gun/Model/Ak47.fbx!");

        Material akMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/PolyOne/Free Gun/Materials/Props_FreeGun_M.mat");
        if (akMat == null)
            throw new Exception("[CrosshairClashBuilder] Missing Assets/PolyOne/Free Gun/Materials/Props_FreeGun_M.mat!");

        GameObject ak47 = (GameObject)PrefabUtility.InstantiatePrefab(ak47Asset);
        ak47.name = "Ak47";
        ak47.transform.SetParent(modelWrap.transform, false);
        ak47.transform.localPosition = Vector3.zero;
        ak47.transform.localRotation = Quaternion.identity;
        ak47.transform.localScale = Vector3.one;

        foreach (MeshRenderer mr in ak47.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.sharedMaterial = akMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        WeaponMaterialPolish weaponPolish = animRoot.AddComponent<WeaponMaterialPolish>();
        weaponPolish.targetRenderers = ak47.GetComponentsInChildren<MeshRenderer>(true);

        // Hide loose static bullet mesh inside FBX
        Transform looseBulletT = FindChildRecursive(ak47.transform, "AK47_Bullet");
        if (looseBulletT != null)
            looseBulletT.gameObject.SetActive(false);

        Transform magT = FindChildRecursive(ak47.transform, "Ak47_Magazine");
        if (magT == null)
            throw new Exception("[CrosshairClashBuilder] Missing Ak47_Magazine child inside Ak47.fbx!");

        // Build Valorant-style visible FPS soldier arms gripping the AK-47 handguard and pistol grip
        BuildFirstPersonArms(animRoot.transform, mats, out Transform leftArmT);

        string magAnimPath = AnimationUtility.CalculateTransformPath(magT, animRoot.transform);
        string leftArmAnimPath = AnimationUtility.CalculateTransformPath(leftArmT, animRoot.transform);
        AnimatorController akController = BuildAk47AnimationsAndController(
            magAnimPath, magT.localPosition, magT.localEulerAngles,
            leftArmAnimPath, leftArmT.localPosition, leftArmT.localEulerAngles);

        Animator weaponAnimator = animRoot.AddComponent<Animator>();
        weaponAnimator.runtimeAnimatorController = akController;
        weaponAnimator.applyRootMotion = false;
        weaponAnimator.updateMode = AnimatorUpdateMode.Normal;

        // Locate exact barrel tip from AK47_Body bounds (-X is barrel forward)
        Vector3 barrelLocalPos = new Vector3(-0.41f, 0.055f, 0f);
        Transform bodyT = FindChildRecursive(ak47.transform, "AK47_Body");
        Transform fireParent = bodyT != null ? bodyT : ak47.transform;
        if (bodyT != null)
        {
            MeshFilter mf = bodyT.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                barrelLocalPos = new Vector3(b.min.x - 0.02f, b.max.y - 0.025f, b.center.z);
            }
        }

        GameObject firePointObj = new GameObject("FirePoint");
        firePointObj.transform.SetParent(fireParent, false);
        firePointObj.transform.localPosition = barrelLocalPos;
        firePointObj.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // +Z forward out of barrel

        // Muzzle Flash mesh + point light + particle burst
        GameObject flashObj = new GameObject("MuzzleFlash");
        flashObj.transform.SetParent(firePointObj.transform, false);
        flashObj.transform.localPosition = Vector3.zero;
        CreatePrimitivePart("FlashH", PrimitiveType.Cube, flashObj.transform, Vector3.zero, new Vector3(0.18f, 0.04f, 0.04f), Vector3.zero, mats["MuzzleFlash"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("FlashV", PrimitiveType.Cube, flashObj.transform, Vector3.zero, new Vector3(0.04f, 0.18f, 0.04f), Vector3.zero, mats["MuzzleFlash"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("FlashCore", PrimitiveType.Sphere, flashObj.transform, new Vector3(0f, 0f, 0.04f), new Vector3(0.08f, 0.08f, 0.15f), Vector3.zero, mats["MuzzleFlash"])
            .shadowCastingMode = ShadowCastingMode.Off;
        flashObj.SetActive(false);

        Light muzzleLight = firePointObj.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = new Color(1f, 0.78f, 0.35f);
        muzzleLight.range = 4.5f;
        muzzleLight.intensity = 2.8f;
        muzzleLight.enabled = false;

        ParticleSystem muzzlePs = firePointObj.AddComponent<ParticleSystem>();
        muzzlePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var mainPs = muzzlePs.main;
        mainPs.playOnAwake = false;
        mainPs.loop = false;
        mainPs.duration = 0.1f;
        mainPs.startLifetime = 0.08f;
        mainPs.startSpeed = 7f;
        mainPs.startSize = 0.05f;
        mainPs.startColor = new Color(1f, 0.8f, 0.25f, 1f);
        var emitPs = muzzlePs.emission;
        emitPs.rateOverTime = 0f;
        emitPs.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
        var shapePs = muzzlePs.shape;
        shapePs.shapeType = ParticleSystemShapeType.Cone;
        shapePs.angle = 20f;
        shapePs.radius = 0.02f;
        ParticleSystemRenderer muzzlePsR = firePointObj.GetComponent<ParticleSystemRenderer>();
        muzzlePsR.sharedMaterial = mats["Tracer"];

        weaponCtrl = weaponPivot.AddComponent<WeaponController>();
        weaponCtrl.weaponPivot = weaponPivot.transform;
        weaponCtrl.magazineTransform = magT;
        weaponCtrl.weaponAnimator = weaponAnimator;
        weaponCtrl.characterAnimator = characterAnimator;
        weaponCtrl.reloadTime = 1.85f;
        weaponCtrl.fpsCamera = mainCam;
        weaponCtrl.firePoint = firePointObj.transform;
        weaponCtrl.horizontalBulletPrefab = horizontalBulletPrefab;
        weaponCtrl.muzzleFlashObject = flashObj;
        weaponCtrl.muzzleLight = muzzleLight;
        weaponCtrl.muzzleParticles = muzzlePs;
        weaponCtrl.tracerMaterial = mats["Tracer"];
        weaponCtrl.mouseLook = mouseLook;
        weaponCtrl.playerController = playerCtrl;
        weaponCtrl.hitMask = ~((1 << LayerMinimapOnly) | (1 << LayerPlayerBody));
        weaponCtrl.rifleRoot = animRoot;
        playerCtrl.weaponController = weaponCtrl;

        BuildRevolverRig(weaponPivot.transform, mats, weaponCtrl);
        BuildKnifeRig(weaponPivot.transform, mats, weaponCtrl);
        weaponCtrl.SetUnlockedWeapons(true, true, true, true);

        // Player Minimap Icon (Layer 8, shadow off, bright green)
        Transform mapIcon = player.transform.Find("Player_MapIcon");
        if (mapIcon != null)
        {
            mapIcon.gameObject.layer = LayerMinimapOnly;
            mapIcon.localPosition = new Vector3(0f, 5.5f, 0f);
            mapIcon.localScale = new Vector3(1.6f, 1.6f, 1.6f);
            Renderer r = mapIcon.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mats["BlipPlayer"];
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // Minimap Camera culling mask (exclude PlayerBody so player body doesn't obscure green map icon)
        GameObject miniCamObj = GameObject.Find("MinimapCamera");
        if (miniCamObj != null)
        {
            Camera miniCam = miniCamObj.GetComponent<Camera>();
            if (miniCam != null)
                miniCam.cullingMask = ~(1 << LayerPlayerBody);
        }
    }

    private static Animator BuildHumanoidSoldierOnPlayer(Transform playerTransform)
    {
        ConfigureHumanoidSoldierAssets(
            out Avatar soldierAvatar,
            out AnimationClip idleClip,
            out AnimationClip runClip,
            out AnimationClip shootClip,
            out AnimationClip reloadClip);

        AnimatorController soldierController = BuildPlayerSoldierController(idleClip, runClip, shootClip, reloadClip);

        GameObject soldierAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierModelPath);
        if (soldierAsset == null)
            throw new Exception($"[CrosshairClashBuilder] Missing {SoldierModelPath}!");

        GameObject soldierObj = (GameObject)PrefabUtility.InstantiatePrefab(soldierAsset);
        soldierObj.name = "PlayerModel";
        soldierObj.transform.SetParent(playerTransform, false);
        soldierObj.transform.localPosition = Vector3.zero;
        soldierObj.transform.localRotation = Quaternion.identity;
        soldierObj.transform.localScale = Vector3.one * 0.70f; // Scale 2.57m FBX cleanly to ~1.80m operative height

        foreach (Transform t in soldierObj.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = LayerPlayerBody;

        Animator anim = soldierObj.GetComponent<Animator>();
        if (anim == null) anim = soldierObj.AddComponent<Animator>();
        anim.avatar = soldierAvatar;
        anim.runtimeAnimatorController = soldierController;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return anim;
    }

    private static void ConfigureHumanoidSoldierAssets(
        out Avatar soldierAvatar,
        out AnimationClip idleClip,
        out AnimationClip runClip,
        out AnimationClip shootClip,
        out AnimationClip reloadClip)
    {
        // 1. Soldier_demo.FBX -> Humanoid (3), CreateFromThisModel
        ModelImporter soldierImp = AssetImporter.GetAtPath(SoldierModelPath) as ModelImporter;
        if (soldierImp == null)
            throw new Exception($"[CrosshairClashBuilder] ModelImporter missing for {SoldierModelPath}");

        if (soldierImp.animationType != ModelImporterAnimationType.Human ||
            soldierImp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            soldierImp.animationType = ModelImporterAnimationType.Human;
            soldierImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            soldierImp.SaveAndReimport();
        }

        soldierAvatar = LoadAvatarFromPath(SoldierModelPath);
        if (soldierAvatar == null || !soldierAvatar.isValid || !soldierAvatar.isHuman)
            throw new Exception($"[CrosshairClashBuilder] Soldier_demo Humanoid Avatar invalid! valid={soldierAvatar?.isValid}, human={soldierAvatar?.isHuman}");

        // 2. UAL1_Standard.fbx -> Humanoid (3), CreateFromThisModel; source clean Humanoid clips for Idle, Run, Shoot, and Reload
        ModelImporter ualImp = AssetImporter.GetAtPath(UalStandardPath) as ModelImporter;
        if (ualImp == null)
            throw new Exception($"[CrosshairClashBuilder] ModelImporter missing for {UalStandardPath}");

        if (ualImp.animationType != ModelImporterAnimationType.Human ||
            ualImp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            ualImp.animationType = ModelImporterAnimationType.Human;
            ualImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            ualImp.SaveAndReimport();
        }

        // Also keep Low Poly Soldier animation FBXs configured cleanly as Humanoid (3)
        ConfigureSoldierAnimClip(SoldierIdlePath, soldierAvatar, true);
        ConfigureSoldierAnimClip(SoldierRunPath, soldierAvatar, true);
        ConfigureSoldierAnimClip(SoldierShootPath, soldierAvatar, false);

        idleClip = FindClipAtPath(UalStandardPath, "Armature|Pistol_Idle_Loop")
                ?? FindClipAtPath(UalStandardPath, "Armature|Idle_Loop");
        runClip = FindClipAtPath(UalStandardPath, "Armature|Jog_Fwd_Loop")
               ?? FindClipAtPath(UalStandardPath, "Armature|Walk_Loop");
        shootClip = FindClipAtPath(UalStandardPath, "Armature|Pistol_Shoot")
                 ?? FindClipAtPath(SoldierShootPath, null);
        reloadClip = FindClipAtPath(UalStandardPath, "Armature|Pistol_Reload")
                  ?? FindClipAtPath(UalStandardPath, "Reload");

        if (idleClip == null || runClip == null || shootClip == null || reloadClip == null)
            throw new Exception($"[CrosshairClashBuilder] Missing UAL1 Humanoid clips! idle={idleClip}, run={runClip}, shoot={shootClip}, reload={reloadClip}");
    }

    private static AnimationClip ConfigureSoldierAnimClip(string fbxPath, Avatar sourceAvatar, bool loopTime)
    {
        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null)
            throw new Exception($"[CrosshairClashBuilder] ModelImporter missing for {fbxPath}");

        bool needsRigReset = imp.animationType != ModelImporterAnimationType.Human ||
                             imp.importedTakeInfos.Length == 0;

        if (needsRigReset)
        {
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.sourceAvatar = null;
            imp.clipAnimations = Array.Empty<ModelImporterClipAnimation>();
            imp.SaveAndReimport();
        }

        ModelImporterClipAnimation[] clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = imp.defaultClipAnimations;

        bool clipDirty = false;
        if (clips != null && clips.Length > 0)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].loopTime != loopTime)
                {
                    clips[i].loopTime = loopTime;
                    clipDirty = true;
                }
            }
            if (clipDirty || imp.clipAnimations == null || imp.clipAnimations.Length == 0)
            {
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
        }

        AnimationClip clip = FindClipAtPath(fbxPath, null);
        if (clip == null)
            throw new Exception($"[CrosshairClashBuilder] No AnimationClip found inside {fbxPath}");
        return clip;
    }

    private static Avatar LoadAvatarFromPath(string assetPath)
    {
        foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (obj is Avatar av) return av;
        }
        return null;
    }

    private static AnimationClip FindClipAtPath(string assetPath, string preferredNameSubstring)
    {
        AnimationClip fallback = null;
        foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
            {
                if (string.IsNullOrEmpty(preferredNameSubstring))
                    return clip;
                if (clip.name == preferredNameSubstring)
                    return clip;
                if (fallback == null && clip.name.IndexOf(preferredNameSubstring, StringComparison.OrdinalIgnoreCase) >= 0)
                    fallback = clip;
            }
        }
        return fallback;
    }

    private static AnimatorController BuildPlayerSoldierController(
        AnimationClip idleClip,
        AnimationClip runClip,
        AnimationClip shootClip,
        AnimationClip reloadClip)
    {
        if (!Directory.Exists(PlayerAnimationsDir))
            Directory.CreateDirectory(PlayerAnimationsDir);

        string controllerPath = $"{PlayerAnimationsDir}/PlayerSoldier_Animator.controller";
        if (File.Exists(controllerPath))
            AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState("Run");
        runState.motion = runClip;

        AnimatorState shootState = sm.AddState("Shoot");
        shootState.motion = shootClip;

        AnimatorState reloadState = sm.AddState("Reload");
        reloadState.motion = reloadClip;

        AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
        idleToRun.hasExitTime = false;
        idleToRun.duration = 0.1f;
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

        AnimatorStateTransition runToIdle = runState.AddTransition(idleState);
        runToIdle.hasExitTime = false;
        runToIdle.duration = 0.1f;
        runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

        AnimatorStateTransition anyToShoot = sm.AddAnyStateTransition(shootState);
        anyToShoot.hasExitTime = false;
        anyToShoot.duration = 0.05f;
        anyToShoot.canTransitionToSelf = true;
        anyToShoot.AddCondition(AnimatorConditionMode.If, 0f, "Shoot");

        AnimatorStateTransition anyToReload = sm.AddAnyStateTransition(reloadState);
        anyToReload.hasExitTime = false;
        anyToReload.duration = 0.08f;
        anyToReload.canTransitionToSelf = false;
        anyToReload.AddCondition(AnimatorConditionMode.If, 0f, "Reload");

        AnimatorStateTransition shootToIdle = shootState.AddTransition(idleState);
        shootToIdle.hasExitTime = true;
        shootToIdle.exitTime = 0.9f;
        shootToIdle.duration = 0.08f;

        AnimatorStateTransition reloadToIdle = reloadState.AddTransition(idleState);
        reloadToIdle.hasExitTime = true;
        reloadToIdle.exitTime = 0.95f;
        reloadToIdle.duration = 0.1f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void BuildPlayerOperativeModel(Transform playerTransform, Dictionary<string, Material> mats)
    {
        GameObject modelRoot = new GameObject("PlayerModel");
        modelRoot.transform.SetParent(playerTransform, false);

        // Boots & Legs
        CreatePrimitivePart("Boot_L", PrimitiveType.Cube, modelRoot.transform, new Vector3(-0.15f, 0.1f, 0.03f), new Vector3(0.18f, 0.2f, 0.28f), Vector3.zero, mats["PlayerDark"]);
        CreatePrimitivePart("Boot_R", PrimitiveType.Cube, modelRoot.transform, new Vector3(0.15f, 0.1f, 0.03f), new Vector3(0.18f, 0.2f, 0.28f), Vector3.zero, mats["PlayerDark"]);
        CreatePrimitivePart("Leg_L", PrimitiveType.Cube, modelRoot.transform, new Vector3(-0.15f, 0.5f, 0f), new Vector3(0.19f, 0.6f, 0.21f), Vector3.zero, mats["PlayerCloth"]);
        CreatePrimitivePart("Leg_R", PrimitiveType.Cube, modelRoot.transform, new Vector3(0.15f, 0.5f, 0f), new Vector3(0.19f, 0.6f, 0.21f), Vector3.zero, mats["PlayerCloth"]);

        // Belt & Armored Tactical Vest
        CreatePrimitivePart("UtilityBelt", PrimitiveType.Cube, modelRoot.transform, new Vector3(0f, 0.84f, 0f), new Vector3(0.48f, 0.1f, 0.28f), Vector3.zero, mats["PlayerDark"]);
        CreatePrimitivePart("VestTorso", PrimitiveType.Cube, modelRoot.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.5f, 0.54f, 0.3f), Vector3.zero, mats["PlayerArmor"]);
        CreatePrimitivePart("ChestRig", PrimitiveType.Cube, modelRoot.transform, new Vector3(0f, 1.16f, 0.15f), new Vector3(0.36f, 0.32f, 0.07f), Vector3.zero, mats["PlayerDark"]);

        // Shoulders & Arms
        CreatePrimitivePart("Shoulder_L", PrimitiveType.Cube, modelRoot.transform, new Vector3(-0.33f, 1.33f, 0f), new Vector3(0.18f, 0.18f, 0.22f), Vector3.zero, mats["PlayerArmor"]);
        CreatePrimitivePart("Arm_L", PrimitiveType.Cube, modelRoot.transform, new Vector3(-0.34f, 1.06f, 0.05f), new Vector3(0.15f, 0.42f, 0.17f), new Vector3(-12f, 0f, 0f), mats["PlayerCloth"]);
        CreatePrimitivePart("Shoulder_R", PrimitiveType.Cube, modelRoot.transform, new Vector3(0.33f, 1.33f, 0f), new Vector3(0.18f, 0.18f, 0.22f), Vector3.zero, mats["PlayerArmor"]);
        CreatePrimitivePart("Arm_R", PrimitiveType.Cube, modelRoot.transform, new Vector3(0.34f, 1.06f, 0.08f), new Vector3(0.15f, 0.42f, 0.17f), new Vector3(-18f, 0f, 0f), mats["PlayerCloth"]);

        // Helmet & Visor (camera sits inside head at Y=1.62, Layer 9 PlayerBody excluded from FPS camera)
        CreatePrimitivePart("Helmet", PrimitiveType.Cube, modelRoot.transform, new Vector3(0f, 1.62f, 0f), new Vector3(0.32f, 0.32f, 0.33f), Vector3.zero, mats["PlayerArmor"]);
        CreatePrimitivePart("Visor", PrimitiveType.Cube, modelRoot.transform, new Vector3(0f, 1.62f, 0.155f), new Vector3(0.26f, 0.1f, 0.05f), Vector3.zero, mats["PlayerVisor"]);

        foreach (Transform t in modelRoot.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = LayerPlayerBody;
    }

    private static void SetupTargetsAndPickups(
        GameObject enemyTargetPrefab,
        GameObject ammoPickupPrefab,
        out Transform[] spawnPoints,
        out Target[] activeTargets,
        out AmmoPickup[] pickups)
    {
        // Clean existing containers if rebuilding
        GameObject oldSpawns = GameObject.Find("TargetSpawnPoints");
        if (oldSpawns != null) UnityEngine.Object.DestroyImmediate(oldSpawns);
        GameObject oldTargets = GameObject.Find("EnemyTargets");
        if (oldTargets != null) UnityEngine.Object.DestroyImmediate(oldTargets);
        GameObject oldPickups = GameObject.Find("AmmoPickups");
        if (oldPickups != null) UnityEngine.Object.DestroyImmediate(oldPickups);

        GameObject spawnRoot = new GameObject("TargetSpawnPoints");
        Vector3[] positions =
        {
            // Tier 1: Street & Alleyways (y=0)
            new Vector3(0f, 0f, 0.5f),
            new Vector3(-7.6f, 0f, 4.2f),
            new Vector3(7.6f, 0f, -3.5f),
            new Vector3(-1.2f, 0f, 12.2f),
            new Vector3(6.8f, 0f, 8.8f),

            // Tier 2: Crate Stacks (elevated mid-tier)
            new Vector3(-1.35f, 1.48f, -2.0f),
            new Vector3(0.2f, 1.48f, 9.2f),
            new Vector3(-8.2f, 0.74f, 0.8f),

            // Tier 3: Rooftops & Elevated Bridges (y=3.52)
            new Vector3(-4.0f, 3.5f, 4.0f),
            new Vector3(4.0f, 3.5f, -4.0f),
            new Vector3(0f, 3.53f, 5.25f),
            new Vector3(0f, 3.53f, -5.25f)
        };

        spawnPoints = new Transform[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject sp = new GameObject($"SpawnPoint_{i + 1:00}");
            sp.transform.SetParent(spawnRoot.transform, false);
            sp.transform.position = positions[i];
            spawnPoints[i] = sp.transform;
        }

        // Spawn 6 active multi-tier targets (2 street, 2 crates, 2 rooftop/bridge initially)
        int[] initialSlots = { 0, 1, 5, 6, 9, 10 };
        GameObject targetsRoot = new GameObject("EnemyTargets");
        activeTargets = new Target[initialSlots.Length];

        for (int i = 0; i < initialSlots.Length; i++)
        {
            GameObject tObj = (GameObject)PrefabUtility.InstantiatePrefab(enemyTargetPrefab);
            tObj.name = $"EnemyTarget_{i + 1:00}";
            tObj.transform.SetParent(targetsRoot.transform, false);
            tObj.transform.position = spawnPoints[initialSlots[i]].position;
            activeTargets[i] = tObj.GetComponent<Target>();
        }

        // Spawn 5 AmmoPickups across compound (south alley, central courtyard, east/west alleys, rooftop)
        Vector3[] pickupPositions =
        {
            new Vector3(-2.6f, 0f, -8.8f),
            new Vector3(2.8f, 0f, -1.8f),
            new Vector3(-8.0f, 0f, -4.5f),
            new Vector3(8.0f, 0f, 4.5f),
            new Vector3(-4.0f, 3.5f, -4.0f)
        };

        GameObject pickupsRoot = new GameObject("AmmoPickups");
        pickups = new AmmoPickup[pickupPositions.Length];
        for (int i = 0; i < pickupPositions.Length; i++)
        {
            GameObject pObj = (GameObject)PrefabUtility.InstantiatePrefab(ammoPickupPrefab);
            pObj.name = $"AmmoPickup_{i + 1:00}";
            pObj.transform.SetParent(pickupsRoot.transform, false);
            pObj.transform.position = pickupPositions[i];
            pickups[i] = pObj.GetComponent<AmmoPickup>();
        }
    }

    // -------------------------------------------------------------------------
    // 5F. Polished Tactical HUD & Overlays
    // -------------------------------------------------------------------------
    private static UIManager RebuildTacticalUI()
    {
        // Ensure EventSystem uses InputSystemUIInputModule
        EventSystem es = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            es = esObj.AddComponent<EventSystem>();
        }
        StandaloneInputModule legacyInput = es.GetComponent<StandaloneInputModule>();
        if (legacyInput != null) UnityEngine.Object.DestroyImmediate(legacyInput);
        if (es.GetComponent<InputSystemUIInputModule>() == null)
            es.gameObject.AddComponent<InputSystemUIInputModule>();

        GameObject oldCanvas = GameObject.Find("Canvas");
        if (oldCanvas != null)
            UnityEngine.Object.DestroyImmediate(oldCanvas);

        TMP_FontAsset font = LoadWesternFont();
        RenderTexture minimapRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(
            "Assets/MinimapRenderTexture.renderTexture");

        GameObject canvasObj = new GameObject("Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();
        UIManager ui = canvasObj.AddComponent<UIManager>();

        // 1. Damage Vignette (full screen behind HUD elements, raycastTarget = false)
        GameObject vigObj = CreateUIObject("DamageVignette", canvasObj.transform);
        StretchFull(vigObj.GetComponent<RectTransform>());
        Image vigImg = vigObj.AddComponent<Image>();
        vigImg.color = new Color(0.85f, 0.08f, 0.08f, 0f);
        vigImg.raycastTarget = false;
        ui.damageVignette = vigImg;

        // 2. Top-Left Minimap Frame (Western Wood & Brass Frame)
        GameObject miniFrame = CreateWesternPanel("HUD_TopLeft_Minimap", canvasObj.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -24f), new Vector2(208f, 208f), 0.90f, true);
        GameObject miniRawObj = CreateUIObject("MinimapDisplay", miniFrame.transform);
        RectTransform miniRawRt = miniRawObj.GetComponent<RectTransform>();
        StretchFull(miniRawRt, 7f);
        RawImage miniRaw = miniRawObj.AddComponent<RawImage>();
        miniRaw.texture = minimapRT;
        miniRaw.raycastTarget = false;

        CreateTMPText("MinimapNorthBadge", miniFrame.transform, font, "N", 18, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -2f), new Vector2(30f, 22f));

        // 3. Top-Center Timer / Hits / Score / Mode Badge Saloon Header Pill
        GameObject topBar = CreateWesternPanel("HUD_TopCenter", canvasObj.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -16f), new Vector2(520f, 112f), 0.88f, true);

        ui.timerText = CreateTMPText("TimerText", topBar.transform, font, "TIME: 30s", 30, FontStyles.Bold,
            new Color(0.97f, 0.92f, 0.82f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -8f), new Vector2(460f, 36f));

        ui.hitsText = CreateTMPText("HitsText", topBar.transform, font, "HITS: 0 / 10", 20, FontStyles.Bold,
            new Color(0.45f, 0.86f, 0.84f), TextAlignmentOptions.Left,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(28f, 32f), new Vector2(220f, 28f));

        ui.scoreText = CreateTMPText("ScoreText", topBar.transform, font, "SCORE: 0", 20, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Right,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-28f, 32f), new Vector2(200f, 28f));

        ui.modeStageBadgeText = CreateTMPText("ModeStageBadgeText", topBar.transform, font, "FREEPLAY  |  DIFFICULTY 2", 15, FontStyles.Bold,
            new Color(0.45f, 0.86f, 0.84f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 8f), new Vector2(470f, 22f));

        // 4. Bottom-Left Health Bar Card
        GameObject hpCard = CreateWesternPanel("HUD_BottomLeft", canvasObj.transform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 24f), new Vector2(340f, 82f), 0.88f, true);

        CreateTMPText("HP_Label", hpCard.transform, font, "HP", 20, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(18f, -10f), new Vector2(64f, 28f));

        ui.healthValueText = CreateTMPText("HealthValueText", hpCard.transform, font, "100 / 100", 20, FontStyles.Bold,
            new Color(0.97f, 0.92f, 0.82f), TextAlignmentOptions.Right,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-18f, -10f), new Vector2(170f, 28f));

        GameObject sliderObj = CreateUIObject("HealthBar", hpCard.transform);
        RectTransform sliderRt = sliderObj.GetComponent<RectTransform>();
        sliderRt.anchorMin = new Vector2(0f, 0f);
        sliderRt.anchorMax = new Vector2(1f, 0f);
        sliderRt.pivot = new Vector2(0.5f, 0f);
        sliderRt.anchoredPosition = new Vector2(0f, 15f);
        sliderRt.sizeDelta = new Vector2(-36f, 20f);

        Slider hpSlider = sliderObj.AddComponent<Slider>();
        hpSlider.interactable = false;
        hpSlider.navigation = new Navigation { mode = Navigation.Mode.None };
        hpSlider.minValue = 0f;
        hpSlider.maxValue = 100f;
        hpSlider.value = 100f;

        GameObject sliderBg = CreateUIObject("Background", sliderObj.transform);
        StretchFull(sliderBg.GetComponent<RectTransform>());
        Image sliderBgImg = sliderBg.AddComponent<Image>();
        sliderBgImg.color = new Color(0.18f, 0.11f, 0.06f, 0.95f);
        sliderBgImg.raycastTarget = false;

        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        StretchFull(fillArea.GetComponent<RectTransform>(), 2f);
        GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
        StretchFull(fillObj.GetComponent<RectTransform>());
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = new Color(0.28f, 0.72f, 0.34f, 1f);
        fillImg.raycastTarget = false;

        hpSlider.fillRect = fillObj.GetComponent<RectTransform>();
        hpSlider.targetGraphic = fillImg;

        ui.healthSlider = hpSlider;
        ui.healthFillImage = fillImg;

        // 5. Bottom-Right Ammo Card
        GameObject ammoCard = CreateWesternPanel("HUD_BottomRight", canvasObj.transform,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-24f, 24f), new Vector2(336f, 102f), 0.88f, true);

        ui.ammoCurrentText = CreateTMPText("AmmoCurrentText", ammoCard.transform, font, "38", 40, FontStyles.Bold,
            new Color(0.97f, 0.92f, 0.82f), TextAlignmentOptions.Right,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-124f, -8f), new Vector2(140f, 50f));

        ui.ammoReserveText = CreateTMPText("AmmoReserveText", ammoCard.transform, font, "/ 38", 23, FontStyles.Bold,
            new Color(0.80f, 0.72f, 0.58f), TextAlignmentOptions.Left,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-18f, -20f), new Vector2(102f, 34f));

        ui.ammoStatusText = CreateTMPText("AmmoStatusText", ammoCard.transform, font, "[LMB] FIRE   [R] RELOAD", 14, FontStyles.Bold,
            new Color(0.80f, 0.72f, 0.58f), TextAlignmentOptions.Right,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-18f, 11f), new Vector2(298f, 22f));

        GameObject reloadBarRoot = CreatePanel("ReloadBar", ammoCard.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 38f), new Vector2(292f, 7f), new Color(0.18f, 0.11f, 0.06f, 0.95f));
        GameObject reloadFillObj = CreateUIObject("ReloadFill", reloadBarRoot.transform);
        StretchFull(reloadFillObj.GetComponent<RectTransform>());
        Image reloadFillImg = reloadFillObj.AddComponent<Image>();
        reloadFillImg.color = new Color(0.96f, 0.74f, 0.24f, 1f);
        reloadFillImg.type = Image.Type.Filled;
        reloadFillImg.fillMethod = Image.FillMethod.Horizontal;
        reloadFillImg.raycastTarget = false;
        reloadBarRoot.SetActive(false);

        ui.reloadBarRoot = reloadBarRoot;
        ui.reloadFillImage = reloadFillImg;

        ui.pickupToastText = CreateTMPText("PickupToastText", canvasObj.transform, font, "+19 RESERVE AMMO", 21, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Right,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-28f, 178f), new Vector2(360f, 32f));
        ui.pickupToastText.gameObject.SetActive(false);

        // 5b. Weapon Loadout Hotbar above HUD_BottomRight
        GameObject hotbarRoot = CreateUIObject("WeaponLoadoutBar", canvasObj.transform);
        RectTransform hotbarRt = hotbarRoot.GetComponent<RectTransform>();
        hotbarRt.anchorMin = new Vector2(1f, 0f);
        hotbarRt.anchorMax = new Vector2(1f, 0f);
        hotbarRt.pivot = new Vector2(1f, 0f);
        hotbarRt.anchoredPosition = new Vector2(-24f, 134f);
        hotbarRt.sizeDelta = new Vector2(336f, 34f);

        ui.weaponSlotBackgrounds = new Image[3];
        ui.weaponSlotLabels = new TextMeshProUGUI[3];
        string[] slotTitles = { "[1] RIFLE", "[2] REVOLVER", "[3] KNIFE" };
        float slotWidth = 108f;
        for (int i = 0; i < 3; i++)
        {
            GameObject slotObj = CreateWesternPanel($"WeaponSlot_{i}", hotbarRoot.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(i * (slotWidth + 6f), 0f), new Vector2(slotWidth, 34f), 0.90f, false);
            Transform timber = slotObj.transform.Find("TimberFill");
            ui.weaponSlotBackgrounds[i] = timber != null ? timber.GetComponent<Image>() : slotObj.GetComponent<Image>();
            ui.weaponSlotLabels[i] = CreateTMPText($"SlotLabel_{i}", slotObj.transform, font, slotTitles[i], 13, FontStyles.Bold,
                new Color(0.97f, 0.92f, 0.82f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        // 5c. Stance Badge above HUD_BottomLeft
        GameObject stanceObj = CreateWesternPanel("StanceBadge", canvasObj.transform,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(24f, 114f), new Vector2(170f, 32f), 0.88f, false);
        ui.stanceBadgeRoot = stanceObj;
        ui.stanceBadgeText = CreateTMPText("StanceText", stanceObj.transform, font, "CROUCHING", 16, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        stanceObj.SetActive(false);

        // 6. Tactical 4-line Crosshair, Hit Marker & Score Pop-up
        GameObject crossRoot = CreateUIObject("CrosshairRoot", canvasObj.transform);
        RectTransform crossRt = crossRoot.GetComponent<RectTransform>();
        crossRt.anchorMin = new Vector2(0.5f, 0.5f);
        crossRt.anchorMax = new Vector2(0.5f, 0.5f);
        crossRt.anchoredPosition = Vector2.zero;
        crossRt.sizeDelta = new Vector2(80f, 80f);

        CreateCrosshairTick("CenterDot", crossRoot.transform, Vector2.zero, new Vector2(3f, 3f), new Color(1f, 1f, 1f, 0.85f));
        ui.crosshairTop = CreateCrosshairTick("CrosshairTop", crossRoot.transform, new Vector2(0f, 9f), new Vector2(2.5f, 10f), Color.white);
        ui.crosshairBottom = CreateCrosshairTick("CrosshairBottom", crossRoot.transform, new Vector2(0f, -9f), new Vector2(2.5f, 10f), Color.white);
        ui.crosshairLeft = CreateCrosshairTick("CrosshairLeft", crossRoot.transform, new Vector2(-9f, 0f), new Vector2(10f, 2.5f), Color.white);
        ui.crosshairRight = CreateCrosshairTick("CrosshairRight", crossRoot.transform, new Vector2(9f, 0f), new Vector2(10f, 2.5f), Color.white);

        // Hit marker (4 diagonal ticks)
        GameObject hmObj = CreateUIObject("HitMarker", crossRoot.transform);
        RectTransform hmRt = hmObj.GetComponent<RectTransform>();
        hmRt.anchorMin = new Vector2(0.5f, 0.5f);
        hmRt.anchorMax = new Vector2(0.5f, 0.5f);
        hmRt.anchoredPosition = Vector2.zero;
        hmRt.sizeDelta = new Vector2(40f, 40f);
        CanvasGroup hmGroup = hmObj.AddComponent<CanvasGroup>();
        hmGroup.alpha = 0f;
        hmGroup.blocksRaycasts = false;
        hmGroup.interactable = false;

        var hmImages = new Image[4];
        Vector2[] hmOffsets = { new Vector2(-9f, 9f), new Vector2(9f, 9f), new Vector2(-9f, -9f), new Vector2(9f, -9f) };
        float[] hmAngles = { -45f, 45f, 45f, -45f };
        for (int i = 0; i < 4; i++)
        {
            RectTransform tick = CreateCrosshairTick($"HM_{i}", hmObj.transform, hmOffsets[i], new Vector2(11f, 2.5f), Color.white);
            tick.localEulerAngles = new Vector3(0f, 0f, hmAngles[i]);
            hmImages[i] = tick.GetComponent<Image>();
        }
        ui.hitMarkerGroup = hmGroup;
        ui.hitMarkerImages = hmImages;

        ui.scorePopupText = CreateTMPText("ScorePopupText", crossRoot.transform, font, "+10", 24, FontStyles.Bold,
            new Color(0.42f, 0.96f, 0.56f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 42f), new Vector2(260f, 36f));
        ui.scorePopupText.gameObject.SetActive(false);

        GameObject hintPill = CreateWesternPanel("ShortcutHintPill", canvasObj.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 20f), new Vector2(760f, 34f), 0.78f, false);
        CreateTMPText("ShortcutHintText", hintPill.transform, font,
            "[1-3] WEAPONS   [CTRL/C] CROUCH/SLIDE   [F] INSPECT   [ESC] PAUSE   [G] RULES", 14, FontStyles.Bold,
            new Color(0.90f, 0.83f, 0.70f, 0.95f), TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        // 6b. Stage Transition Banner (Progression Stage Advance)
        GameObject stageBanner = CreateWesternPanel("StageBannerPanel", canvasObj.transform,
            new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(680f, 168f), 0.96f, true);
        ui.stageBannerPanel = stageBanner;
        ui.stageBannerTitleText = CreateTMPText("StageBannerTitle", stageBanner.transform, font, "STAGE 1 CLEARED!", 36, FontStyles.Bold,
            new Color(0.98f, 0.82f, 0.34f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -18f), new Vector2(630f, 44f));
        ui.stageBannerSubtitleText = CreateTMPText("StageBannerSubtitle", stageBanner.transform, font, "ADVANCING TO DIFFICULTY 2", 18, FontStyles.Bold,
            new Color(0.95f, 0.89f, 0.76f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 2f), new Vector2(630f, 36f));
        ui.stageBannerUnlockText = CreateTMPText("StageBannerUnlock", stageBanner.transform, font, "NEW WEAPON UNLOCKED: KNIFE [3]", 22, FontStyles.Bold,
            new Color(0.42f, 0.96f, 0.56f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 18f), new Vector2(630f, 34f));
        stageBanner.SetActive(false);

        // 7. Pause Panel (Warm Sepia Scrim + Frontier Wood Cards)
        GameObject pausePanel = CreatePanel("PausePanel", canvasObj.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.05f, 0.03f, 0.02f, 0.80f));
        StretchFull(pausePanel.GetComponent<RectTransform>());

        GameObject pauseBox = CreateWesternPanel("PauseCard", pausePanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(440f, 532f), 0.96f, true);
        ui.pauseCard = pauseBox;

        CreateTMPText("PauseTitle", pauseBox.transform, font, "PAUSED", 38, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.36f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -22f), new Vector2(360f, 48f));
        CreateBrassDivider(pauseBox.transform, -76f, 320f);

        ui.resumeButton = CreateUIButton("ResumeButton", pauseBox.transform, font, "RESUME",
            new Vector2(0f, 142f), new Vector2(276f, 46f), new Color(0.24f, 0.45f, 0.23f));
        ui.pauseDifficultyButton = CreateUIButton("PauseDifficultyButton", pauseBox.transform, font, "DIFFICULTY [G]",
            new Vector2(0f, 82f), new Vector2(276f, 46f), new Color(0.58f, 0.35f, 0.14f));
        ui.pauseSettingsButton = CreateUIButton("PauseSettingsButton", pauseBox.transform, font, "SETTINGS [O]",
            new Vector2(0f, 22f), new Vector2(276f, 46f), new Color(0.38f, 0.25f, 0.16f));
        ui.pauseChangeModeButton = CreateUIButton("PauseChangeModeButton", pauseBox.transform, font, "CHANGE MODE",
            new Vector2(0f, -38f), new Vector2(276f, 46f), new Color(0.45f, 0.33f, 0.15f));
        ui.pauseRestartButton = CreateUIButton("PauseRestartButton", pauseBox.transform, font, "RESTART ROUND",
            new Vector2(0f, -98f), new Vector2(276f, 46f), new Color(0.38f, 0.25f, 0.16f));
        ui.pauseMainMenuButton = CreateUIButton("PauseMainMenuButton", pauseBox.transform, font, "MAIN MENU",
            new Vector2(0f, -158f), new Vector2(276f, 46f), new Color(0.52f, 0.20f, 0.16f));

        // 7b. In-Game Settings Panel inside PausePanel
        GameObject inGameSettings = CreateWesternPanel("InGameSettingsPanel", pausePanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(650f, 524f), 0.97f, true);

        CreateTMPText("InGameSettingsTitle", inGameSettings.transform, font, "SETTINGS", 38, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.36f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(460f, 48f));
        CreateBrassDivider(inGameSettings.transform, -72f, 520f);

        ui.inGameMainVolumeSlider = CreateSettingsSliderRow(inGameSettings.transform, font, "MAIN VOLUME", -114f,
            0f, 1f, GameSettings.DefaultMainVolume, "100%", out ui.inGameMainVolumeValueText);
        ui.inGameSoundVolumeSlider = CreateSettingsSliderRow(inGameSettings.transform, font, "SOUND VOLUME", -186f,
            0f, 1f, GameSettings.DefaultSoundVolume, "70%", out ui.inGameSoundVolumeValueText);
        ui.inGameSfxVolumeSlider = CreateSettingsSliderRow(inGameSettings.transform, font, "SFX VOLUME", -258f,
            0f, 1f, GameSettings.DefaultSfxVolume, "100%", out ui.inGameSfxVolumeValueText);
        ui.inGameSensitivitySlider = CreateSettingsSliderRow(inGameSettings.transform, font, "SENSITIVITY", -330f,
            GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.DefaultMouseSensitivity, "0.16", out ui.inGameSensitivityValueText);

        ui.inGameResetSettingsButton = CreateUIButton("InGameResetSettingsButton", inGameSettings.transform, font, "RESET DEFAULTS",
            new Vector2(-132f, -182f), new Vector2(236f, 50f), new Color(0.58f, 0.35f, 0.14f));
        ui.inGameCloseSettingsButton = CreateUIButton("InGameCloseSettingsButton", inGameSettings.transform, font, "BACK",
            new Vector2(132f, -182f), new Vector2(236f, 50f), new Color(0.24f, 0.45f, 0.23f));

        inGameSettings.SetActive(false);
        ui.inGameSettingsPanel = inGameSettings;

        // 7c. In-Game Difficulty & Match Rules Panel inside PausePanel
        GameObject inGameDiff = CreateWesternPanel("InGameDifficultyPanel", pausePanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(690f, 568f), 0.97f, true);

        CreateTMPText("InGameDiffTitle", inGameDiff.transform, font, "DIFFICULTY & MATCH RULES", 32, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.36f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -18f), new Vector2(620f, 44f));
        CreateBrassDivider(inGameDiff.transform, -66f, 560f);

        ui.diffCycleButton = CreateDifficultyOptionRow(inGameDiff.transform, font, "DIFFICULTY", "LEVEL 2", -96f,
            new Color(0.58f, 0.35f, 0.14f), out ui.diffValueText);

        ui.diffDescText = CreateTMPText("DifficultyDescText", inGameDiff.transform, font,
            GameSettings.GetDifficultyDescription(GameSettings.DefaultDifficulty), 15, FontStyles.Normal,
            new Color(0.85f, 0.78f, 0.62f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -136f), new Vector2(630f, 26f));

        ui.ammoModeButton = CreateDifficultyOptionRow(inGameDiff.transform, font, "AMMO MODE", "LIMITED", -178f,
            new Color(0.38f, 0.25f, 0.16f), out ui.ammoModeValueText);
        ui.lifeModeButton = CreateDifficultyOptionRow(inGameDiff.transform, font, "LIFE MODE", "LIMITED", -232f,
            new Color(0.38f, 0.25f, 0.16f), out ui.lifeModeValueText);
        ui.timeModeButton = CreateDifficultyOptionRow(inGameDiff.transform, font, "TIME MODE", "TIMED", -286f,
            new Color(0.38f, 0.25f, 0.16f), out ui.timeModeValueText);
        ui.enemyQuotaButton = CreateDifficultyOptionRow(inGameDiff.transform, font, "TARGET QUOTA", "10 ENEMIES", -340f,
            new Color(0.42f, 0.32f, 0.16f), out ui.enemyQuotaValueText);

        ui.computedTimerPreviewText = CreateTMPText("ComputedTimerPreview", inGameDiff.transform, font,
            "ROUND TIMER: 30s (10 TARGETS)", 18, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -388f), new Vector2(600f, 30f));

        ui.difficultyApplyRestartButton = CreateUIButton("DiffApplyRestartButton", inGameDiff.transform, font, "APPLY & RESTART",
            new Vector2(-138f, -214f), new Vector2(248f, 50f), new Color(0.24f, 0.45f, 0.23f));
        ui.difficultyBackButton = CreateUIButton("DiffBackButton", inGameDiff.transform, font, "BACK",
            new Vector2(138f, -214f), new Vector2(248f, 50f), new Color(0.38f, 0.25f, 0.16f));

        inGameDiff.SetActive(false);
        ui.inGameDifficultyPanel = inGameDiff;

        pausePanel.SetActive(false);
        ui.pausePanel = pausePanel;

        // 8. Results / Termination Panel
        GameObject resultsPanel = CreatePanel("ResultsPanel", canvasObj.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.05f, 0.03f, 0.02f, 0.82f));
        StretchFull(resultsPanel.GetComponent<RectTransform>());

        GameObject resCard = CreateWesternPanel("ResultsCard", resultsPanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(640f, 488f), 0.97f, true);

        ui.resultsTitleText = CreateTMPText("ResultsTitle", resCard.transform, font, "MISSION COMPLETE", 38, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.34f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -22f), new Vector2(580f, 48f));

        ui.resultsSubtitleText = CreateTMPText("ResultsSubtitle", resCard.transform, font, "Session ended.", 18, FontStyles.Normal,
            new Color(0.85f, 0.78f, 0.64f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -72f), new Vector2(580f, 32f));
        CreateBrassDivider(resCard.transform, -110f, 520f);

        ui.statsHitsText = CreateStatRow(resCard.transform, font, "TOTAL HITS", "0 / 10", -134f);
        ui.statsHeadshotsText = CreateStatRow(resCard.transform, font, "HEADSHOTS (1-SHOT)", "0", -176f);
        ui.statsScoreText = CreateStatRow(resCard.transform, font, "TOTAL SCORE", "0", -218f);
        ui.statsAccuracyText = CreateStatRow(resCard.transform, font, "ACCURACY", "0.0%", -260f);
        ui.statsTimeText = CreateStatRow(resCard.transform, font, "TIME REMAINING", "0.0s", -302f);

        ui.playAgainButton = CreateUIButton("PlayAgainButton", resCard.transform, font, "PLAY AGAIN",
            new Vector2(-190f, -158f), new Vector2(180f, 52f), new Color(0.24f, 0.45f, 0.23f));
        ui.playAgainButtonLabel = ui.playAgainButton.GetComponentInChildren<TextMeshProUGUI>();
        ui.resultsChangeModeButton = CreateUIButton("ResultsChangeModeButton", resCard.transform, font, "CHANGE MODE",
            new Vector2(0f, -158f), new Vector2(180f, 52f), new Color(0.58f, 0.35f, 0.14f));
        ui.resultsMainMenuButton = CreateUIButton("ResultsMainMenuButton", resCard.transform, font, "MAIN MENU",
            new Vector2(190f, -158f), new Vector2(180f, 52f), new Color(0.52f, 0.20f, 0.16f));

        CreateTMPText("RestartHint", resCard.transform, font, "Press [R] to Quick Restart", 15, FontStyles.Normal,
            new Color(0.80f, 0.72f, 0.58f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 16f), new Vector2(360f, 24f));

        resultsPanel.SetActive(false);
        ui.resultsPanel = resultsPanel;

        // 9. Mode Selection Panel (Progression vs. Freeplay shown upon entering arena)
        GameObject modePanel = CreatePanel("ModeSelectPanel", canvasObj.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.05f, 0.03f, 0.02f, 0.84f));
        StretchFull(modePanel.GetComponent<RectTransform>());

        GameObject modeCard = CreateWesternPanel("ModeSelectCard", modePanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(900f, 560f), 0.97f, true);

        CreateTMPText("ModeSelectTitle", modeCard.transform, font, "CHOOSE YOUR MODE", 44, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.36f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -24f), new Vector2(760f, 52f));
        CreateTMPText("ModeSelectSubtitle", modeCard.transform, font,
            "Select Progression to climb all 4 difficulties & unlock weapons, or Freeplay to customize any ruleset.", 17, FontStyles.Normal,
            new Color(0.86f, 0.79f, 0.65f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -78f), new Vector2(820f, 28f));
        CreateBrassDivider(modeCard.transform, -112f, 760f);

        // Left Card: Progression Mode
        GameObject progCard = CreateWesternPanel("ProgressionModeCard", modeCard.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-205f, -10f), new Vector2(380f, 300f), 0.94f, true);
        CreateTMPText("ProgTitle", progCard.transform, font, "PROGRESSION", 30, FontStyles.Bold,
            new Color(0.98f, 0.80f, 0.34f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(340f, 38f));
        CreateTMPText("ProgDetails", progCard.transform, font,
            "â€¢ Starts at Difficulty 1 (1-shot, no return fire)\n" +
            "â€¢ Advances automatically 1 â†’ 2 â†’ 3 â†’ 4\n" +
            "â€¢ Stage 1: Rifle [1]\n" +
            "â€¢ Stage 2: Unlocks Knife [3]\n" +
            "â€¢ Stage 3: Unlocks Revolver [2]\n" +
            "â€¢ 10 Targets per Stage  |  Limited Ammo & HP",
            16, FontStyles.Normal, new Color(0.92f, 0.86f, 0.74f), TextAlignmentOptions.TopLeft,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 6f), new Vector2(332f, 150f));
        ui.progressionModeButton = CreateUIButton("ProgressionModeButton", progCard.transform, font, "START PROGRESSION",
            new Vector2(0f, -104f), new Vector2(280f, 48f), new Color(0.58f, 0.35f, 0.14f));

        // Right Card: Freeplay Mode
        GameObject freeCard = CreateWesternPanel("FreeplayModeCard", modeCard.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(205f, -10f), new Vector2(380f, 300f), 0.94f, true);
        CreateTMPText("FreeTitle", freeCard.transform, font, "FREEPLAY", 30, FontStyles.Bold,
            new Color(0.45f, 0.86f, 0.84f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(340f, 38f));
        CreateTMPText("FreeDetails", freeCard.transform, font,
            "â€¢ Full Arsenal from the Start!\n" +
            "â€¢ Rifle [1], Revolver [2], Knife [3]\n" +
            "â€¢ Adjust Difficulty 1â€“4 anytime [G]\n" +
            "â€¢ Toggle Infinite Ammo, Life & Timer\n" +
            "â€¢ Choose Target Quota (10 / 20 / 30)\n" +
            "â€¢ Crouch & Slide [Ctrl / C]",
            16, FontStyles.Normal, new Color(0.92f, 0.86f, 0.74f), TextAlignmentOptions.TopLeft,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 6f), new Vector2(332f, 150f));
        ui.freeplayModeButton = CreateUIButton("FreeplayModeButton", freeCard.transform, font, "START FREEPLAY",
            new Vector2(0f, -104f), new Vector2(280f, 48f), new Color(0.24f, 0.45f, 0.23f));

        ui.modeSelectMainMenuButton = CreateUIButton("ModeSelectMainMenuButton", modeCard.transform, font, "BACK TO TITLE SCREEN",
            new Vector2(0f, -214f), new Vector2(280f, 44f), new Color(0.52f, 0.20f, 0.16f));

        modePanel.SetActive(true);
        ui.modeSelectPanel = modePanel;

        return ui;
    }

    private static TextMeshProUGUI CreateStatRow(Transform parent, TMP_FontAsset font, string label, string initialValue, float yFromTop)
    {
        CreateTMPText(label + "_Label", parent, font, label, 20, FontStyles.Bold,
            new Color(0.83f, 0.75f, 0.60f), TextAlignmentOptions.Left,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(52f, yFromTop), new Vector2(280f, 30f));

        return CreateTMPText(label + "_Value", parent, font, initialValue, 21, FontStyles.Bold,
            new Color(0.97f, 0.92f, 0.82f), TextAlignmentOptions.Right,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-52f, yFromTop), new Vector2(180f, 30f));
    }

    private static RectTransform CreateCrosshairTick(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = obj.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static GameObject CreatePanel(
        string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 anchoredPos, Vector2 sizeDelta, Color color)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        Image img = obj.AddComponent<Image>();
        img.color = color;
        return obj;
    }

    private static TextMeshProUGUI CreateTMPText(
        string name, Transform parent, TMP_FontAsset font,
        string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;

        Shadow shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.85f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        return tmp;
    }

    private static TMP_FontAsset LoadWesternFont()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(WesternFontPath);
        if (font == null)
            throw new Exception($"[CrosshairClashBuilder] Missing Wild West TMP_FontAsset at {WesternFontPath}");
        return font;
    }

    private static GameObject CreateWesternPanel(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        float fillAlpha = 0.92f,
        bool addCornerRivets = true)
    {
        GameObject outer = CreatePanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta,
            new Color(0.14f, 0.08f, 0.04f, Mathf.Min(1f, fillAlpha + 0.06f)));

        GameObject brass = CreatePanel("BrassTrim", outer.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.66f, 0.46f, 0.21f, 0.90f));
        StretchFull(brass.GetComponent<RectTransform>(), 2f);
        brass.GetComponent<Image>().raycastTarget = false;

        GameObject inner = CreatePanel("TimberFill", outer.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.12f, 0.08f, 0.05f, fillAlpha));
        StretchFull(inner.GetComponent<RectTransform>(), 4.5f);
        inner.GetComponent<Image>().raycastTarget = false;

        if (addCornerRivets)
        {
            Color rivetColor = new Color(0.55f, 0.48f, 0.38f, 0.94f);
            Vector2[] anchors = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
            Vector2[] offsets = { new Vector2(9f, -9f), new Vector2(-9f, -9f), new Vector2(9f, 9f), new Vector2(-9f, 9f) };
            for (int i = 0; i < 4; i++)
            {
                GameObject rivet = CreatePanel($"Rivet_{i}", outer.transform,
                    anchors[i], anchors[i], new Vector2(0.5f, 0.5f),
                    offsets[i], new Vector2(6f, 6f), rivetColor);
                rivet.GetComponent<Image>().raycastTarget = false;
            }
        }

        return outer;
    }

    private static void CreateBrassDivider(Transform parent, float yFromTop, float width)
    {
        GameObject div = CreatePanel("BrassDivider", parent,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, yFromTop), new Vector2(width, 2f), new Color(0.76f, 0.55f, 0.26f, 0.85f));
        div.GetComponent<Image>().raycastTarget = false;
    }

    private static Button CreateUIButton(string name, Transform parent, TMP_FontAsset font, string label, Vector2 anchoredPos, Vector2 size, Color bgColor)
    {
        GameObject obj = CreatePanel(name, parent,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            anchoredPos, size, new Color(0.13f, 0.07f, 0.04f, 1f));

        GameObject plank = CreatePanel("WoodPlankFill", obj.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, bgColor);
        StretchFull(plank.GetComponent<RectTransform>(), 2.5f);

        GameObject topHighlight = CreatePanel("BrassHighlight", plank.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 2f), new Color(0.95f, 0.78f, 0.42f, 0.45f));
        topHighlight.GetComponent<Image>().raycastTarget = false;

        Button btn = obj.AddComponent<Button>();
        btn.targetGraphic = plank.GetComponent<Image>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.16f, 1.08f, 0.94f, 1f);
        cb.pressedColor = new Color(0.76f, 0.70f, 0.62f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        obj.AddComponent<UIButtonSfx>();

        CreateTMPText("Label", obj.transform, font, label, 21, FontStyles.Bold, new Color(0.97f, 0.92f, 0.82f),
            TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        return btn;
    }

    private static Button CreateDifficultyOptionRow(
        Transform parent,
        TMP_FontAsset font,
        string label,
        string initialValue,
        float yFromTop,
        Color btnColor,
        out TextMeshProUGUI valueText)
    {
        GameObject row = CreateUIObject(label + "_DiffRow", parent);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 1f);
        rowRt.anchorMax = new Vector2(0.5f, 1f);
        rowRt.pivot = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = new Vector2(0f, yFromTop);
        rowRt.sizeDelta = new Vector2(580f, 46f);

        CreateTMPText("Label", row.transform, font, label, 20, FontStyles.Bold,
            new Color(0.95f, 0.89f, 0.77f), TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(240f, 40f));

        GameObject btnObj = CreatePanel("OptionButton", row.transform,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(276f, 42f), new Color(0.13f, 0.07f, 0.04f, 1f));

        GameObject plank = CreatePanel("WoodPlankFill", btnObj.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, btnColor);
        StretchFull(plank.GetComponent<RectTransform>(), 2.5f);

        GameObject topHighlight = CreatePanel("BrassHighlight", plank.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(0f, 2f), new Color(0.95f, 0.78f, 0.42f, 0.45f));
        topHighlight.GetComponent<Image>().raycastTarget = false;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = plank.GetComponent<Image>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.16f, 1.08f, 0.94f, 1f);
        cb.pressedColor = new Color(0.76f, 0.70f, 0.62f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        btnObj.AddComponent<UIButtonSfx>();

        valueText = CreateTMPText("ValueLabel", btnObj.transform, font, initialValue, 19, FontStyles.Bold,
            new Color(0.97f, 0.92f, 0.82f), TextAlignmentOptions.Center,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        return btn;
    }

    private static void StretchFull(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void SetupManagers(
        Dictionary<string, AudioClip> audioClips,
        UIManager uiManager,
        PlayerController playerCtrl,
        MouseLook mouseLook,
        WeaponController weaponCtrl,
        PlayerHealth playerHealth,
        Transform spawnPoint,
        Transform[] spawnPoints,
        Target[] activeTargets,
        AmmoPickup[] pickups)
    {
        GameObject gmObj = GameObject.Find("GameManager");
        if (gmObj == null) gmObj = new GameObject("GameManager");

        AudioManager am = gmObj.GetComponent<AudioManager>() ?? gmObj.AddComponent<AudioManager>();
        am.gunshotClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Gunshots/sfx_wpn_ar_gunshot_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Gunshots/sfx_wpn_ar_gunshot_02.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Gunshots/sfx_wpn_ar_gunshot_03.wav")
        };
        am.gunshotTailClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Gunshots/sfx_wpn_ar_tail_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Gunshots/sfx_wpn_ar_tail_02.wav")
        };
        am.gunshotClip = am.gunshotClips[0];
        am.reloadMagOutClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Reload/sfx_wpn_ar_reload_01_magOut.wav");
        am.reloadMagDrawClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Reload/sfx_wpn_ar_reload_02_magDraw.wav");
        am.reloadMagInClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Reload/sfx_wpn_ar_reload_03_magIn.wav");
        am.reloadChargeClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Reload/sfx_wpn_ar_reload_04_charge.wav");
        am.reloadStartClip = am.reloadMagOutClip;
        am.reloadCompleteClip = am.reloadChargeClip;
        am.weaponEquipClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/AssaultRifle/Foley/sfx_wpn_ar_foley_equip_01.wav");
        am.emptyClickClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_01_slideLock.wav");
        am.ammoPickupClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Shotgun/Reload/sfx_wpn_sgn_reload_03_shellDraw.wav");
        am.enemyShotClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_02.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_03.wav")
        };
        am.enemyShotClip = am.enemyShotClips[0];
        am.enemySpawnClip = audioClips["enemy_spawn"];
        am.shieldBreakClip = audioClips["shield_break"];
        am.bodyHitClip = audioClips["body_hit"];
        am.headshotClip = audioClips["headshot"];
        am.targetEliminatedClip = audioClips["target_eliminated"];
        am.playerHurtClip = audioClips["player_hurt"];
        am.fallDamageClip = audioClips["fall_damage"];
        am.countdown10sClip = audioClips["countdown_10s"];
        am.countdownTickClip = audioClips["countdown_tick"];
        am.victoryClip = audioClips["victory"];
        am.defeatClip = audioClips["defeat"];
        am.uiHoverClip = audioClips["ui_hover"];
        am.uiClickClip = audioClips["ui_click"];

        // Wire Handgun (Revolver) SFX from FreeWeaponSFX_v1.1/Handgun
        am.pistolShotClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_02.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_03.wav")
        };
        am.pistolShotClip = am.pistolShotClips[0];
        am.pistolTailClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_tail_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_tail_02.wav")
        };
        am.pistolEquipClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_02.wav")
        };
        am.pistolReloadSlideLockClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_01_slideLock.wav");
        am.pistolReloadMagOutClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_02_magOut.wav");
        am.pistolReloadMagDrawClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_03_magDraw.wav");
        am.pistolReloadMagInClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_04_magIn.wav");
        am.pistolReloadChargeClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_05_charge.wav");

        // Wire Knife & Slide SFX
        am.knifeEquipClip = audioClips["knife_equip"];
        am.knifeSlashClips = new[]
        {
            audioClips["knife_slash_01"],
            audioClips["knife_slash_02"]
        };
        am.knifeHeavyClip = audioClips["knife_heavy"];
        am.slideClip = audioClips["slide_whoosh"];

        TimerManager tm = gmObj.GetComponent<TimerManager>() ?? gmObj.AddComponent<TimerManager>();
        tm.roundDuration = 30f;

        GameManager gm = gmObj.GetComponent<GameManager>() ?? gmObj.AddComponent<GameManager>();
        gm.targetHitQuota = 10;
        gm.bodyKillPoints = 10;
        gm.headshotKillPoints = 20;
        gm.roundDuration = 30f;
        gm.timerManager = tm;
        gm.uiManager = uiManager;
        gm.playerController = playerCtrl;
        gm.mouseLook = mouseLook;
        gm.weaponController = weaponCtrl;
        gm.playerHealth = playerHealth;
        gm.playerSpawnPoint = spawnPoint;
        gm.targetSpawnPoints = spawnPoints;
        gm.targets = activeTargets;
        gm.ammoPickups = pickups;
    }

    private static void ConfigureBuildSettings()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(StartScreenScenePath, true),
            new EditorBuildSettingsScene(TargetScenePath, true)
        };
    }

    // -------------------------------------------------------------------------
    // 5H. Start Screen Scene Builder (Video Loop + Left Menu + Settings)
    // -------------------------------------------------------------------------
    private static void BuildStartScreenScene(Dictionary<string, AudioClip> audioClips)
    {
        if (!Directory.Exists("Assets/Scenes"))
            Directory.CreateDirectory("Assets/Scenes");
        if (!Directory.Exists("Assets/Materials"))
            Directory.CreateDirectory("Assets/Materials");

        Sprite logoSprite = ConfigureUiSprite(StartLogoPath);
        Sprite playSprite = ConfigureUiSprite(StartPlayBtnPath);
        Sprite settingsSprite = ConfigureUiSprite(StartSettingsBtnPath);
        Sprite quitSprite = ConfigureUiSprite(StartQuitBtnPath);

        VideoClip bgClip = AssetDatabase.LoadAssetAtPath<VideoClip>(StartVideoPath);
        if (bgClip == null)
            throw new Exception($"[CrosshairClashBuilder] Missing VideoClip at {StartVideoPath}");

        RenderTexture existingRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(StartVideoRTPath);
        if (existingRT != null)
            AssetDatabase.DeleteAsset(StartVideoRTPath);

        RenderTexture videoRT = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
        {
            name = "StartScreenVideoRT",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        videoRT.Create();
        AssetDatabase.CreateAsset(videoRT, StartVideoRTPath);
        videoRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(StartVideoRTPath);

        Scene startScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Camera + AudioListener
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camObj.AddComponent<AudioListener>();

        // InputSystem EventSystem
        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();

        TMP_FontAsset font = LoadWesternFont();

        // Root Canvas
        GameObject canvasObj = new GameObject("StartScreenCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. Looped Video Background
        GameObject videoObj = CreateUIObject("VideoBackground", canvasObj.transform);
        StretchFull(videoObj.GetComponent<RectTransform>());
        RawImage videoRaw = videoObj.AddComponent<RawImage>();
        videoRaw.texture = videoRT;
        videoRaw.color = Color.white;
        videoRaw.raycastTarget = false;

        AspectRatioFitter arf = videoObj.AddComponent<AspectRatioFitter>();
        arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        arf.aspectRatio = 16f / 9f;

        AudioSource bgAudio = videoObj.AddComponent<AudioSource>();
        bgAudio.playOnAwake = false;
        bgAudio.spatialBlend = 0f;
        bgAudio.volume = GameSettings.DefaultSoundVolume;

        VideoPlayer vp = videoObj.AddComponent<VideoPlayer>();
        vp.clip = bgClip;
        vp.isLooping = true;
        vp.playOnAwake = true;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = videoRT;
        vp.aspectRatio = VideoAspectRatio.Stretch;
        vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
        vp.SetTargetAudioSource(0, bgAudio);

        // 2. Left-Side Subtle Dark Scrim + Menu Column
        CreatePanel("LeftScrim", canvasObj.transform,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(560f, 0f), new Color(0.05f, 0.04f, 0.03f, 0.54f))
            .GetComponent<Image>().raycastTarget = false;

        GameObject leftColumn = CreateUIObject("LeftMenuColumn", canvasObj.transform);
        RectTransform leftRt = leftColumn.GetComponent<RectTransform>();
        leftRt.anchorMin = new Vector2(0f, 0.5f);
        leftRt.anchorMax = new Vector2(0f, 0.5f);
        leftRt.pivot = new Vector2(0.5f, 0.5f);
        leftRt.anchoredPosition = new Vector2(280f, 0f);
        leftRt.sizeDelta = new Vector2(480f, 920f);

        // Logo centered in the open sky area to the right of LeftScrim
        GameObject logoContainer = CreateUIObject("Logo", canvasObj.transform);
        RectTransform logoRt = logoContainer.GetComponent<RectTransform>();
        logoRt.anchorMin = new Vector2(0f, 0.5f);
        logoRt.anchorMax = new Vector2(0f, 0.5f);
        logoRt.pivot = new Vector2(0.5f, 0.5f);
        logoRt.anchoredPosition = new Vector2(832f, 235f);
        logoRt.sizeDelta = new Vector2(480f, 230f);
        CreateTrimmedSpriteGraphic(logoContainer.transform, logoSprite, new Vector2(480f, 230f));

        // Play, Settings, Quit buttons stacked neatly on left side
        Button playBtn = CreateSpriteMenuButton("PlayButton", leftColumn.transform, playSprite,
            new Vector2(0f, 118f), new Vector2(340f, 96f));
        Button settingsBtn = CreateSpriteMenuButton("SettingsButton", leftColumn.transform, settingsSprite,
            new Vector2(0f, 0f), new Vector2(340f, 96f));
        Button quitBtn = CreateSpriteMenuButton("QuitButton", leftColumn.transform, quitSprite,
            new Vector2(0f, -118f), new Vector2(340f, 96f));

        // 3. Settings Overlay Panel (centered slightly right of left menu, Wild West timber/brass frame)
        GameObject settingsPanel = CreateWesternPanel("SettingsPanel", canvasObj.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(240f, 0f), new Vector2(650f, 524f), 0.96f, true);

        CreateTMPText("SettingsTitle", settingsPanel.transform, font, "SETTINGS", 40, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.36f), TextAlignmentOptions.Center,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -20f), new Vector2(460f, 48f));
        CreateBrassDivider(settingsPanel.transform, -72f, 520f);

        Slider mainVolSlider = CreateSettingsSliderRow(settingsPanel.transform, font, "MAIN VOLUME", -114f,
            0f, 1f, GameSettings.DefaultMainVolume, "100%", out TextMeshProUGUI mainVolVal);
        Slider soundVolSlider = CreateSettingsSliderRow(settingsPanel.transform, font, "SOUND VOLUME", -186f,
            0f, 1f, GameSettings.DefaultSoundVolume, "70%", out TextMeshProUGUI soundVolVal);
        Slider sfxVolSlider = CreateSettingsSliderRow(settingsPanel.transform, font, "SFX VOLUME", -258f,
            0f, 1f, GameSettings.DefaultSfxVolume, "100%", out TextMeshProUGUI sfxVolVal);
        Slider sensSlider = CreateSettingsSliderRow(settingsPanel.transform, font, "SENSITIVITY", -330f,
            GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.DefaultMouseSensitivity, "0.16", out TextMeshProUGUI sensVal);

        Button resetBtn = CreateUIButton("ResetSettingsButton", settingsPanel.transform, font, "RESET DEFAULTS",
            new Vector2(-132f, -182f), new Vector2(236f, 50f), new Color(0.58f, 0.35f, 0.14f));
        Button closeBtn = CreateUIButton("CloseSettingsButton", settingsPanel.transform, font, "CLOSE",
            new Vector2(132f, -182f), new Vector2(236f, 50f), new Color(0.24f, 0.45f, 0.23f));

        settingsPanel.SetActive(false);

        // 4. Managers (AudioManager + StartScreenController)
        GameObject mgrObj = new GameObject("StartScreenManager");
        AudioManager am = mgrObj.AddComponent<AudioManager>();
        am.enemySpawnClip = audioClips["enemy_spawn"];
        am.uiHoverClip = audioClips["ui_hover"];
        am.uiClickClip = audioClips["ui_click"];

        // Wire Handgun (Revolver) SFX from FreeWeaponSFX_v1.1/Handgun
        am.pistolShotClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_02.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_gunshot_03.wav")
        };
        am.pistolShotClip = am.pistolShotClips[0];
        am.pistolTailClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_tail_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Gunshots/sfx_wpn_hgn_tail_02.wav")
        };
        am.pistolEquipClips = new[]
        {
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_01.wav"),
            LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Foley/sfx_wpn_hgn_foley_equip_02.wav")
        };
        am.pistolReloadSlideLockClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_01_slideLock.wav");
        am.pistolReloadMagOutClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_02_magOut.wav");
        am.pistolReloadMagDrawClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_03_magDraw.wav");
        am.pistolReloadMagInClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_04_magIn.wav");
        am.pistolReloadChargeClip = LoadAudioRequired("Assets/FreeWeaponSFX_v1.1/Handgun/Reload/sfx_wpn_hgn_reload_05_charge.wav");

        // Wire Knife & Slide SFX
        am.knifeEquipClip = audioClips["knife_equip"];
        am.knifeSlashClips = new[]
        {
            audioClips["knife_slash_01"],
            audioClips["knife_slash_02"]
        };
        am.knifeHeavyClip = audioClips["knife_heavy"];
        am.slideClip = audioClips["slide_whoosh"];

        StartScreenController ctrl = mgrObj.AddComponent<StartScreenController>();
        ctrl.gameSceneName = "ShootingGame";
        ctrl.backgroundVideo = vp;
        ctrl.backgroundAudioSource = bgAudio;
        ctrl.playButton = playBtn;
        ctrl.settingsButton = settingsBtn;
        ctrl.quitButton = quitBtn;
        ctrl.settingsPanel = settingsPanel;
        ctrl.mainVolumeSlider = mainVolSlider;
        ctrl.soundVolumeSlider = soundVolSlider;
        ctrl.sfxVolumeSlider = sfxVolSlider;
        ctrl.sensitivitySlider = sensSlider;
        ctrl.mainVolumeValueText = mainVolVal;
        ctrl.soundVolumeValueText = soundVolVal;
        ctrl.sfxVolumeValueText = sfxVolVal;
        ctrl.sensitivityValueText = sensVal;
        ctrl.resetSettingsButton = resetBtn;
        ctrl.closeSettingsButton = closeBtn;

        EditorSceneManager.SaveScene(startScene, StartScreenScenePath);
    }

    private static Sprite ConfigureUiSprite(string assetPath)
    {
        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti == null)
            throw new Exception($"[CrosshairClashBuilder] Missing TextureImporter for {assetPath}");

        bool dirty = false;
        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (!ti.isReadable) { ti.isReadable = true; dirty = true; }

        if (dirty)
            ti.SaveAndReimport();

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (sprite == null)
            throw new Exception($"[CrosshairClashBuilder] Failed to load Sprite at {assetPath}");

        return sprite;
    }

    private static Rect GetOpaqueBoundsNormalized(Texture2D tex)
    {
        Color32[] pixels = tex.GetPixels32();
        int w = tex.width;
        int h = tex.height;
        int minX = w, maxX = -1, minY = h, maxY = -1;

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                if (pixels[row + x].a > 16)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
            return new Rect(0f, 0f, 1f, 1f);

        return new Rect(
            minX / (float)w,
            minY / (float)h,
            (maxX - minX + 1) / (float)w,
            (maxY - minY + 1) / (float)h);
    }

    private static Image CreateTrimmedSpriteGraphic(Transform parent, Sprite sprite, Vector2 targetVisibleSize)
    {
        Texture2D tex = sprite.texture;
        Rect normBounds = GetOpaqueBoundsNormalized(tex);

        float opaqueW = normBounds.width * tex.width;
        float opaqueH = normBounds.height * tex.height;
        float opaqueAspect = opaqueW / Mathf.Max(1f, opaqueH);
        float targetAspect = targetVisibleSize.x / Mathf.Max(1f, targetVisibleSize.y);

        float visW, visH;
        if (opaqueAspect >= targetAspect)
        {
            visW = targetVisibleSize.x;
            visH = visW / opaqueAspect;
        }
        else
        {
            visH = targetVisibleSize.y;
            visW = visH * opaqueAspect;
        }

        float fullW = visW / Mathf.Max(0.01f, normBounds.width);
        float fullH = visH / Mathf.Max(0.01f, normBounds.height);
        float centerNormX = normBounds.x + normBounds.width * 0.5f;
        float centerNormY = normBounds.y + normBounds.height * 0.5f;

        GameObject gfx = CreateUIObject("Graphic", parent);
        RectTransform rt = gfx.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(fullW, fullH);
        rt.anchoredPosition = new Vector2(-(centerNormX - 0.5f) * fullW, -(centerNormY - 0.5f) * fullH);

        Image img = gfx.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = false;
        img.raycastTarget = false;
        return img;
    }

    private static Button CreateSpriteMenuButton(string name, Transform parent, Sprite sprite, Vector2 anchoredPos, Vector2 hitSize)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = hitSize;

        Image hitArea = obj.AddComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        hitArea.raycastTarget = true;

        Image gfxImg = CreateTrimmedSpriteGraphic(obj.transform, sprite, hitSize);

        Button btn = obj.AddComponent<Button>();
        btn.targetGraphic = gfxImg;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.1f, 1.06f, 0.96f, 1f);
        cb.pressedColor = new Color(0.82f, 0.78f, 0.72f, 1f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        obj.AddComponent<UIButtonSfx>();
        return btn;
    }

    private static Slider CreateSettingsSliderRow(
        Transform parent,
        TMP_FontAsset font,
        string label,
        float yFromTop,
        float minVal,
        float maxVal,
        float initialVal,
        string initialText,
        out TextMeshProUGUI valueText)
    {
        GameObject row = CreateUIObject(label + "_Row", parent);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 1f);
        rowRt.anchorMax = new Vector2(0.5f, 1f);
        rowRt.pivot = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = new Vector2(0f, yFromTop);
        rowRt.sizeDelta = new Vector2(540f, 52f);

        CreateTMPText("Label", row.transform, font, label, 20, FontStyles.Bold,
            new Color(0.95f, 0.89f, 0.77f), TextAlignmentOptions.Left,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(205f, 40f));

        valueText = CreateTMPText("Value", row.transform, font, initialText, 20, FontStyles.Bold,
            new Color(0.96f, 0.80f, 0.36f), TextAlignmentOptions.Right,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            Vector2.zero, new Vector2(82f, 40f));

        GameObject sliderObj = CreateUIObject("Slider", row.transform);
        RectTransform sliderRt = sliderObj.GetComponent<RectTransform>();
        sliderRt.anchorMin = new Vector2(0.5f, 0.5f);
        sliderRt.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRt.pivot = new Vector2(0.5f, 0.5f);
        sliderRt.anchoredPosition = new Vector2(48f, 0f);
        sliderRt.sizeDelta = new Vector2(235f, 28f);

        GameObject bg = CreatePanel("Background", sliderObj.transform,
            new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.16f, 0.10f, 0.06f, 1f));
        StretchFull(bg.GetComponent<RectTransform>());

        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        RectTransform faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.25f);
        faRt.anchorMax = new Vector2(1f, 0.75f);
        faRt.offsetMin = new Vector2(4f, 0f);
        faRt.offsetMax = new Vector2(-4f, 0f);

        GameObject fill = CreatePanel("Fill", fillArea.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.80f, 0.56f, 0.20f, 1f));
        StretchFull(fill.GetComponent<RectTransform>());

        GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
        RectTransform haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero;
        haRt.anchorMax = Vector2.one;
        haRt.offsetMin = new Vector2(8f, 0f);
        haRt.offsetMax = new Vector2(-8f, 0f);

        GameObject handle = CreatePanel("Handle", handleArea.transform,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(20f, 28f), new Color(0.96f, 0.84f, 0.54f, 1f));

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.fillRect = fill.GetComponent<RectTransform>();
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = minVal;
        slider.maxValue = maxVal;
        slider.value = initialVal;

        return slider;
    }

    // -------------------------------------------------------------------------
    // 6. Strict Validation Pass
    // -------------------------------------------------------------------------
    public static void ValidateAll()
    {
        Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        // 1. Missing script check
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (missing > 0)
                    throw new Exception($"[Validation] Missing script on {t.name} ({missing})");
            }
        }

        // 2. Single Directional Light check
        int dirLightCount = 0;
        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>())
        {
            if (l.type == LightType.Directional && l.enabled && l.gameObject.activeInHierarchy)
                dirLightCount++;
        }
        if (dirLightCount != 1)
            throw new Exception($"[Validation] Expected 1 active Directional Light, found {dirLightCount}");

        // 3. Camera culling mask check
        Camera mainCam = Camera.main;
        if (mainCam == null) throw new Exception("[Validation] Main Camera missing!");
        if ((mainCam.cullingMask & (1 << LayerMinimapOnly)) != 0)
            throw new Exception("[Validation] Main Camera culling mask still renders MinimapOnly layer!");
        if ((mainCam.cullingMask & (1 << LayerPlayerBody)) != 0)
            throw new Exception("[Validation] Main Camera culling mask still renders PlayerBody layer!");

        // 4. HorizontalBullet prefab orientation & zero collider check
        GameObject hb = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/HorizontalBullet.prefab");
        if (hb == null) throw new Exception("[Validation] HorizontalBullet.prefab missing!");
        if (hb.GetComponentsInChildren<Collider>(true).Length > 0)
            throw new Exception("[Validation] HorizontalBullet.prefab should not contain colliders!");
        GameObject hbInst = (GameObject)PrefabUtility.InstantiatePrefab(hb);
        hbInst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        MeshRenderer hbRenderer = hbInst.GetComponentInChildren<MeshRenderer>();
        if (hbRenderer != null)
        {
            Vector3 worldSize = hbRenderer.bounds.size;
            Debug.Log($"[Validation] HorizontalBullet world bounds size: {worldSize}");
            if (worldSize.z < worldSize.x || worldSize.z < worldSize.y)
            {
                UnityEngine.Object.DestroyImmediate(hbInst);
                throw new Exception($"[Validation] HorizontalBullet bounds not longest along +Z: {worldSize}");
            }
        }
        UnityEngine.Object.DestroyImmediate(hbInst);

        // 5. Critical reference checks
        GameManager gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
        if (gm == null || gm.timerManager == null || gm.uiManager == null || gm.playerController == null ||
            gm.mouseLook == null || gm.weaponController == null || gm.playerHealth == null ||
            gm.playerSpawnPoint == null || gm.targetSpawnPoints == null || gm.targetSpawnPoints.Length < 10 ||
            gm.targets == null || gm.targets.Length < 4 || gm.ammoPickups == null || gm.ammoPickups.Length < 3)
            throw new Exception("[Validation] GameManager missing critical serialized references!");

        WeaponController wc = gm.weaponController;
        if (wc.fpsCamera == null || wc.firePoint == null || wc.horizontalBulletPrefab == null ||
            wc.magazineTransform == null || wc.muzzleFlashObject == null || wc.muzzleLight == null ||
            wc.weaponAnimator == null || wc.weaponAnimator.runtimeAnimatorController == null ||
            wc.rifleRoot == null || wc.revolverRoot == null || wc.revolverAnimator == null ||
            wc.revolverAnimator.runtimeAnimatorController == null || wc.revolverFirePoint == null ||
            wc.knifeRoot == null || wc.knifeAnimator == null ||
            wc.knifeAnimator.runtimeAnimatorController == null ||
            wc.characterAnimator == null || gm.playerController.characterAnimator == null ||
            gm.playerController.cameraTransform == null || gm.playerController.fpsCamera == null ||
            gm.playerController.weaponController == null)
            throw new Exception("[Validation] WeaponController or PlayerController missing critical references or Animators!");

        // Validate Humanoid retargeting on Low Poly Soldier & UAL1_Standard
        foreach (string fbxPath in new[] { SoldierModelPath, SoldierIdlePath, SoldierRunPath, SoldierShootPath, UalStandardPath })
        {
            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null || mi.animationType != ModelImporterAnimationType.Human)
                throw new Exception($"[Validation] {fbxPath} is not set to Humanoid (animationType: 3)!");
        }

        Animator charAnim = gm.playerController.characterAnimator;
        if (charAnim.avatar == null || !charAnim.avatar.isValid || !charAnim.avatar.isHuman ||
            charAnim.runtimeAnimatorController == null)
            throw new Exception("[Validation] PlayerModel Animator missing valid Humanoid Avatar or PlayerSoldier_Animator!");

        foreach (AnimationClip clip in charAnim.runtimeAnimatorController.animationClips)
        {
            if (!clip.isHumanMotion)
                throw new Exception($"[Validation] AnimationClip '{clip.name}' is not Humanoid motion!");
        }

        GameObject akBody = GameObject.Find("AK47_Body");
        if (akBody == null)
            throw new Exception("[Validation] AK47_Body missing from player weapon hierarchy!");
        MeshRenderer akRenderer = akBody.GetComponent<MeshRenderer>();
        if (akRenderer == null || akRenderer.sharedMaterial == null ||
            akRenderer.sharedMaterial.GetTexture("_BaseMap") == null)
            throw new Exception("[Validation] AK47_Body material or texture missing!");

        WeaponMaterialPolish wp = UnityEngine.Object.FindAnyObjectByType<WeaponMaterialPolish>();
        if (wp == null || wp.targetRenderers == null || wp.targetRenderers.Length == 0)
            throw new Exception("[Validation] WeaponMaterialPolish missing on weapon hierarchy!");

        GameObject visualsRig = GameObject.Find("VisualsRig");
        if (visualsRig == null || visualsRig.GetComponent<StylizedLightingRig>() == null ||
            visualsRig.GetComponent<StylizedPostProcessController>() == null ||
            visualsRig.GetComponent<HeightBasedPlasterVariation>() == null)
            throw new Exception("[Validation] VisualsRig or stylized visual components missing in ShootingGame scene!");

        GameObject fpsArms = GameObject.Find("FPSArms");
        GameObject fpsLeft = GameObject.Find("FPS_LeftArm");
        GameObject fpsRight = GameObject.Find("FPS_RightArm");
        if (fpsArms == null || fpsLeft == null || fpsRight == null ||
            fpsLeft.layer != LayerDefault || fpsRight.layer != LayerDefault)
            throw new Exception("[Validation] FPSArms missing or not on Default layer!");

        if (wc.weaponAnimator.runtimeAnimatorController.animationClips.Length < 4)
            throw new Exception("[Validation] AK47_Animator missing Idle/Run/Shoot/Reload clips!");

        if (wc.revolverAnimator.runtimeAnimatorController.animationClips.Length < 6)
            throw new Exception("[Validation] Revolver_Animator missing Equip/Idle/Run/Shoot/Reload/Inspect clips!");

        if (wc.knifeAnimator.runtimeAnimatorController.animationClips.Length < 7)
            throw new Exception("[Validation] Knife_Animator missing Equip/Idle/Run/Slash1/Slash2/HeavyStab/Inspect clips!");

        AnimationClip akReloadClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimationsDir}/AK47_Reload.anim");
        bool hasLeftArmCurve = false, hasMagCurve = false;
        foreach (var binding in AnimationUtility.GetCurveBindings(akReloadClip))
        {
            if (binding.path.Contains("FPS_LeftArm")) hasLeftArmCurve = true;
            if (binding.path.Contains("Ak47_Magazine")) hasMagCurve = true;
        }
        if (!hasLeftArmCurve || !hasMagCurve)
            throw new Exception($"[Validation] AK47_Reload.anim missing curves: leftArm={hasLeftArmCurve}, mag={hasMagCurve}");

        AnimationClip revReloadClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{AnimationsDir}/Revolver_Reload.anim");
        bool hasRevBsCurve = false;
        foreach (var binding in AnimationUtility.GetCurveBindings(revReloadClip))
        {
            if (binding.propertyName == "blendShape.Reload") hasRevBsCurve = true;
        }
        if (!hasRevBsCurve)
            throw new Exception("[Validation] Revolver_Reload.anim missing blendShape.Reload curve!");

        UIManager ui = gm.uiManager;
        if (ui.timerText == null || ui.hitsText == null || ui.healthSlider == null ||
            ui.ammoCurrentText == null || ui.ammoReserveText == null || ui.resultsPanel == null ||
            ui.playAgainButton == null || ui.resultsMainMenuButton == null ||
            ui.resultsChangeModeButton == null || ui.pauseChangeModeButton == null ||
            ui.modeSelectPanel == null || ui.progressionModeButton == null || ui.freeplayModeButton == null ||
            ui.stageBannerPanel == null || ui.stanceBadgeRoot == null ||
            ui.weaponSlotBackgrounds == null || ui.weaponSlotBackgrounds.Length < 3 ||
            ui.weaponSlotLabels == null || ui.weaponSlotLabels.Length < 3 ||
            ui.pauseMainMenuButton == null || ui.pauseCard == null ||
            ui.pauseDifficultyButton == null || ui.pauseSettingsButton == null ||
            ui.inGameSettingsPanel == null || ui.inGameDifficultyPanel == null ||
            ui.diffCycleButton == null || ui.ammoModeButton == null ||
            ui.lifeModeButton == null || ui.timeModeButton == null ||
            ui.enemyQuotaButton == null || ui.computedTimerPreviewText == null ||
            ui.inGameMainVolumeSlider == null || ui.inGameSoundVolumeSlider == null ||
            ui.inGameSfxVolumeSlider == null || ui.inGameSensitivitySlider == null ||
            ui.hitMarkerGroup == null)
            throw new Exception("[Validation] UIManager missing critical UI references!");

        AudioManager am = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
        if (am == null || am.gunshotClip == null || am.gunshotClips == null || am.gunshotClips.Length < 3 ||
            am.reloadMagOutClip == null || am.reloadMagDrawClip == null ||
            am.reloadMagInClip == null || am.reloadChargeClip == null ||
            am.pistolShotClips == null || am.pistolShotClips.Length < 3 ||
            am.pistolEquipClips == null || am.pistolEquipClips.Length < 1 ||
            am.pistolReloadMagOutClip == null || am.knifeEquipClip == null ||
            am.knifeSlashClips == null || am.knifeSlashClips.Length < 2 ||
            am.knifeHeavyClip == null || am.slideClip == null ||
            am.enemyShotClips == null || am.enemyShotClips.Length < 3 ||
            am.enemySpawnClip == null || am.shieldBreakClip == null ||
            am.countdown10sClip == null || am.uiHoverClip == null || am.uiClickClip == null ||
            am.headshotClip == null || am.victoryClip == null || am.defeatClip == null)
            throw new Exception("[Validation] AudioManager missing FreeWeaponSFX_v1.1, knife, slide, or generated audio clips!");

        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/TacticalEnemyTarget.prefab");
        Target enemyTargetComp = enemyPrefab != null ? enemyPrefab.GetComponent<Target>() : null;
        if (enemyTargetComp == null || enemyTargetComp.shieldVisual == null || enemyTargetComp.shieldController == null)
            throw new Exception("[Validation] TacticalEnemyTarget.prefab missing shieldVisual or EnemyShieldVisual!");

        Renderer shieldPrefabRend = enemyTargetComp.shieldVisual.GetComponent<Renderer>();
        TargetHitbox shieldPrefabHb = enemyTargetComp.shieldVisual.GetComponent<TargetHitbox>();
        if (shieldPrefabRend == null || shieldPrefabRend.sharedMaterial == null ||
            shieldPrefabRend.sharedMaterial.shader.name != "Custom/StylizedEnemyShield" ||
            shieldPrefabHb == null || !shieldPrefabHb.isShield)
            throw new Exception("[Validation] Enemy shield missing Custom/StylizedEnemyShield shader or shield TargetHitbox!");

        PlayerFootstepAudio playerFootsteps = gm.playerController.GetComponent<PlayerFootstepAudio>();
        if (playerFootsteps == null || playerFootsteps.footstepClips == null || playerFootsteps.footstepClips.Length < 3)
            throw new Exception("[Validation] PlayerFootstepAudio missing or fewer than 3 footstep clips wired!");

        GameObject wallBricksRoot = GameObject.Find("Environment_WallBricks");
        if (wallBricksRoot == null || wallBricksRoot.transform.childCount < 12)
            throw new Exception("[Validation] Environment_WallBricks missing or has too few decorative brick clusters!");

        TMP_FontAsset westernFont = LoadWesternFont();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TextMeshProUGUI tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp.font != westernFont)
                    throw new Exception($"[Validation] ShootingGame TMP text '{tmp.name}' is not using BouWeste SDF!");
            }
        }

        // 6. Build Settings check (do NOT open StartScreen.unity during validation so user customizations stay untouched)
        if (EditorBuildSettings.scenes.Length < 2 || !EditorBuildSettings.scenes[0].enabled ||
            EditorBuildSettings.scenes[0].path != StartScreenScenePath ||
            !EditorBuildSettings.scenes[1].enabled ||
            EditorBuildSettings.scenes[1].path != TargetScenePath)
            throw new Exception("[Validation] EditorBuildSettings must have StartScreen at 0 and ShootingGame at 1!");

        if (!File.Exists(StartScreenScenePath))
            throw new Exception($"[Validation] Missing {StartScreenScenePath}!");

        Debug.Log("[CrosshairClashBuilder] ALL VALIDATION CHECKS PASSED!");
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }

    private static AudioClip LoadAudioRequired(string path)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null)
            throw new Exception($"[CrosshairClashBuilder] Missing AudioClip at {path}");
        return clip;
    }

    private static void BuildFirstPersonArms(Transform animRoot, Dictionary<string, Material> mats, out Transform leftArmTransform)
    {
        GameObject armsRoot = new GameObject("FPSArms");
        armsRoot.transform.SetParent(animRoot, false);

        // Left arm gripping the AK-47 wooden handguard (visible Valorant-style forearm + gloved hand + thumb)
        GameObject leftArm = new GameObject("FPS_LeftArm");
        leftArm.transform.SetParent(armsRoot.transform, false);
        leftArm.transform.localPosition = new Vector3(-0.025f, 0.005f, 0.16f);
        leftArm.transform.localRotation = Quaternion.identity;
        leftArmTransform = leftArm.transform;

        CreatePrimitivePart("LeftPalm", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.005f, -0.008f, 0f), new Vector3(0.065f, 0.042f, 0.085f), Vector3.zero, mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftFingers", PrimitiveType.Cube, leftArm.transform,
            new Vector3(0.032f, 0.018f, 0f), new Vector3(0.028f, 0.046f, 0.078f), new Vector3(0f, 0f, 18f), mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftThumb", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.022f, 0.034f, 0.015f), new Vector3(0.022f, 0.022f, 0.055f), new Vector3(-12f, 18f, 0f), mats["FpsSkin"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftWristCuff", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.035f, -0.035f, -0.065f), new Vector3(0.072f, 0.062f, 0.045f), new Vector3(-22f, 24f, 0f), mats["FpsCuff"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftForearm", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.11f, -0.105f, -0.20f), new Vector3(0.088f, 0.082f, 0.30f), new Vector3(-22f, 24f, 0f), mats["FpsSleeve"])
            .shadowCastingMode = ShadowCastingMode.Off;

        // Right arm gripping the AK-47 pistol grip
        GameObject rightArm = new GameObject("FPS_RightArm");
        rightArm.transform.SetParent(armsRoot.transform, false);
        rightArm.transform.localPosition = new Vector3(0.015f, -0.055f, -0.135f);
        rightArm.transform.localRotation = Quaternion.identity;

        CreatePrimitivePart("RightPalm", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.008f, 0f, 0f), new Vector3(0.062f, 0.068f, 0.075f), new Vector3(18f, 0f, 0f), mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightTriggerFinger", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.026f, 0.036f, 0.048f), new Vector3(0.018f, 0.018f, 0.052f), new Vector3(0f, -10f, 0f), mats["FpsSkin"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightWristCuff", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.028f, -0.025f, -0.06f), new Vector3(0.070f, 0.064f, 0.045f), new Vector3(-16f, -20f, 0f), mats["FpsCuff"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightForearm", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.08f, -0.07f, -0.19f), new Vector3(0.088f, 0.084f, 0.28f), new Vector3(-16f, -20f, 0f), mats["FpsSleeve"])
            .shadowCastingMode = ShadowCastingMode.Off;
    }

    private static AnimatorController BuildAk47AnimationsAndController(
        string magAnimPath, Vector3 magRestPos, Vector3 magRestEuler,
        string leftArmAnimPath, Vector3 leftArmRestPos, Vector3 leftArmRestEuler)
    {
        if (!Directory.Exists(AnimationsDir))
            Directory.CreateDirectory(AnimationsDir);

        // 1. Idle Clip (2.4s gentle breathing loop)
        AnimationClip idleClip = CreateMemoryClip(true);
        SetTransformCurve(idleClip, "", "m_LocalPosition.x", AnimationCurve.Constant(0f, 2.4f, 0f));
        SetTransformCurve(idleClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(1.2f, 0.004f), new Keyframe(2.4f, 0f)));
        SetTransformCurve(idleClip, "", "m_LocalPosition.z", AnimationCurve.Constant(0f, 2.4f, 0f));
        SetTransformCurve(idleClip, "", "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, 2.4f, 0f));
        SetTransformCurve(idleClip, "", "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 2.4f, 0f));
        SetTransformCurve(idleClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(1.2f, 0.45f), new Keyframe(2.4f, 0f)));
        idleClip = SaveClipAsset(idleClip, $"{AnimationsDir}/AK47_Idle.anim");

        // 2. Run Clip (0.64s tactical carry sway loop)
        AnimationClip runClip = CreateMemoryClip(true);
        SetTransformCurve(runClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.16f, -0.014f), new Keyframe(0.32f, 0f), new Keyframe(0.48f, 0.014f), new Keyframe(0.64f, 0f)));
        SetTransformCurve(runClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.16f, -0.014f), new Keyframe(0.32f, 0.004f), new Keyframe(0.48f, -0.014f), new Keyframe(0.64f, 0f)));
        SetTransformCurve(runClip, "", "m_LocalPosition.z", AnimationCurve.Constant(0f, 0.64f, 0f));
        SetTransformCurve(runClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 2f), new Keyframe(0.16f, 4.5f), new Keyframe(0.32f, 2f), new Keyframe(0.48f, 4.5f), new Keyframe(0.64f, 2f)));
        SetTransformCurve(runClip, "", "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.16f, -2.5f), new Keyframe(0.32f, 0f), new Keyframe(0.48f, 2.5f), new Keyframe(0.64f, 0f)));
        SetTransformCurve(runClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 4f), new Keyframe(0.16f, 8.5f), new Keyframe(0.32f, 4f), new Keyframe(0.48f, 8.5f), new Keyframe(0.64f, 4f)));
        runClip = SaveClipAsset(runClip, $"{AnimationsDir}/AK47_Run.anim");

        // 3. Shoot Clip (0.13s snappy AK-47 kickback & muzzle rise; both FPS hands follow locked to gun)
        AnimationClip shootClip = CreateMemoryClip(false);
        SetTransformCurve(shootClip, "", "m_LocalPosition.x", AnimationCurve.Constant(0f, 0.13f, 0f));
        SetTransformCurve(shootClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.025f, 0.012f), new Keyframe(0.13f, 0f)));
        SetTransformCurve(shootClip, "", "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.025f, -0.055f), new Keyframe(0.13f, 0f)));
        SetTransformCurve(shootClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.025f, -6.5f), new Keyframe(0.13f, 0f)));
        SetTransformCurve(shootClip, "", "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 0.13f, 0f));
        SetTransformCurve(shootClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.03f, -2.0f), new Keyframe(0.13f, 0f)));
        shootClip = SaveClipAsset(shootClip, $"{AnimationsDir}/AK47_Shoot.anim");

        // 4. Reload Clip (1.85s 4-stage AK-47 magOut -> magDraw -> magIn -> chargeBolt -> settle)
        AnimationClip reloadClip = CreateMemoryClip(false);
        SetTransformCurve(reloadClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.28f, -0.03f), new Keyframe(1.15f, -0.03f), new Keyframe(1.45f, -0.01f), new Keyframe(1.85f, 0f)));
        SetTransformCurve(reloadClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.28f, -0.05f), new Keyframe(1.08f, -0.05f), new Keyframe(1.22f, -0.028f), new Keyframe(1.42f, -0.04f), new Keyframe(1.85f, 0f)));
        SetTransformCurve(reloadClip, "", "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.28f, -0.02f), new Keyframe(1.30f, -0.02f), new Keyframe(1.50f, -0.062f), new Keyframe(1.66f, -0.015f), new Keyframe(1.85f, 0f)));
        SetTransformCurve(reloadClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.28f, 14f), new Keyframe(1.08f, 14f), new Keyframe(1.22f, 9f), new Keyframe(1.50f, -5f), new Keyframe(1.85f, 0f)));
        SetTransformCurve(reloadClip, "", "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.28f, 10f), new Keyframe(1.30f, 8f), new Keyframe(1.85f, 0f)));
        SetTransformCurve(reloadClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.28f, 24f), new Keyframe(1.25f, 22f), new Keyframe(1.48f, -12f), new Keyframe(1.85f, 0f)));

        // Animate Ak47_Magazine rock-out, drop below frame, and rock-back-in
        SetTransformCurve(reloadClip, magAnimPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, magRestPos.x), new Keyframe(0.20f, magRestPos.x - 0.03f), new Keyframe(0.50f, magRestPos.x - 0.05f),
            new Keyframe(0.95f, magRestPos.x - 0.04f), new Keyframe(1.24f, magRestPos.x), new Keyframe(1.85f, magRestPos.x)));
        SetTransformCurve(reloadClip, magAnimPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, magRestPos.y), new Keyframe(0.18f, magRestPos.y - 0.03f), new Keyframe(0.48f, magRestPos.y - 0.28f),
            new Keyframe(0.95f, magRestPos.y - 0.28f), new Keyframe(1.24f, magRestPos.y), new Keyframe(1.85f, magRestPos.y)));
        SetTransformCurve(reloadClip, magAnimPath, "m_LocalPosition.z", AnimationCurve.Constant(0f, 1.85f, magRestPos.z));
        SetTransformCurve(reloadClip, magAnimPath, "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, 1.85f, magRestEuler.x));
        SetTransformCurve(reloadClip, magAnimPath, "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 1.85f, magRestEuler.y));
        SetTransformCurve(reloadClip, magAnimPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, magRestEuler.z), new Keyframe(0.24f, magRestEuler.z - 22f), new Keyframe(0.95f, magRestEuler.z - 22f),
            new Keyframe(1.24f, magRestEuler.z), new Keyframe(1.85f, magRestEuler.z)));

        // Animate FPS_LeftArm releasing handguard -> grabbing mag -> pulling out -> inserting new mag -> racking charging handle -> returning
        SetTransformCurve(reloadClip, leftArmAnimPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, leftArmRestPos.x), new Keyframe(0.18f, -0.015f), new Keyframe(0.48f, -0.045f),
            new Keyframe(0.95f, -0.045f), new Keyframe(1.24f, -0.015f), new Keyframe(1.42f, 0.040f),
            new Keyframe(1.54f, 0.040f), new Keyframe(1.85f, leftArmRestPos.x)));
        SetTransformCurve(reloadClip, leftArmAnimPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, leftArmRestPos.y), new Keyframe(0.18f, -0.075f), new Keyframe(0.48f, -0.320f),
            new Keyframe(0.95f, -0.320f), new Keyframe(1.24f, -0.075f), new Keyframe(1.42f, 0.085f),
            new Keyframe(1.54f, 0.085f), new Keyframe(1.85f, leftArmRestPos.y)));
        SetTransformCurve(reloadClip, leftArmAnimPath, "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, leftArmRestPos.z), new Keyframe(0.18f, 0.020f), new Keyframe(0.48f, 0.000f),
            new Keyframe(0.95f, 0.000f), new Keyframe(1.24f, 0.020f), new Keyframe(1.42f, 0.045f),
            new Keyframe(1.54f, -0.045f), new Keyframe(1.85f, leftArmRestPos.z)));
        SetTransformCurve(reloadClip, leftArmAnimPath, "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, leftArmRestEuler.x), new Keyframe(0.18f, 12f), new Keyframe(0.95f, 18f),
            new Keyframe(1.24f, 10f), new Keyframe(1.48f, -8f), new Keyframe(1.85f, leftArmRestEuler.x)));
        SetTransformCurve(reloadClip, leftArmAnimPath, "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 1.85f, leftArmRestEuler.y));
        SetTransformCurve(reloadClip, leftArmAnimPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, leftArmRestEuler.z), new Keyframe(0.18f, -15f), new Keyframe(1.24f, -10f),
            new Keyframe(1.48f, 20f), new Keyframe(1.85f, leftArmRestEuler.z)));
        reloadClip = SaveClipAsset(reloadClip, $"{AnimationsDir}/AK47_Reload.anim");

        // 5. Inspect Clip (2.20s Valorant-style two-sided AK-47 / Vandal showcase)
        AnimationClip inspectClip = BuildAk47InspectClip();

        // 6. Animator Controller with Idle / Run / Shoot / Reload / Inspect states
        string controllerPath = $"{AnimationsDir}/AK47_Animator.controller";
        if (File.Exists(controllerPath))
            AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState("Run");
        runState.motion = runClip;

        AnimatorStateTransition idleToRun = idleState.AddTransition(runState);
        idleToRun.hasExitTime = false;
        idleToRun.duration = 0.1f;
        idleToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

        AnimatorStateTransition runToIdle = runState.AddTransition(idleState);
        runToIdle.hasExitTime = false;
        runToIdle.duration = 0.1f;
        runToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

        AnimatorState shootState = sm.AddState("Shoot");
        shootState.motion = shootClip;
        AnimatorStateTransition shootToIdle = shootState.AddTransition(idleState);
        shootToIdle.hasExitTime = true;
        shootToIdle.exitTime = 0.95f;
        shootToIdle.duration = 0.04f;

        AnimatorState reloadState = sm.AddState("Reload");
        reloadState.motion = reloadClip;
        AnimatorStateTransition reloadToIdle = reloadState.AddTransition(idleState);
        reloadToIdle.hasExitTime = true;
        reloadToIdle.exitTime = 0.98f;
        reloadToIdle.duration = 0.05f;

        AnimatorState inspectState = sm.AddState("Inspect");
        inspectState.motion = inspectClip;
        AnimatorStateTransition inspectToIdle = inspectState.AddTransition(idleState);
        inspectToIdle.hasExitTime = true;
        inspectToIdle.exitTime = 0.98f;
        inspectToIdle.duration = 0.10f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimationClip BuildAk47InspectClip()
    {
        if (!Directory.Exists(AnimationsDir))
            Directory.CreateDirectory(AnimationsDir);

        AnimationClip inspectClip = CreateMemoryClip(false);
        SetTransformCurve(inspectClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, -0.048f), new Keyframe(0.92f, -0.052f),
            new Keyframe(1.50f, -0.022f), new Keyframe(1.82f, -0.018f), new Keyframe(2.20f, 0f)));
        SetTransformCurve(inspectClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, 0.030f), new Keyframe(0.92f, 0.034f),
            new Keyframe(1.50f, 0.026f), new Keyframe(1.82f, 0.024f), new Keyframe(2.20f, 0f)));
        SetTransformCurve(inspectClip, "", "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, -0.020f), new Keyframe(0.92f, -0.015f),
            new Keyframe(1.50f, -0.010f), new Keyframe(1.82f, -0.012f), new Keyframe(2.20f, 0f)));
        SetTransformCurve(inspectClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, -10f), new Keyframe(0.92f, -7f),
            new Keyframe(1.50f, 7f), new Keyframe(1.82f, 9f), new Keyframe(2.20f, 0f)));
        SetTransformCurve(inspectClip, "", "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, -38f), new Keyframe(0.92f, -44f),
            new Keyframe(1.50f, 28f), new Keyframe(1.82f, 32f), new Keyframe(2.20f, 0f)));
        SetTransformCurve(inspectClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, 22f), new Keyframe(0.92f, 27f),
            new Keyframe(1.50f, -28f), new Keyframe(1.82f, -24f), new Keyframe(2.20f, 0f)));

        return SaveClipAsset(inspectClip, $"{AnimationsDir}/AK47_Inspect.anim");
    }

    [MenuItem("Crosshair Clash/Update Rifle Inspect Animation Only")]
    public static void AddOrUpdateAk47InspectAnimation()
    {
        AnimationClip inspectClip = BuildAk47InspectClip();
        string controllerPath = $"{AnimationsDir}/AK47_Animator.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null)
            throw new Exception($"[CrosshairClashBuilder] Missing {controllerPath}!");

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = null;
        AnimatorState inspectState = null;

        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state.name == "Idle") idleState = child.state;
            else if (child.state.name == "Inspect") inspectState = child.state;
        }

        if (inspectState == null)
        {
            inspectState = sm.AddState("Inspect");
            if (idleState != null)
            {
                AnimatorStateTransition toIdle = inspectState.AddTransition(idleState);
                toIdle.hasExitTime = true;
                toIdle.exitTime = 0.98f;
                toIdle.duration = 0.10f;
            }
        }
        inspectState.motion = inspectClip;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[CrosshairClashBuilder] Updated AK47_Inspect.anim and AK47_Animator.controller cleanly (scenes untouched).");
    }

    private static void BuildRevolverRig(Transform weaponPivot, Dictionary<string, Material> mats, WeaponController weaponCtrl)
    {
        GameObject revAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Dead West - Animated Western Weapons/Models/Revovler.fbx");
        if (revAsset == null)
            throw new Exception("[CrosshairClashBuilder] Missing Assets/Dead West - Animated Western Weapons/Models/Revovler.fbx!");

        GameObject revAnimRoot = new GameObject("RevolverAnimRoot");
        revAnimRoot.transform.SetParent(weaponPivot, false);
        revAnimRoot.transform.localPosition = new Vector3(-0.01f, 0.015f, -0.02f);
        revAnimRoot.transform.localRotation = Quaternion.identity;
        revAnimRoot.transform.localScale = Vector3.one;

        GameObject revModelWrap = new GameObject("RevolverModelWrap");
        revModelWrap.transform.SetParent(revAnimRoot.transform, false);
        revModelWrap.transform.localPosition = new Vector3(0.015f, 0.01f, 0.055f);
        revModelWrap.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // -X barrel rotated +90Y to point +Z forward
        revModelWrap.transform.localScale = Vector3.one * 0.62f;

        GameObject revolver = (GameObject)PrefabUtility.InstantiatePrefab(revAsset);
        revolver.name = "Revovler";
        revolver.transform.SetParent(revModelWrap.transform, false);
        revolver.transform.localPosition = Vector3.zero;
        revolver.transform.localRotation = Quaternion.identity;
        revolver.transform.localScale = Vector3.one;

        foreach (Renderer r in revolver.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.Off;

        SkinnedMeshRenderer revSmr = revolver.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Vector3 barrelLocalPos = new Vector3(-0.39f, 0.045f, 0.02f);
        if (revSmr != null && revSmr.sharedMesh != null)
        {
            Bounds b = revSmr.sharedMesh.bounds;
            barrelLocalPos = new Vector3(b.min.x - 0.02f, b.max.y - 0.04f, b.center.z + 0.015f);
        }

        GameObject firePointObj = new GameObject("RevolverFirePoint");
        firePointObj.transform.SetParent(revModelWrap.transform, false);
        firePointObj.transform.localPosition = barrelLocalPos;
        firePointObj.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

        GameObject flashObj = new GameObject("RevolverMuzzleFlash");
        flashObj.transform.SetParent(firePointObj.transform, false);
        flashObj.transform.localPosition = Vector3.zero;
        CreatePrimitivePart("RevFlashH", PrimitiveType.Cube, flashObj.transform, Vector3.zero, new Vector3(0.14f, 0.032f, 0.032f), Vector3.zero, mats["MuzzleFlash"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RevFlashV", PrimitiveType.Cube, flashObj.transform, Vector3.zero, new Vector3(0.032f, 0.14f, 0.032f), Vector3.zero, mats["MuzzleFlash"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RevFlashCore", PrimitiveType.Sphere, flashObj.transform, new Vector3(0f, 0f, 0.03f), new Vector3(0.065f, 0.065f, 0.12f), Vector3.zero, mats["MuzzleFlash"])
            .shadowCastingMode = ShadowCastingMode.Off;
        flashObj.SetActive(false);

        Light muzzleLight = firePointObj.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.color = new Color(1f, 0.80f, 0.36f);
        muzzleLight.range = 4.0f;
        muzzleLight.intensity = 2.6f;
        muzzleLight.enabled = false;

        ParticleSystem muzzlePs = firePointObj.AddComponent<ParticleSystem>();
        muzzlePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var mainPs = muzzlePs.main;
        mainPs.playOnAwake = false;
        mainPs.loop = false;
        mainPs.duration = 0.09f;
        mainPs.startLifetime = 0.07f;
        mainPs.startSpeed = 6.5f;
        mainPs.startSize = 0.04f;
        mainPs.startColor = new Color(1f, 0.82f, 0.30f, 1f);
        var emitPs = muzzlePs.emission;
        emitPs.rateOverTime = 0f;
        emitPs.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });
        var shapePs = muzzlePs.shape;
        shapePs.shapeType = ParticleSystemShapeType.Cone;
        shapePs.angle = 18f;
        shapePs.radius = 0.015f;
        firePointObj.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats["Tracer"];

        BuildRevolverFirstPersonArms(revAnimRoot.transform, mats, out Transform leftArmT);

        string wrapAnimPath = AnimationUtility.CalculateTransformPath(revModelWrap.transform, revAnimRoot.transform);
        string leftArmAnimPath = AnimationUtility.CalculateTransformPath(leftArmT, revAnimRoot.transform);
        string smrAnimPath = revSmr != null ? AnimationUtility.CalculateTransformPath(revSmr.transform, revAnimRoot.transform) : "";

        AnimatorController revController = BuildRevolverAnimationsAndController(
            wrapAnimPath, revModelWrap.transform.localPosition, revModelWrap.transform.localEulerAngles,
            leftArmAnimPath, leftArmT.localPosition, leftArmT.localEulerAngles,
            smrAnimPath);

        Animator revAnimator = revAnimRoot.AddComponent<Animator>();
        revAnimator.runtimeAnimatorController = revController;
        revAnimator.applyRootMotion = false;
        revAnimator.updateMode = AnimatorUpdateMode.Normal;

        weaponCtrl.revolverRoot = revAnimRoot;
        weaponCtrl.revolverAnimator = revAnimator;
        weaponCtrl.revolverFirePoint = firePointObj.transform;
        weaponCtrl.revolverMuzzleFlash = flashObj;
        weaponCtrl.revolverMuzzleLight = muzzleLight;
        weaponCtrl.revolverMuzzleParticles = muzzlePs;

        revAnimRoot.SetActive(false);
    }

    private static void BuildRevolverFirstPersonArms(Transform revAnimRoot, Dictionary<string, Material> mats, out Transform leftArmTransform)
    {
        GameObject armsRoot = new GameObject("RevolverFPSArms");
        armsRoot.transform.SetParent(revAnimRoot, false);

        // Right arm firmly gripping the Western revolver grip
        GameObject rightArm = new GameObject("Rev_RightArm");
        rightArm.transform.SetParent(armsRoot.transform, false);
        rightArm.transform.localPosition = new Vector3(0.018f, -0.055f, -0.075f);
        rightArm.transform.localRotation = Quaternion.identity;

        CreatePrimitivePart("RightPalm", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.005f, 0f, 0f), new Vector3(0.056f, 0.064f, 0.068f), new Vector3(16f, 0f, 0f), mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightTriggerFinger", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.022f, 0.032f, 0.044f), new Vector3(0.016f, 0.016f, 0.046f), new Vector3(0f, -10f, 0f), mats["FpsSkin"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightWristCuff", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.024f, -0.025f, -0.055f), new Vector3(0.064f, 0.060f, 0.042f), new Vector3(-16f, -18f, 0f), mats["FpsCuff"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightForearm", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.072f, -0.065f, -0.18f), new Vector3(0.082f, 0.078f, 0.26f), new Vector3(-16f, -18f, 0f), mats["FpsSleeve"])
            .shadowCastingMode = ShadowCastingMode.Off;

        // Left arm cupping underneath the grip / frame in classic Valorant Sheriff pose
        GameObject leftArm = new GameObject("Rev_LeftArm");
        leftArm.transform.SetParent(armsRoot.transform, false);
        leftArm.transform.localPosition = new Vector3(-0.042f, -0.078f, -0.038f);
        leftArm.transform.localRotation = Quaternion.identity;
        leftArmTransform = leftArm.transform;

        CreatePrimitivePart("LeftPalm", PrimitiveType.Cube, leftArm.transform,
            new Vector3(0.020f, 0.006f, 0.012f), new Vector3(0.054f, 0.044f, 0.072f), new Vector3(12f, 18f, 0f), mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftThumb", PrimitiveType.Cube, leftArm.transform,
            new Vector3(0.008f, 0.032f, 0.024f), new Vector3(0.018f, 0.018f, 0.045f), new Vector3(-14f, 22f, 0f), mats["FpsSkin"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftWristCuff", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.026f, -0.028f, -0.048f), new Vector3(0.062f, 0.058f, 0.042f), new Vector3(-18f, 22f, 0f), mats["FpsCuff"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftForearm", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.095f, -0.085f, -0.175f), new Vector3(0.080f, 0.076f, 0.26f), new Vector3(-18f, 22f, 0f), mats["FpsSleeve"])
            .shadowCastingMode = ShadowCastingMode.Off;
    }

    private static AnimatorController BuildRevolverAnimationsAndController(
        string wrapPath, Vector3 wrapRestPos, Vector3 wrapRestEuler,
        string leftArmPath, Vector3 leftArmRestPos, Vector3 leftArmRestEuler,
        string smrPath)
    {
        if (!Directory.Exists(AnimationsDir))
            Directory.CreateDirectory(AnimationsDir);

        // 1. Equip (0.48s): crisp Valorant Sheriff spin draw + settle
        AnimationClip equipClip = CreateMemoryClip(false);
        SetTransformCurve(equipClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0.04f), new Keyframe(0.18f, 0f), new Keyframe(0.48f, 0f)));
        SetTransformCurve(equipClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, -0.14f), new Keyframe(0.22f, 0.018f), new Keyframe(0.48f, 0f)));
        SetTransformCurve(equipClip, "", "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, -0.08f), new Keyframe(0.48f, 0f)));
        SetTransformCurve(equipClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 22f), new Keyframe(0.24f, -6f), new Keyframe(0.48f, 0f)));
        SetTransformCurve(equipClip, "", "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 0.48f, 0f));
        SetTransformCurve(equipClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, -18f), new Keyframe(0.28f, 5f), new Keyframe(0.48f, 0f)));
        SetTransformCurve(equipClip, wrapPath, "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, 0.48f, wrapRestEuler.x));
        SetTransformCurve(equipClip, wrapPath, "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 0.48f, wrapRestEuler.y));
        SetTransformCurve(equipClip, wrapPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, wrapRestEuler.z - 360f), new Keyframe(0.34f, wrapRestEuler.z + 10f), new Keyframe(0.48f, wrapRestEuler.z)));
        equipClip = SaveClipAsset(equipClip, $"{AnimationsDir}/Revolver_Equip.anim");

        // 2. Idle (2.2s loop)
        AnimationClip idleClip = CreateMemoryClip(true);
        SetTransformCurve(idleClip, "", "m_LocalPosition.x", AnimationCurve.Constant(0f, 2.2f, 0f));
        SetTransformCurve(idleClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(1.1f, 0.004f), new Keyframe(2.2f, 0f)));
        SetTransformCurve(idleClip, "", "m_LocalPosition.z", AnimationCurve.Constant(0f, 2.2f, 0f));
        SetTransformCurve(idleClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(1.1f, 0.6f), new Keyframe(2.2f, 0f)));
        idleClip = SaveClipAsset(idleClip, $"{AnimationsDir}/Revolver_Idle.anim");

        // 3. Run (0.58s loop)
        AnimationClip runClip = CreateMemoryClip(true);
        SetTransformCurve(runClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.145f, -0.015f), new Keyframe(0.29f, 0f), new Keyframe(0.435f, 0.015f), new Keyframe(0.58f, 0f)));
        SetTransformCurve(runClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.145f, -0.014f), new Keyframe(0.29f, 0.005f), new Keyframe(0.435f, -0.014f), new Keyframe(0.58f, 0f)));
        SetTransformCurve(runClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 4f), new Keyframe(0.145f, 8f), new Keyframe(0.29f, 4f), new Keyframe(0.435f, 8f), new Keyframe(0.58f, 4f)));
        SetTransformCurve(runClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 6f), new Keyframe(0.145f, 11f), new Keyframe(0.29f, 6f), new Keyframe(0.435f, 11f), new Keyframe(0.58f, 6f)));
        runClip = SaveClipAsset(runClip, $"{AnimationsDir}/Revolver_Run.anim");

        // 4. Shoot (0.30s): heavy Sheriff kick + FBX blendShape.Shoot
        AnimationClip shootClip = CreateMemoryClip(false);
        SetTransformCurve(shootClip, "", "m_LocalPosition.x", AnimationCurve.Constant(0f, 0.30f, 0f));
        SetTransformCurve(shootClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.045f, 0.024f), new Keyframe(0.16f, 0.006f), new Keyframe(0.30f, 0f)));
        SetTransformCurve(shootClip, "", "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.04f, -0.065f), new Keyframe(0.30f, 0f)));
        SetTransformCurve(shootClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.045f, -24f), new Keyframe(0.18f, -4f), new Keyframe(0.30f, 0f)));
        SetTransformCurve(shootClip, "", "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 0.30f, 0f));
        SetTransformCurve(shootClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.05f, -3.5f), new Keyframe(0.30f, 0f)));
        if (!string.IsNullOrEmpty(smrPath))
        {
            AnimationUtility.SetEditorCurve(shootClip,
                EditorCurveBinding.FloatCurve(smrPath, typeof(SkinnedMeshRenderer), "blendShape.Shoot"),
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 100f), new Keyframe(0.28f, 0f)));
        }
        shootClip = SaveClipAsset(shootClip, $"{AnimationsDir}/Revolver_Shoot.anim");

        // 5. Reload (1.65s): tilt open cylinder (blendShape.Reload) + speedloader left hand + snap flick shut
        AnimationClip reloadClip = CreateMemoryClip(false);
        SetTransformCurve(reloadClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, -0.035f), new Keyframe(1.18f, -0.035f), new Keyframe(1.38f, 0.025f), new Keyframe(1.65f, 0f)));
        SetTransformCurve(reloadClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, -0.045f), new Keyframe(1.18f, -0.045f), new Keyframe(1.42f, 0.015f), new Keyframe(1.65f, 0f)));
        SetTransformCurve(reloadClip, "", "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, -0.02f), new Keyframe(1.18f, -0.02f), new Keyframe(1.65f, 0f)));
        SetTransformCurve(reloadClip, "", "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, 16f), new Keyframe(1.18f, 14f), new Keyframe(1.42f, -6f), new Keyframe(1.65f, 0f)));
        SetTransformCurve(reloadClip, "", "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, 12f), new Keyframe(1.18f, 12f), new Keyframe(1.65f, 0f)));
        SetTransformCurve(reloadClip, "", "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, 38f), new Keyframe(1.18f, 38f), new Keyframe(1.38f, -22f), new Keyframe(1.65f, 0f)));

        if (!string.IsNullOrEmpty(smrPath))
        {
            AnimationUtility.SetEditorCurve(reloadClip,
                EditorCurveBinding.FloatCurve(smrPath, typeof(SkinnedMeshRenderer), "blendShape.Reload"),
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.28f, 100f), new Keyframe(1.22f, 100f), new Keyframe(1.44f, 0f), new Keyframe(1.65f, 0f)));
        }

        SetTransformCurve(reloadClip, leftArmPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, leftArmRestPos.x), new Keyframe(0.24f, -0.06f), new Keyframe(0.55f, -0.10f),
            new Keyframe(0.95f, -0.015f), new Keyframe(1.25f, -0.04f), new Keyframe(1.65f, leftArmRestPos.x)));
        SetTransformCurve(reloadClip, leftArmPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, leftArmRestPos.y), new Keyframe(0.24f, -0.03f), new Keyframe(0.55f, -0.18f),
            new Keyframe(0.95f, 0.015f), new Keyframe(1.25f, -0.09f), new Keyframe(1.65f, leftArmRestPos.y)));
        SetTransformCurve(reloadClip, leftArmPath, "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, leftArmRestPos.z), new Keyframe(0.24f, 0.03f), new Keyframe(0.95f, 0.06f),
            new Keyframe(1.25f, 0.01f), new Keyframe(1.65f, leftArmRestPos.z)));
        reloadClip = SaveClipAsset(reloadClip, $"{AnimationsDir}/Revolver_Reload.anim");

        // 6. Inspect (1.75s): Valorant Sheriff spin + showcase
        AnimationClip inspectClip = CreateMemoryClip(false);
        SetTransformCurve(inspectClip, "", "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, -0.06f), new Keyframe(1.25f, -0.06f), new Keyframe(1.75f, 0f)));
        SetTransformCurve(inspectClip, "", "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, 0.025f), new Keyframe(1.25f, 0.025f), new Keyframe(1.75f, 0f)));
        SetTransformCurve(inspectClip, "", "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, -34f), new Keyframe(1.20f, 22f), new Keyframe(1.75f, 0f)));
        SetTransformCurve(inspectClip, wrapPath, "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, 1.75f, wrapRestEuler.x));
        SetTransformCurve(inspectClip, wrapPath, "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 1.75f, wrapRestEuler.y));
        SetTransformCurve(inspectClip, wrapPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, wrapRestEuler.z), new Keyframe(0.45f, wrapRestEuler.z - 360f),
            new Keyframe(1.20f, wrapRestEuler.z - 720f), new Keyframe(1.75f, wrapRestEuler.z - 720f)));
        inspectClip = SaveClipAsset(inspectClip, $"{AnimationsDir}/Revolver_Inspect.anim");

        string controllerPath = $"{AnimationsDir}/Revolver_Animator.controller";
        if (File.Exists(controllerPath))
            AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState("Run");
        runState.motion = runClip;

        AnimatorStateTransition i2r = idleState.AddTransition(runState);
        i2r.hasExitTime = false; i2r.duration = 0.08f; i2r.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        AnimatorStateTransition r2i = runState.AddTransition(idleState);
        r2i.hasExitTime = false; r2i.duration = 0.08f; r2i.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

        foreach (var pair in new[] {
            ("Equip", equipClip, 0.96f, 0.06f),
            ("Shoot", shootClip, 0.94f, 0.05f),
            ("Reload", reloadClip, 0.98f, 0.06f),
            ("Inspect", inspectClip, 0.98f, 0.10f)
        })
        {
            AnimatorState st = sm.AddState(pair.Item1);
            st.motion = pair.Item2;
            AnimatorStateTransition t = st.AddTransition(idleState);
            t.hasExitTime = true; t.exitTime = pair.Item3; t.duration = pair.Item4;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void BuildKnifeRig(Transform weaponPivot, Dictionary<string, Material> mats, WeaponController weaponCtrl)
    {
        GameObject knifeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Dead West - Animated Western Weapons/Models/Knive.fbx");
        if (knifeAsset == null)
            throw new Exception("[CrosshairClashBuilder] Missing Assets/Dead West - Animated Western Weapons/Models/Knive.fbx!");

        GameObject knifeAnimRoot = new GameObject("KnifeAnimRoot");
        knifeAnimRoot.transform.SetParent(weaponPivot, false);
        knifeAnimRoot.transform.localPosition = new Vector3(0.02f, -0.02f, -0.04f);
        knifeAnimRoot.transform.localRotation = Quaternion.identity;
        knifeAnimRoot.transform.localScale = Vector3.one;

        GameObject handPivot = new GameObject("KnifeHandPivot");
        handPivot.transform.SetParent(knifeAnimRoot.transform, false);
        handPivot.transform.localPosition = new Vector3(0.03f, -0.04f, 0.03f);
        handPivot.transform.localRotation = Quaternion.identity;
        handPivot.transform.localScale = Vector3.one;

        GameObject knifeWrap = new GameObject("KnifeModelWrap");
        knifeWrap.transform.SetParent(handPivot.transform, false);
        knifeWrap.transform.localPosition = new Vector3(0.005f, 0.025f, 0.03f);
        knifeWrap.transform.localRotation = Quaternion.Euler(52f, -20f, 16f); // Angled forward/up like Valorant melee
        knifeWrap.transform.localScale = Vector3.one * 0.42f;

        GameObject knife = (GameObject)PrefabUtility.InstantiatePrefab(knifeAsset);
        knife.name = "Knive";
        knife.transform.SetParent(knifeWrap.transform, false);
        knife.transform.localPosition = Vector3.zero;
        knife.transform.localRotation = Quaternion.identity;
        knife.transform.localScale = Vector3.one;

        foreach (Renderer r in knife.GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = ShadowCastingMode.Off;

        BuildKnifeFirstPersonArms(knifeAnimRoot.transform, handPivot.transform, mats, out Transform leftArmT);

        string handPivotPath = AnimationUtility.CalculateTransformPath(handPivot.transform, knifeAnimRoot.transform);
        string knifeWrapPath = AnimationUtility.CalculateTransformPath(knifeWrap.transform, knifeAnimRoot.transform);
        string leftArmPath = AnimationUtility.CalculateTransformPath(leftArmT, knifeAnimRoot.transform);

        AnimatorController knifeController = BuildKnifeAnimationsAndController(
            handPivotPath, handPivot.transform.localPosition, handPivot.transform.localEulerAngles,
            knifeWrapPath, knifeWrap.transform.localPosition, knifeWrap.transform.localEulerAngles,
            leftArmPath, leftArmT.localPosition, leftArmT.localEulerAngles);

        Animator kAnim = knifeAnimRoot.AddComponent<Animator>();
        kAnim.runtimeAnimatorController = knifeController;
        kAnim.applyRootMotion = false;
        kAnim.updateMode = AnimatorUpdateMode.Normal;

        weaponCtrl.knifeRoot = knifeAnimRoot;
        weaponCtrl.knifeAnimator = kAnim;
        knifeAnimRoot.SetActive(false);
    }

    private static void BuildKnifeFirstPersonArms(Transform knifeAnimRoot, Transform handPivot, Dictionary<string, Material> mats, out Transform leftArmTransform)
    {
        // Right arm attached inside handPivot so hand & knife blade swing seamlessly as one piece
        GameObject rightArm = new GameObject("Knife_RightArm");
        rightArm.transform.SetParent(handPivot, false);
        rightArm.transform.localPosition = Vector3.zero;
        rightArm.transform.localRotation = Quaternion.identity;

        CreatePrimitivePart("RightPalm", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.008f, -0.006f, 0.004f), new Vector3(0.056f, 0.064f, 0.072f), new Vector3(44f, -14f, 12f), mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightThumb", PrimitiveType.Cube, rightArm.transform,
            new Vector3(-0.015f, 0.025f, 0.032f), new Vector3(0.020f, 0.020f, 0.048f), new Vector3(26f, -18f, 0f), mats["FpsSkin"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightWristCuff", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.026f, -0.035f, -0.055f), new Vector3(0.066f, 0.060f, 0.044f), new Vector3(-16f, -20f, 0f), mats["FpsCuff"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("RightForearm", PrimitiveType.Cube, rightArm.transform,
            new Vector3(0.078f, -0.085f, -0.185f), new Vector3(0.084f, 0.080f, 0.28f), new Vector3(-16f, -20f, 0f), mats["FpsSleeve"])
            .shadowCastingMode = ShadowCastingMode.Off;

        // Left counterbalance arm in Valorant melee guard stance
        GameObject leftArm = new GameObject("Knife_LeftArm");
        leftArm.transform.SetParent(knifeAnimRoot, false);
        leftArm.transform.localPosition = new Vector3(-0.22f, -0.11f, -0.02f);
        leftArm.transform.localRotation = Quaternion.identity;
        leftArmTransform = leftArm.transform;

        CreatePrimitivePart("LeftPalm", PrimitiveType.Cube, leftArm.transform,
            new Vector3(0f, 0f, 0.02f), new Vector3(0.058f, 0.046f, 0.076f), new Vector3(12f, 24f, -12f), mats["FpsGlove"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftThumb", PrimitiveType.Cube, leftArm.transform,
            new Vector3(0.022f, 0.020f, 0.032f), new Vector3(0.018f, 0.018f, 0.044f), new Vector3(-8f, 24f, 0f), mats["FpsSkin"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftWristCuff", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.028f, -0.028f, -0.048f), new Vector3(0.064f, 0.058f, 0.042f), new Vector3(-18f, 26f, 0f), mats["FpsCuff"])
            .shadowCastingMode = ShadowCastingMode.Off;
        CreatePrimitivePart("LeftForearm", PrimitiveType.Cube, leftArm.transform,
            new Vector3(-0.095f, -0.090f, -0.175f), new Vector3(0.084f, 0.078f, 0.27f), new Vector3(-18f, 26f, 0f), mats["FpsSleeve"])
            .shadowCastingMode = ShadowCastingMode.Off;
    }

    private static AnimatorController BuildKnifeAnimationsAndController(
        string handPivotPath, Vector3 hpRestPos, Vector3 hpRestEuler,
        string wrapPath, Vector3 wrapRestPos, Vector3 wrapRestEuler,
        string leftArmPath, Vector3 leftRestPos, Vector3 leftRestEuler)
    {
        if (!Directory.Exists(AnimationsDir))
            Directory.CreateDirectory(AnimationsDir);

        // 1. Equip (0.42s): Valorant knife flip-out flick + lock
        AnimationClip equipClip = CreateMemoryClip(false);
        SetTransformCurve(equipClip, handPivotPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, hpRestPos.x + 0.06f), new Keyframe(0.22f, hpRestPos.x - 0.01f), new Keyframe(0.42f, hpRestPos.x)));
        SetTransformCurve(equipClip, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y - 0.16f), new Keyframe(0.22f, hpRestPos.y + 0.025f), new Keyframe(0.42f, hpRestPos.y)));
        SetTransformCurve(equipClip, handPivotPath, "m_LocalPosition.z", AnimationCurve.Constant(0f, 0.42f, hpRestPos.z));
        SetTransformCurve(equipClip, wrapPath, "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, wrapRestEuler.x - 360f), new Keyframe(0.30f, wrapRestEuler.x + 12f), new Keyframe(0.42f, wrapRestEuler.x)));
        SetTransformCurve(equipClip, wrapPath, "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, 0.42f, wrapRestEuler.y));
        SetTransformCurve(equipClip, wrapPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, wrapRestEuler.z - 90f), new Keyframe(0.30f, wrapRestEuler.z), new Keyframe(0.42f, wrapRestEuler.z)));
        equipClip = SaveClipAsset(equipClip, $"{AnimationsDir}/Knife_Equip.anim");

        // 2. Idle (2.2s loop)
        AnimationClip idleClip = CreateMemoryClip(true);
        SetTransformCurve(idleClip, handPivotPath, "m_LocalPosition.x", AnimationCurve.Constant(0f, 2.2f, hpRestPos.x));
        SetTransformCurve(idleClip, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y), new Keyframe(1.1f, hpRestPos.y + 0.008f), new Keyframe(2.2f, hpRestPos.y)));
        SetTransformCurve(idleClip, handPivotPath, "m_LocalPosition.z", AnimationCurve.Constant(0f, 2.2f, hpRestPos.z));
        SetTransformCurve(idleClip, leftArmPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, leftRestPos.y), new Keyframe(1.1f, leftRestPos.y + 0.006f), new Keyframe(2.2f, leftRestPos.y)));
        idleClip = SaveClipAsset(idleClip, $"{AnimationsDir}/Knife_Idle.anim");

        // 3. Run (0.52s loop): agile canted melee run
        AnimationClip runClip = CreateMemoryClip(true);
        SetTransformCurve(runClip, handPivotPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, hpRestPos.x), new Keyframe(0.13f, hpRestPos.x - 0.025f), new Keyframe(0.26f, hpRestPos.x), new Keyframe(0.39f, hpRestPos.x + 0.025f), new Keyframe(0.52f, hpRestPos.x)));
        SetTransformCurve(runClip, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y), new Keyframe(0.13f, hpRestPos.y - 0.020f), new Keyframe(0.26f, hpRestPos.y + 0.010f), new Keyframe(0.39f, hpRestPos.y - 0.020f), new Keyframe(0.52f, hpRestPos.y)));
        SetTransformCurve(runClip, handPivotPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, 8f), new Keyframe(0.13f, 15f), new Keyframe(0.26f, 8f), new Keyframe(0.39f, 15f), new Keyframe(0.52f, 8f)));
        SetTransformCurve(runClip, leftArmPath, "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, leftRestPos.z), new Keyframe(0.13f, leftRestPos.z + 0.03f), new Keyframe(0.26f, leftRestPos.z), new Keyframe(0.39f, leftRestPos.z - 0.03f), new Keyframe(0.52f, leftRestPos.z)));
        runClip = SaveClipAsset(runClip, $"{AnimationsDir}/Knife_Run.anim");

        // 4. Slash1 (0.36s): snappy right-to-left diagonal Valorant slash
        AnimationClip slash1 = CreateMemoryClip(false);
        SetTransformCurve(slash1, handPivotPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, hpRestPos.x), new Keyframe(0.06f, hpRestPos.x + 0.11f), new Keyframe(0.15f, hpRestPos.x - 0.24f), new Keyframe(0.36f, hpRestPos.x)));
        SetTransformCurve(slash1, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y), new Keyframe(0.06f, hpRestPos.y + 0.06f), new Keyframe(0.15f, hpRestPos.y - 0.08f), new Keyframe(0.36f, hpRestPos.y)));
        SetTransformCurve(slash1, handPivotPath, "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, hpRestPos.z), new Keyframe(0.06f, hpRestPos.z - 0.04f), new Keyframe(0.15f, hpRestPos.z + 0.16f), new Keyframe(0.36f, hpRestPos.z)));
        SetTransformCurve(slash1, handPivotPath, "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.x), new Keyframe(0.06f, -14f), new Keyframe(0.15f, 38f), new Keyframe(0.36f, hpRestEuler.x)));
        SetTransformCurve(slash1, handPivotPath, "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.y), new Keyframe(0.06f, 28f), new Keyframe(0.15f, -58f), new Keyframe(0.36f, hpRestEuler.y)));
        SetTransformCurve(slash1, handPivotPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.z), new Keyframe(0.06f, -32f), new Keyframe(0.15f, 48f), new Keyframe(0.36f, hpRestEuler.z)));
        SetTransformCurve(slash1, leftArmPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, leftRestPos.x), new Keyframe(0.15f, leftRestPos.x - 0.06f), new Keyframe(0.36f, leftRestPos.x)));
        slash1 = SaveClipAsset(slash1, $"{AnimationsDir}/Knife_Slash1.anim");

        // 5. Slash2 (0.36s): backhand left-to-right Valorant return slash
        AnimationClip slash2 = CreateMemoryClip(false);
        SetTransformCurve(slash2, handPivotPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, hpRestPos.x), new Keyframe(0.06f, hpRestPos.x - 0.22f), new Keyframe(0.15f, hpRestPos.x + 0.12f), new Keyframe(0.36f, hpRestPos.x)));
        SetTransformCurve(slash2, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y), new Keyframe(0.06f, hpRestPos.y - 0.04f), new Keyframe(0.15f, hpRestPos.y + 0.04f), new Keyframe(0.36f, hpRestPos.y)));
        SetTransformCurve(slash2, handPivotPath, "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, hpRestPos.z), new Keyframe(0.06f, hpRestPos.z + 0.03f), new Keyframe(0.15f, hpRestPos.z + 0.17f), new Keyframe(0.36f, hpRestPos.z)));
        SetTransformCurve(slash2, handPivotPath, "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.x), new Keyframe(0.06f, 22f), new Keyframe(0.15f, -18f), new Keyframe(0.36f, hpRestEuler.x)));
        SetTransformCurve(slash2, handPivotPath, "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.y), new Keyframe(0.06f, -52f), new Keyframe(0.15f, 44f), new Keyframe(0.36f, hpRestEuler.y)));
        SetTransformCurve(slash2, handPivotPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.z), new Keyframe(0.06f, 64f), new Keyframe(0.15f, -44f), new Keyframe(0.36f, hpRestEuler.z)));
        slash2 = SaveClipAsset(slash2, $"{AnimationsDir}/Knife_Slash2.anim");

        // 6. HeavyStab (0.56s): wind up + powerful straight forward lunge
        AnimationClip heavyStab = CreateMemoryClip(false);
        SetTransformCurve(heavyStab, handPivotPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, hpRestPos.x), new Keyframe(0.12f, hpRestPos.x + 0.06f), new Keyframe(0.20f, hpRestPos.x - 0.09f), new Keyframe(0.34f, hpRestPos.x - 0.08f), new Keyframe(0.56f, hpRestPos.x)));
        SetTransformCurve(heavyStab, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y), new Keyframe(0.12f, hpRestPos.y + 0.03f), new Keyframe(0.20f, hpRestPos.y + 0.04f), new Keyframe(0.56f, hpRestPos.y)));
        SetTransformCurve(heavyStab, handPivotPath, "m_LocalPosition.z", new AnimationCurve(
            new Keyframe(0f, hpRestPos.z), new Keyframe(0.12f, hpRestPos.z - 0.11f), new Keyframe(0.20f, hpRestPos.z + 0.25f), new Keyframe(0.34f, hpRestPos.z + 0.22f), new Keyframe(0.56f, hpRestPos.z)));
        SetTransformCurve(heavyStab, handPivotPath, "localEulerAnglesRaw.x", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.x), new Keyframe(0.12f, -10f), new Keyframe(0.20f, 34f), new Keyframe(0.56f, hpRestEuler.x)));
        SetTransformCurve(heavyStab, handPivotPath, "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.y), new Keyframe(0.12f, 10f), new Keyframe(0.20f, -14f), new Keyframe(0.56f, hpRestEuler.y)));
        SetTransformCurve(heavyStab, handPivotPath, "localEulerAnglesRaw.z", new AnimationCurve(
            new Keyframe(0f, hpRestEuler.z), new Keyframe(0.12f, -15f), new Keyframe(0.20f, 18f), new Keyframe(0.56f, hpRestEuler.z)));
        heavyStab = SaveClipAsset(heavyStab, $"{AnimationsDir}/Knife_HeavyStab.anim");

        // 7. Inspect (1.60s): Valorant knife twirl (720 deg spin)
        AnimationClip inspectClip = CreateMemoryClip(false);
        SetTransformCurve(inspectClip, handPivotPath, "m_LocalPosition.x", new AnimationCurve(
            new Keyframe(0f, hpRestPos.x), new Keyframe(0.30f, hpRestPos.x - 0.06f), new Keyframe(1.20f, hpRestPos.x - 0.06f), new Keyframe(1.60f, hpRestPos.x)));
        SetTransformCurve(inspectClip, handPivotPath, "m_LocalPosition.y", new AnimationCurve(
            new Keyframe(0f, hpRestPos.y), new Keyframe(0.30f, hpRestPos.y + 0.04f), new Keyframe(1.20f, hpRestPos.y + 0.04f), new Keyframe(1.60f, hpRestPos.y)));
        SetTransformCurve(inspectClip, wrapPath, "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, 1.60f, wrapRestEuler.x));
        SetTransformCurve(inspectClip, wrapPath, "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0f, wrapRestEuler.y), new Keyframe(0.45f, wrapRestEuler.y + 360f),
            new Keyframe(1.15f, wrapRestEuler.y + 720f), new Keyframe(1.60f, wrapRestEuler.y + 720f)));
        SetTransformCurve(inspectClip, wrapPath, "localEulerAnglesRaw.z", AnimationCurve.Constant(0f, 1.60f, wrapRestEuler.z));
        inspectClip = SaveClipAsset(inspectClip, $"{AnimationsDir}/Knife_Inspect.anim");

        string controllerPath = $"{AnimationsDir}/Knife_Animator.controller";
        if (File.Exists(controllerPath))
            AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState runState = sm.AddState("Run");
        runState.motion = runClip;

        AnimatorStateTransition i2r = idleState.AddTransition(runState);
        i2r.hasExitTime = false; i2r.duration = 0.08f; i2r.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        AnimatorStateTransition r2i = runState.AddTransition(idleState);
        r2i.hasExitTime = false; r2i.duration = 0.08f; r2i.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

        foreach (var pair in new[] {
            ("Equip", equipClip, 0.96f, 0.05f),
            ("Slash1", slash1, 0.94f, 0.05f),
            ("Slash2", slash2, 0.94f, 0.05f),
            ("HeavyStab", heavyStab, 0.96f, 0.06f),
            ("Inspect", inspectClip, 0.98f, 0.08f)
        })
        {
            AnimatorState st = sm.AddState(pair.Item1);
            st.motion = pair.Item2;
            AnimatorStateTransition t = st.AddTransition(idleState);
            t.hasExitTime = true; t.exitTime = pair.Item3; t.duration = pair.Item4;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimationClip CreateMemoryClip(bool loopTime)
    {
        AnimationClip clip = new AnimationClip { frameRate = 60f, wrapMode = loopTime ? WrapMode.Loop : WrapMode.Once };
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loopTime;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return clip;
    }

    private static void SetTransformCurve(AnimationClip clip, string path, string propertyName, AnimationCurve curve)
    {
        EditorCurveBinding binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), propertyName);
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    private static AnimationClip SaveClipAsset(AnimationClip clip, string path)
    {
        if (File.Exists(path))
            AssetDatabase.DeleteAsset(path);

        clip.EnsureQuaternionContinuity();
        AssetDatabase.CreateAsset(clip, path);
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }
}
