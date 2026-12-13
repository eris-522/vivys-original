using UnityEngine;

/// <summary>
/// Centralized audio manager handling combat, feedback, and round state sound effects.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources")]
    public AudioSource sfxSource;
    public AudioSource uiSource;

    [Header("Weapon & Combat SFX")]
    public AudioClip gunshotClip;
    public AudioClip[] gunshotClips;
    public AudioClip[] gunshotTailClips;
    public AudioClip reloadStartClip;
    public AudioClip reloadCompleteClip;
    public AudioClip reloadMagOutClip;
    public AudioClip reloadMagDrawClip;
    public AudioClip reloadMagInClip;
    public AudioClip reloadChargeClip;
    public AudioClip weaponEquipClip;
    public AudioClip emptyClickClip;
    public AudioClip bodyHitClip;
    public AudioClip headshotClip;
    public AudioClip targetEliminatedClip;
    public AudioClip enemyShotClip;
    public AudioClip[] enemyShotClips;
    public AudioClip enemySpawnClip;
    public AudioClip shieldBreakClip;

    [Header("Pistol (Revolver) SFX")]
    public AudioClip pistolShotClip;
    public AudioClip[] pistolShotClips;
    public AudioClip[] pistolTailClips;
    public AudioClip[] pistolEquipClips;
    public AudioClip pistolReloadSlideLockClip;
    public AudioClip pistolReloadMagOutClip;
    public AudioClip pistolReloadMagDrawClip;
    public AudioClip pistolReloadMagInClip;
    public AudioClip pistolReloadChargeClip;

    [Header("Knife & Movement SFX")]
    public AudioClip knifeEquipClip;
    public AudioClip[] knifeSlashClips;
    public AudioClip knifeHeavyClip;
    public AudioClip slideClip;

    [Header("Player & Pickup SFX")]
    public AudioClip playerHurtClip;
    public AudioClip fallDamageClip;
    public AudioClip ammoPickupClip;

    [Header("Round & UI SFX")]
    public AudioClip countdown10sClip;
    public AudioClip countdownTickClip;
    public AudioClip victoryClip;
    public AudioClip defeatClip;
    public AudioClip uiHoverClip;
    public AudioClip uiClickClip;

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

        EnsureAudioSources();
        GameSettings.ApplyAll();
    }

    private void EnsureAudioSources()
    {
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        if (uiSource == null)
        {
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0f;
        }
    }

    private void PlaySfx(AudioClip clip, float volume = 1f, float pitchMin = 0.95f, float pitchMax = 1.05f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.pitch = Random.Range(pitchMin, pitchMax);
        sfxSource.PlayOneShot(clip, volume * GameSettings.SfxVolume);
    }

    private void PlayUi(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || uiSource == null) return;
        uiSource.pitch = pitch;
        uiSource.PlayOneShot(clip, volume * GameSettings.SfxVolume);
    }

    private AudioClip PickRandom(AudioClip[] clips, AudioClip fallback)
    {
        if (clips != null && clips.Length > 0)
        {
            AudioClip chosen = clips[Random.Range(0, clips.Length)];
            if (chosen != null) return chosen;
        }
        return fallback;
    }

    public void PlayGunshot()
    {
        AudioClip mainClip = PickRandom(gunshotClips, gunshotClip);
        PlaySfx(mainClip, 0.72f, 0.95f, 1.05f);

        AudioClip tailClip = PickRandom(gunshotTailClips, null);
        if (tailClip != null && sfxSource != null)
            sfxSource.PlayOneShot(tailClip, 0.36f * GameSettings.SfxVolume);
    }

    public void PlayReloadStart() => PlayUi(reloadMagOutClip != null ? reloadMagOutClip : reloadStartClip, 0.78f);
    public void PlayReloadComplete() => PlayUi(reloadChargeClip != null ? reloadChargeClip : reloadCompleteClip, 0.85f);
    public void PlayReloadMagOut() => PlayUi(reloadMagOutClip != null ? reloadMagOutClip : reloadStartClip, 0.82f);
    public void PlayReloadMagDraw() => PlayUi(reloadMagDrawClip, 0.82f);
    public void PlayReloadMagIn() => PlayUi(reloadMagInClip, 0.86f);
    public void PlayReloadCharge() => PlayUi(reloadChargeClip != null ? reloadChargeClip : reloadCompleteClip, 0.88f);
    public void PlayWeaponEquip() => PlayUi(weaponEquipClip, 0.72f);
    public void PlayPistolShot()
    {
        AudioClip mainClip = PickRandom(pistolShotClips, pistolShotClip);
        PlaySfx(mainClip, 0.78f, 0.96f, 1.04f);

        AudioClip tailClip = PickRandom(pistolTailClips, null);
        if (tailClip != null && sfxSource != null)
            sfxSource.PlayOneShot(tailClip, 0.34f * GameSettings.SfxVolume);
    }

    public void PlayPistolEquip() => PlayUi(PickRandom(pistolEquipClips, weaponEquipClip), 0.74f);
    public void PlayPistolReloadSlideLock() => PlayUi(pistolReloadSlideLockClip, 0.75f);
    public void PlayPistolReloadMagOut() => PlayUi(pistolReloadMagOutClip, 0.80f);
    public void PlayPistolReloadMagDraw() => PlayUi(pistolReloadMagDrawClip, 0.80f);
    public void PlayPistolReloadMagIn() => PlayUi(pistolReloadMagInClip, 0.84f);
    public void PlayPistolReloadCharge() => PlayUi(pistolReloadChargeClip, 0.86f);
    public void PlayKnifeEquip() => PlayUi(knifeEquipClip, 0.82f);
    public void PlayKnifeSlash() => PlaySfx(PickRandom(knifeSlashClips, knifeHeavyClip), 0.85f, 0.94f, 1.07f);
    public void PlayKnifeHeavy() => PlaySfx(knifeHeavyClip != null ? knifeHeavyClip : PickRandom(knifeSlashClips, null), 0.92f, 0.92f, 1.02f);
    public void PlaySlide() => PlaySfx(slideClip, 0.65f, 0.95f, 1.05f);
    public void PlayEmptyClick() => PlayUi(emptyClickClip, 0.75f);
    public void PlayBodyHit() => PlaySfx(bodyHitClip, 0.8f, 0.96f, 1.04f);
    public void PlayHeadshot() => PlayUi(headshotClip, 0.95f);
    public void PlayTargetEliminated() => PlaySfx(targetEliminatedClip, 0.85f, 0.95f, 1.05f);
    public void PlayEnemyShot() => PlaySfx(PickRandom(enemyShotClips, enemyShotClip), 0.82f, 0.92f, 1.08f);
    public void PlayEnemySpawn() => PlaySfx(enemySpawnClip, 0.78f, 0.94f, 1.06f);

    /// <summary>
    /// Plays the enemy spawn SFX in 3D world space so left/right/front/back panning matches the spawn location.
    /// </summary>
    public void PlayEnemySpawnAt(Vector3 worldPosition)
    {
        if (enemySpawnClip == null) return;

        GameObject audioObj = new GameObject("EnemySpawnAudio_3D");
        audioObj.transform.position = worldPosition;

        AudioSource src = audioObj.AddComponent<AudioSource>();
        src.clip = enemySpawnClip;
        src.spatialBlend = 1.0f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 4f;
        src.maxDistance = 45f;
        src.spread = 20f;
        src.dopplerLevel = 0f;
        src.playOnAwake = false;
        src.volume = 0.92f * GameSettings.SfxVolume;
        src.pitch = Random.Range(0.94f, 1.06f);
        src.Play();

        Destroy(audioObj, (enemySpawnClip.length / Mathf.Max(0.1f, src.pitch)) + 0.1f);
    }
    public void PlayPlayerHurt() => PlayUi(playerHurtClip, 0.85f);
    public void PlayFallDamage() => PlayUi(fallDamageClip, 0.9f);
    public void PlayAmmoPickup() => PlayUi(ammoPickupClip, 0.85f);
    public void PlayShieldBreak() => PlaySfx(shieldBreakClip, 0.88f, 0.95f, 1.05f);
    public void PlayCountdown10s() => PlayUi(countdown10sClip != null ? countdown10sClip : countdownTickClip, 0.92f, 1f);
    public void PlayCountdownTick() => PlayCountdownTick(5);

    public void PlayCountdownTick(int secondsLeft)
    {
        float pitch = Mathf.Lerp(1.28f, 0.95f, Mathf.Clamp01((secondsLeft - 1) / 8f));
        PlayUi(countdownTickClip, 0.82f, pitch);
    }

    public void PlayVictory() => PlayUi(victoryClip, 1.0f);
    public void PlayDefeat() => PlayUi(defeatClip, 1.0f);
    public void PlayUiHover() => PlayUi(uiHoverClip, 0.55f);
    public void PlayUiClick() => PlayUi(uiClickClip, 0.85f);
    public void PlayUiClip(AudioClip clip, float volume = 0.8f) => PlayUi(clip, volume);
}
