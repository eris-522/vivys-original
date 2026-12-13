using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles the 3-weapon Valorant-inspired arsenal (AK-47 Rifle, Western Revolver, Tactical Knife),
/// reserve-pool reloading, melee detection, weapon inspect/equip animations, muzzle/tracer VFX, and recoil.
/// </summary>
public class WeaponController : MonoBehaviour
{
    public enum WeaponType
    {
        Rifle = 0,
        Revolver = 1,
        Knife = 2
    }

    [Header("Firing Settings (Rifle)")]
    public float fireRate = 0.14f;
    public float maxRange = 200f;
    public LayerMask hitMask = ~0;

    [Header("Ammo & Reserve Pool (Rifle)")]
    public int magazineSize = 38;
    public int startingReserveAmmo = 38;
    public int maxReserveAmmo = 152;
    public float reloadTime = 1.85f;

    [Header("Multi-Weapon Roots & Animators")]
    public GameObject rifleRoot;
    public GameObject revolverRoot;
    public Animator revolverAnimator;
    public Transform revolverFirePoint;
    public GameObject revolverMuzzleFlash;
    public Light revolverMuzzleLight;
    public ParticleSystem revolverMuzzleParticles;
    public GameObject knifeRoot;
    public Animator knifeAnimator;

    [Header("Revolver Settings")]
    public float revolverFireRate = 0.34f;
    public int revolverMagazineSize = 6;
    public int revolverStartingReserve = 24;
    public int revolverMaxReserve = 60;
    public float revolverReloadTime = 1.65f;
    public float revolverBodyDamage = 55f;

    [Header("Knife Settings")]
    public float knifeLightCooldown = 0.42f;
    public float knifeHeavyCooldown = 0.68f;
    public float knifeLightRange = 2.85f;
    public float knifeHeavyRange = 3.15f;
    public float knifeLightDamage = 55f;
    public float knifeHeavyDamage = 110f;
    public float knifeMoveSpeedMultiplier = 1.12f;

    [Header("Weapon Animator (Rifle)")]
    public Animator weaponAnimator;
    public Animator characterAnimator;
    public string idleStateName = "Idle";
    public string runStateName = "Run";
    public string shootStateName = "Shoot";
    public string reloadStateName = "Reload";

    [Header("Recoil & Walk Bob")]
    public Transform weaponPivot;
    public Transform magazineTransform;
    public float recoilReturnSpeed = 14f;
    public float kickBackZ = -0.065f;
    public float kickUpY = 0.014f;
    public float kickPitchX = -5.5f;

    [Header("Firing VFX & References")]
    public Camera fpsCamera;
    public Transform firePoint;
    public GameObject horizontalBulletPrefab;
    public GameObject muzzleFlashObject;
    public Light muzzleLight;
    public ParticleSystem muzzleParticles;
    public ParticleSystem impactSparksPrefab;
    public Material tracerMaterial;
    public MouseLook mouseLook;
    public PlayerController playerController;

    private WeaponType activeWeapon = WeaponType.Rifle;
    private WeaponType previousWeapon = WeaponType.Rifle;
    private readonly bool[] unlockedWeapons = { true, true, true };

    private int currentAmmo;
    private int reserveAmmo;
    private int revolverCurrentAmmo;
    private int revolverReserveAmmo;

    private bool isReloading;
    private float reloadElapsed;
    private float activeReloadDuration;
    private bool playedMagDraw;
    private bool playedMagIn;
    private bool playedCharge;
    private bool playedRevMagOut;
    private bool playedRevMagDraw;
    private bool playedRevMagIn;
    private bool playedRevCharge;

    private float equipLockTimer;
    private bool knifeSwingToggle;
    private bool meleeHitPending;
    private float meleeHitTimer;
    private bool meleeHitIsHeavy;

    private float nextTimeToFire;
    private float emptyClickCooldown;
    private float muzzleFlashTimer;
    private float bobTimer;
    private float stanceRollCurrent;

    private Vector3 restPivotLocalPos;
    private Quaternion restPivotLocalRot;
    private Vector3 restMagLocalPos;
    private bool restCached;

    private Vector3 currentRecoilOffset;
    private Vector3 currentRecoilEuler;

    public WeaponType ActiveWeapon => activeWeapon;
    public int CurrentAmmo => activeWeapon == WeaponType.Revolver ? revolverCurrentAmmo : currentAmmo;
    public int ReserveAmmo => activeWeapon == WeaponType.Revolver ? revolverReserveAmmo : reserveAmmo;
    public bool IsReloading => isReloading;

    public bool IsWeaponUnlocked(WeaponType type) => unlockedWeapons[(int)type];

    public float GetMoveSpeedMultiplier() => activeWeapon == WeaponType.Knife ? knifeMoveSpeedMultiplier : 1f;

    void Awake()
    {
        CacheRestTransforms();
    }

    void OnEnable()
    {
        GameSettings.OnSettingsChanged += HandleSettingsChanged;
    }

    void OnDisable()
    {
        GameSettings.OnSettingsChanged -= HandleSettingsChanged;
    }

    void Start()
    {
        ResetWeapon();
    }

    private void HandleSettingsChanged()
    {
        RefreshAmmoHud();
    }

    private void CacheRestTransforms()
    {
        if (restCached) return;
        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        restPivotLocalPos = pivot.localPosition;
        restPivotLocalRot = pivot.localRotation;

        if (magazineTransform != null)
            restMagLocalPos = magazineTransform.localPosition;

        restCached = true;
    }

    void Update()
    {
        UpdateMuzzleFlashTimer();

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            SetActiveWeaponMoving(false);
            RecoverWeaponPose();
            return;
        }

        if (emptyClickCooldown > 0f)
            emptyClickCooldown -= Time.deltaTime;
        if (equipLockTimer > 0f)
            equipLockTimer -= Time.deltaTime;

        if (meleeHitPending)
        {
            meleeHitTimer -= Time.deltaTime;
            if (meleeHitTimer <= 0f)
            {
                meleeHitPending = false;
                PerformKnifeHitCheck(meleeHitIsHeavy);
            }
        }

        if (Keyboard.current != null && Mouse.current != null)
            HandleWeaponSwitchInput();

        if (isReloading)
        {
            UpdateReloadAnimation();
            return;
        }

        UpdateWeaponPose();

        if (Keyboard.current == null || Mouse.current == null) return;

        // Inspect weapon [F] (Valorant flourish on Revolver / Knife)
        if (Keyboard.current.fKey.wasPressedThisFrame && equipLockTimer <= 0f && !meleeHitPending && Time.time >= nextTimeToFire)
        {
            TriggerInspect();
        }

        // Reload [R]
        if (Keyboard.current.rKey.wasPressedThisFrame && !GameSettings.EffectiveInfiniteAmmo && activeWeapon != WeaponType.Knife)
        {
            if (CanStartReload())
            {
                StartReload();
                return;
            }
        }

        if (equipLockTimer > 0f) return;

        if (activeWeapon == WeaponType.Rifle)
        {
            HandleRifleTrigger();
        }
        else if (activeWeapon == WeaponType.Revolver)
        {
            HandleRevolverTrigger();
        }
        else if (activeWeapon == WeaponType.Knife)
        {
            HandleKnifeTrigger();
        }
    }

    private void HandleWeaponSwitchInput()
    {
        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            EquipWeapon(WeaponType.Rifle);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame)
            EquipWeapon(WeaponType.Revolver);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame)
            EquipWeapon(WeaponType.Knife);
        else if (Keyboard.current.qKey.wasPressedThisFrame)
            SwapToPreviousOrNext();

        float scrollY = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scrollY) > 0.05f)
            CycleUnlockedWeapon(scrollY > 0f ? -1 : 1);
    }

    private void SwapToPreviousOrNext()
    {
        if (previousWeapon != activeWeapon && IsWeaponUnlocked(previousWeapon))
        {
            EquipWeapon(previousWeapon);
            return;
        }
        CycleUnlockedWeapon(1);
    }

    private void CycleUnlockedWeapon(int step)
    {
        int start = (int)activeWeapon;
        for (int offset = 1; offset <= 3; offset++)
        {
            int idx = (start + offset * step + 6) % 3;
            WeaponType candidate = (WeaponType)idx;
            if (candidate != activeWeapon && IsWeaponUnlocked(candidate))
            {
                EquipWeapon(candidate);
                return;
            }
        }
    }

    private void HandleRifleTrigger()
    {
        if (Mouse.current.leftButton.isPressed && Time.time >= nextTimeToFire)
        {
            if (GameSettings.EffectiveInfiniteAmmo || currentAmmo > 0)
            {
                nextTimeToFire = Time.time + fireRate;
                FireRifleShot();
            }
            else if (reserveAmmo > 0)
            {
                StartReload();
            }
            else if (emptyClickCooldown <= 0f)
            {
                emptyClickCooldown = 0.35f;
                AudioManager.Instance?.PlayEmptyClick();
                RefreshAmmoHud();
            }
        }
    }

    private void HandleRevolverTrigger()
    {
        bool firePressed = Mouse.current.leftButton.wasPressedThisFrame ||
                           (Mouse.current.leftButton.isPressed && Time.time >= nextTimeToFire + 0.04f);
        if (firePressed && Time.time >= nextTimeToFire)
        {
            if (GameSettings.EffectiveInfiniteAmmo || revolverCurrentAmmo > 0)
            {
                nextTimeToFire = Time.time + revolverFireRate;
                FireRevolverShot();
            }
            else if (revolverReserveAmmo > 0)
            {
                StartReload();
            }
            else if (emptyClickCooldown <= 0f)
            {
                emptyClickCooldown = 0.35f;
                AudioManager.Instance?.PlayEmptyClick();
                RefreshAmmoHud();
            }
        }
    }

    private void HandleKnifeTrigger()
    {
        if (Time.time < nextTimeToFire) return;

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            nextTimeToFire = Time.time + knifeHeavyCooldown;
            TriggerKnifeAttack(true);
        }
        else if (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.leftButton.isPressed)
        {
            nextTimeToFire = Time.time + knifeLightCooldown;
            TriggerKnifeAttack(false);
        }
    }

    private void TriggerInspect()
    {
        if (activeWeapon == WeaponType.Rifle && weaponAnimator != null)
        {
            weaponAnimator.speed = 1f;
            weaponAnimator.Play("Inspect", 0, 0f);
            AudioManager.Instance?.PlayWeaponEquip();
        }
        else if (activeWeapon == WeaponType.Revolver && revolverAnimator != null)
        {
            revolverAnimator.speed = 1f;
            revolverAnimator.Play("Inspect", 0, 0f);
            AudioManager.Instance?.PlayPistolEquip();
        }
        else if (activeWeapon == WeaponType.Knife && knifeAnimator != null)
        {
            knifeAnimator.speed = 1f;
            knifeAnimator.Play("Inspect", 0, 0f);
            AudioManager.Instance?.PlayKnifeEquip();
        }
    }

    /// <summary>
    /// Updates which weapons are unlocked in the current mode (Progression vs. Freeplay) and refreshes the HUD.
    /// </summary>
    public void SetUnlockedWeapons(bool rifle, bool revolver, bool knife, bool switchToRifleIfLocked = true)
    {
        unlockedWeapons[0] = rifle;
        unlockedWeapons[1] = revolver;
        unlockedWeapons[2] = knife;

        if (switchToRifleIfLocked && !IsWeaponUnlocked(activeWeapon))
        {
            if (rifle) EquipWeapon(WeaponType.Rifle, false, true);
            else if (revolver) EquipWeapon(WeaponType.Revolver, false, true);
            else if (knife) EquipWeapon(WeaponType.Knife, false, true);
        }
        else
        {
            ApplyActiveWeaponVisibility();
            RefreshSlotsAndAmmoHud();
        }
    }

    /// <summary>
    /// Switches to an unlocked weapon slot with Valorant-style draw animation and SFX.
    /// </summary>
    public bool EquipWeapon(WeaponType target, bool playSfx = true, bool instant = false)
    {
        if (!IsWeaponUnlocked(target))
        {
            UIManager.Instance?.ShowPickupToast($"{target.ToString().ToUpper()} LOCKED");
            return false;
        }

        bool changed = target != activeWeapon;
        if (changed)
            previousWeapon = activeWeapon;

        isReloading = false;
        meleeHitPending = false;
        DisableAllMuzzleFlashes();
        UIManager.Instance?.SetReloadProgress(0f, false);

        activeWeapon = target;
        ApplyActiveWeaponVisibility();

        currentRecoilOffset = Vector3.zero;
        currentRecoilEuler = Vector3.zero;
        equipLockTimer = instant ? 0f : (target == WeaponType.Knife ? 0.24f : 0.30f);

        if (target == WeaponType.Rifle && weaponAnimator != null)
        {
            weaponAnimator.SetBool("IsMoving", false);
            weaponAnimator.speed = 1f;
            weaponAnimator.Play(idleStateName, 0, 0f);
            if (playSfx) AudioManager.Instance?.PlayWeaponEquip();
        }
        else if (target == WeaponType.Revolver && revolverAnimator != null)
        {
            revolverAnimator.SetBool("IsMoving", false);
            revolverAnimator.speed = 1f;
            revolverAnimator.Play(instant ? idleStateName : "Equip", 0, 0f);
            if (playSfx) AudioManager.Instance?.PlayPistolEquip();
        }
        else if (target == WeaponType.Knife && knifeAnimator != null)
        {
            knifeAnimator.SetBool("IsMoving", false);
            knifeAnimator.speed = 1f;
            knifeAnimator.Play(instant ? idleStateName : "Equip", 0, 0f);
            if (playSfx) AudioManager.Instance?.PlayKnifeEquip();
        }

        RefreshSlotsAndAmmoHud();
        return true;
    }

    private void ApplyActiveWeaponVisibility()
    {
        if (rifleRoot != null) rifleRoot.SetActive(activeWeapon == WeaponType.Rifle);
        if (revolverRoot != null) revolverRoot.SetActive(activeWeapon == WeaponType.Revolver);
        if (knifeRoot != null) knifeRoot.SetActive(activeWeapon == WeaponType.Knife);
    }

    private void UpdateMuzzleFlashTimer()
    {
        if (muzzleFlashTimer <= 0f) return;

        muzzleFlashTimer -= Time.deltaTime;
        if (muzzleFlashTimer <= 0f)
            DisableAllMuzzleFlashes();
    }

    private void DisableAllMuzzleFlashes()
    {
        if (muzzleFlashObject != null) muzzleFlashObject.SetActive(false);
        if (muzzleLight != null) muzzleLight.enabled = false;
        if (revolverMuzzleFlash != null) revolverMuzzleFlash.SetActive(false);
        if (revolverMuzzleLight != null) revolverMuzzleLight.enabled = false;
    }

    private void SetActiveWeaponMoving(bool isMoving)
    {
        if (weaponAnimator != null && activeWeapon == WeaponType.Rifle)
            weaponAnimator.SetBool("IsMoving", isMoving);
        if (revolverAnimator != null && activeWeapon == WeaponType.Revolver)
            revolverAnimator.SetBool("IsMoving", isMoving);
        if (knifeAnimator != null && activeWeapon == WeaponType.Knife)
            knifeAnimator.SetBool("IsMoving", isMoving);
    }

    private void UpdateWeaponPose()
    {
        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        currentRecoilOffset = Vector3.Lerp(currentRecoilOffset, Vector3.zero, recoilReturnSpeed * Time.deltaTime);
        currentRecoilEuler = Vector3.Lerp(currentRecoilEuler, Vector3.zero, recoilReturnSpeed * Time.deltaTime);

        Vector3 bobOffset = Vector3.zero;
        bool isMoving = playerController != null && playerController.IsMoving && !playerController.IsSliding;
        SetActiveWeaponMoving(isMoving);

        if (isMoving)
        {
            float bobFreq = playerController.IsCrouching ? 7.5f : (activeWeapon == WeaponType.Knife ? 13f : 11f);
            float bobAmp = playerController.IsCrouching ? 0.0045f : 0.0085f;
            bobTimer += Time.deltaTime * bobFreq;
            bobOffset = new Vector3(Mathf.Cos(bobTimer * 0.5f) * bobAmp, Mathf.Abs(Mathf.Sin(bobTimer)) * bobAmp * 1.15f, 0f);
        }
        else
        {
            bobTimer = 0f;
        }

        float targetRoll = 0f;
        float stanceDropY = 0f;
        if (playerController != null)
        {
            if (playerController.IsSliding)
            {
                targetRoll = -11f;
                stanceDropY = -0.015f;
            }
            else if (playerController.IsCrouching)
            {
                targetRoll = -3f;
                stanceDropY = -0.008f;
            }
        }
        stanceRollCurrent = Mathf.Lerp(stanceRollCurrent, targetRoll, 12f * Time.deltaTime);

        pivot.localPosition = restPivotLocalPos + currentRecoilOffset + bobOffset + new Vector3(0f, stanceDropY, 0f);
        pivot.localRotation = restPivotLocalRot * Quaternion.Euler(currentRecoilEuler.x, currentRecoilEuler.y, currentRecoilEuler.z + stanceRollCurrent);
    }

    private void RecoverWeaponPose()
    {
        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        pivot.localPosition = Vector3.Lerp(pivot.localPosition, restPivotLocalPos, 10f * Time.unscaledDeltaTime);
        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, restPivotLocalRot, 10f * Time.unscaledDeltaTime);
    }

    private bool CanStartReload()
    {
        if (isReloading) return false;
        if (activeWeapon == WeaponType.Rifle)
            return currentAmmo < magazineSize && reserveAmmo > 0;
        if (activeWeapon == WeaponType.Revolver)
            return revolverCurrentAmmo < revolverMagazineSize && revolverReserveAmmo > 0;
        return false;
    }

    private void StartReload()
    {
        if (!CanStartReload()) return;

        isReloading = true;
        reloadElapsed = 0f;
        activeReloadDuration = activeWeapon == WeaponType.Revolver ? revolverReloadTime : reloadTime;

        playedMagDraw = false;
        playedMagIn = false;
        playedCharge = false;
        playedRevMagOut = false;
        playedRevMagDraw = false;
        playedRevMagIn = false;
        playedRevCharge = false;

        if (activeWeapon == WeaponType.Rifle)
        {
            if (weaponAnimator != null)
            {
                weaponAnimator.SetBool("IsMoving", false);
                weaponAnimator.speed = 1f;
                weaponAnimator.Play(reloadStateName, 0, 0f);
            }
            AudioManager.Instance?.PlayReloadMagOut();
        }
        else if (activeWeapon == WeaponType.Revolver)
        {
            if (revolverAnimator != null)
            {
                revolverAnimator.SetBool("IsMoving", false);
                revolverAnimator.speed = 1f;
                revolverAnimator.Play(reloadStateName, 0, 0f);
            }
            AudioManager.Instance?.PlayPistolReloadSlideLock();
        }

        if (characterAnimator != null)
        {
            characterAnimator.ResetTrigger("Shoot");
            characterAnimator.SetTrigger("Reload");
        }

        RefreshAmmoHud();
        UIManager.Instance?.SetReloadProgress(0f, true);
    }

    private void UpdateReloadAnimation()
    {
        reloadElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(reloadElapsed / Mathf.Max(0.1f, activeReloadDuration));
        UIManager.Instance?.SetReloadProgress(t, true);

        if (activeWeapon == WeaponType.Rifle)
        {
            if (!playedMagDraw && t >= 0.30f) { playedMagDraw = true; AudioManager.Instance?.PlayReloadMagDraw(); }
            if (!playedMagIn && t >= 0.60f) { playedMagIn = true; AudioManager.Instance?.PlayReloadMagIn(); }
            if (!playedCharge && t >= 0.80f) { playedCharge = true; AudioManager.Instance?.PlayReloadCharge(); }
        }
        else if (activeWeapon == WeaponType.Revolver)
        {
            if (!playedRevMagOut && t >= 0.16f) { playedRevMagOut = true; AudioManager.Instance?.PlayPistolReloadMagOut(); }
            if (!playedRevMagDraw && t >= 0.38f) { playedRevMagDraw = true; AudioManager.Instance?.PlayPistolReloadMagDraw(); }
            if (!playedRevMagIn && t >= 0.64f) { playedRevMagIn = true; AudioManager.Instance?.PlayPistolReloadMagIn(); }
            if (!playedRevCharge && t >= 0.84f) { playedRevCharge = true; AudioManager.Instance?.PlayPistolReloadCharge(); }
        }

        bool hasAnimator = (activeWeapon == WeaponType.Rifle && weaponAnimator != null) ||
                           (activeWeapon == WeaponType.Revolver && revolverAnimator != null);

        if (hasAnimator)
        {
            RecoverWeaponPose();
        }
        else
        {
            Transform pivot = weaponPivot != null ? weaponPivot : transform;
            float tiltWeight = t < 0.28f ? Mathf.SmoothStep(0f, 1f, t / 0.28f)
                             : (t < 0.72f ? 1f : Mathf.SmoothStep(1f, 0f, (t - 0.72f) / 0.28f));

            pivot.localPosition = restPivotLocalPos + new Vector3(-0.04f, -0.07f, -0.02f) * tiltWeight;
            pivot.localRotation = restPivotLocalRot * Quaternion.Euler(18f * tiltWeight, 8f * tiltWeight, -24f * tiltWeight);

            if (activeWeapon == WeaponType.Rifle && magazineTransform != null)
                magazineTransform.localPosition = restMagLocalPos + new Vector3(0f, -0.24f * tiltWeight, 0f);
        }

        if (t >= 1f)
            CompleteReload();
    }

    private void CompleteReload()
    {
        if (activeWeapon == WeaponType.Rifle)
        {
            int needed = magazineSize - currentAmmo;
            int loaded = Mathf.Min(needed, reserveAmmo);
            currentAmmo += loaded;
            reserveAmmo -= loaded;
            if (weaponAnimator != null)
                weaponAnimator.Play(idleStateName, 0, 0f);
        }
        else if (activeWeapon == WeaponType.Revolver)
        {
            int needed = revolverMagazineSize - revolverCurrentAmmo;
            int loaded = Mathf.Min(needed, revolverReserveAmmo);
            revolverCurrentAmmo += loaded;
            revolverReserveAmmo -= loaded;
            if (revolverAnimator != null)
                revolverAnimator.Play(idleStateName, 0, 0f);
        }

        isReloading = false;

        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        pivot.localPosition = restPivotLocalPos;
        pivot.localRotation = restPivotLocalRot;
        if (magazineTransform != null)
            magazineTransform.localPosition = restMagLocalPos;

        UIManager.Instance?.SetReloadProgress(0f, false);
        RefreshAmmoHud();
    }

    private void FireRifleShot()
    {
        if (fpsCamera == null) return;

        if (!GameSettings.EffectiveInfiniteAmmo)
            currentAmmo--;
        RefreshAmmoHud();
        GameManager.Instance?.RegisterShotFired();
        AudioManager.Instance?.PlayGunshot();

        if (weaponAnimator != null)
        {
            weaponAnimator.speed = 1f;
            weaponAnimator.Play(shootStateName, 0, 0f);
        }

        if (characterAnimator != null)
            characterAnimator.SetTrigger("Shoot");

        float pivotScale = weaponAnimator != null ? 0.35f : 1f;
        currentRecoilOffset += new Vector3(Random.Range(-0.003f, 0.003f), kickUpY * pivotScale, kickBackZ * pivotScale);
        currentRecoilEuler += new Vector3(kickPitchX * pivotScale, Random.Range(-0.8f, 0.8f), Random.Range(-1.5f, 1.5f));
        mouseLook?.AddRecoil(1.35f, Random.Range(-0.45f, 0.45f));
        UIManager.Instance?.AddCrosshairBloom(10f);

        TriggerMuzzleFlash(muzzleFlashObject, muzzleLight, muzzleParticles);

        Ray ray = fpsCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool didHit = Physics.Raycast(ray, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore);
        Vector3 targetPoint = didHit ? hit.point : ray.GetPoint(maxRange);

        Vector3 startPoint = firePoint != null ? firePoint.position : fpsCamera.transform.position + fpsCamera.transform.forward * 0.4f;
        SpawnTracerAndBullet(startPoint, targetPoint);

        if (didHit)
            ApplyRaycastDamage(hit, -1f, false);
    }

    private void FireRevolverShot()
    {
        if (fpsCamera == null) return;

        if (!GameSettings.EffectiveInfiniteAmmo)
            revolverCurrentAmmo--;
        RefreshAmmoHud();
        GameManager.Instance?.RegisterShotFired();
        AudioManager.Instance?.PlayPistolShot();

        if (revolverAnimator != null)
        {
            revolverAnimator.speed = 1f;
            revolverAnimator.Play(shootStateName, 0, 0f);
        }

        if (characterAnimator != null)
            characterAnimator.SetTrigger("Shoot");

        // Strong Sheriff-style recoil kick
        float pivotScale = revolverAnimator != null ? 0.45f : 1.15f;
        currentRecoilOffset += new Vector3(Random.Range(-0.002f, 0.002f), kickUpY * 1.6f * pivotScale, kickBackZ * 1.25f * pivotScale);
        currentRecoilEuler += new Vector3(kickPitchX * 1.9f * pivotScale, Random.Range(-0.5f, 0.5f), Random.Range(-1.2f, 1.2f));
        mouseLook?.AddRecoil(2.8f, Random.Range(-0.55f, 0.55f));
        UIManager.Instance?.AddCrosshairBloom(16f);

        TriggerMuzzleFlash(revolverMuzzleFlash, revolverMuzzleLight, revolverMuzzleParticles);

        Ray ray = fpsCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool didHit = Physics.Raycast(ray, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore);
        Vector3 targetPoint = didHit ? hit.point : ray.GetPoint(maxRange);

        Vector3 startPoint = revolverFirePoint != null ? revolverFirePoint.position : fpsCamera.transform.position + fpsCamera.transform.forward * 0.35f;
        SpawnTracerAndBullet(startPoint, targetPoint);

        if (didHit)
            ApplyRaycastDamage(hit, revolverBodyDamage, false);
    }

    private void TriggerKnifeAttack(bool isHeavy)
    {
        if (knifeAnimator != null)
        {
            knifeAnimator.speed = 1f;
            if (isHeavy)
            {
                knifeAnimator.Play("HeavyStab", 0, 0f);
            }
            else
            {
                knifeSwingToggle = !knifeSwingToggle;
                knifeAnimator.Play(knifeSwingToggle ? "Slash1" : "Slash2", 0, 0f);
            }
        }

        if (isHeavy)
            AudioManager.Instance?.PlayKnifeHeavy();
        else
            AudioManager.Instance?.PlayKnifeSlash();

        currentRecoilOffset += isHeavy ? new Vector3(0f, -0.01f, 0.045f) : new Vector3(-0.012f, -0.006f, 0.025f);
        currentRecoilEuler += isHeavy ? new Vector3(3.5f, 0f, -2.5f) : new Vector3(1.5f, -3f, 2f);
        mouseLook?.AddRecoil(isHeavy ? 0.9f : 0.4f, isHeavy ? 0f : (knifeSwingToggle ? -0.6f : 0.6f));
        UIManager.Instance?.AddCrosshairBloom(isHeavy ? 12f : 7f);

        meleeHitIsHeavy = isHeavy;
        meleeHitTimer = isHeavy ? 0.18f : 0.11f;
        meleeHitPending = true;
    }

    private void PerformKnifeHitCheck(bool isHeavy)
    {
        if (fpsCamera == null) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        float range = isHeavy ? knifeHeavyRange : knifeLightRange;
        float damage = isHeavy ? knifeHeavyDamage : knifeLightDamage;
        Ray ray = fpsCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        bool didHit = Physics.Raycast(ray, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore);
        if (!didHit)
        {
            didHit = Physics.SphereCast(ray, 0.32f, out hit, range, hitMask, QueryTriggerInteraction.Ignore);
        }

        if (didHit)
        {
            GameManager.Instance?.RegisterShotFired();
            SpawnImpactSparks(hit.point, hit.normal);
            ApplyRaycastDamage(hit, damage, isHeavy);
        }
    }

    private void ApplyRaycastDamage(RaycastHit hit, float damageOverride, bool breakShieldInstant)
    {
        TargetHitbox hitbox = hit.collider.GetComponent<TargetHitbox>();
        if (hitbox != null)
        {
            hitbox.RegisterHit(hit.point, hit.normal, damageOverride, breakShieldInstant);
        }
        else
        {
            Target fallbackTarget = hit.collider.GetComponentInParent<Target>();
            if (fallbackTarget != null)
            {
                fallbackTarget.TakeHit(false, hit.point, hit.normal, damageOverride, breakShieldInstant);
            }
        }
    }

    private void TriggerMuzzleFlash(GameObject flashObj, Light flashLight, ParticleSystem ps)
    {
        muzzleFlashTimer = 0.045f;
        if (flashObj != null)
        {
            flashObj.SetActive(true);
            flashObj.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        if (flashLight != null)
            flashLight.enabled = true;

        if (ps != null)
            ps.Play();
    }

    private void SpawnTracerAndBullet(Vector3 start, Vector3 end)
    {
        if (horizontalBulletPrefab != null)
        {
            GameObject bulletObj = Instantiate(horizontalBulletPrefab, start, Quaternion.identity);
            BulletVisual bulletVis = bulletObj.GetComponent<BulletVisual>();
            if (bulletVis != null)
                bulletVis.Initialize(start, end);
        }

        StartCoroutine(ShowTracerLine(start, end));
    }

    private IEnumerator ShowTracerLine(Vector3 start, Vector3 end)
    {
        GameObject lineObj = new GameObject("ShotTracer");
        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = 0.024f;
        lr.endWidth = 0.008f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        if (tracerMaterial != null)
            lr.sharedMaterial = tracerMaterial;
        lr.startColor = new Color(1f, 0.88f, 0.45f, 0.95f);
        lr.endColor = new Color(1f, 0.65f, 0.2f, 0.25f);

        yield return new WaitForSeconds(0.05f);
        if (lineObj != null) Destroy(lineObj);
    }

    private void SpawnImpactSparks(Vector3 point, Vector3 normal)
    {
        if (impactSparksPrefab != null)
        {
            ParticleSystem ps = Instantiate(impactSparksPrefab, point + normal * 0.02f, Quaternion.LookRotation(normal));
            ps.Play();
            Destroy(ps.gameObject, 1.2f);
            return;
        }

        GameObject sparkObj = new GameObject("ImpactSpark");
        sparkObj.transform.position = point + normal * 0.02f;
        sparkObj.transform.rotation = Quaternion.LookRotation(normal);
        ParticleSystem burst = sparkObj.AddComponent<ParticleSystem>();
        burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = burst.main;
        main.playOnAwake = false;
        main.duration = 0.25f;
        main.loop = false;
        main.startLifetime = 0.18f;
        main.startSpeed = 4.5f;
        main.startSize = 0.08f;
        main.startColor = new Color(1f, 0.78f, 0.25f, 1f);
        main.gravityModifier = 0.4f;

        var emission = burst.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 8) });

        var shape = burst.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.04f;

        var renderer = sparkObj.GetComponent<ParticleSystemRenderer>();
        if (tracerMaterial != null)
            renderer.sharedMaterial = tracerMaterial;

        burst.Play();
        Destroy(sparkObj, 0.6f);
    }

    /// <summary>
    /// Adds reserve ammo from map crates for Rifle and (if unlocked) Revolver.
    /// </summary>
    public bool AddReserveAmmo(int amount)
    {
        bool addedAny = false;
        if (reserveAmmo < maxReserveAmmo)
        {
            reserveAmmo = Mathf.Min(maxReserveAmmo, reserveAmmo + amount);
            addedAny = true;
        }
        if (IsWeaponUnlocked(WeaponType.Revolver) && revolverReserveAmmo < revolverMaxReserve)
        {
            revolverReserveAmmo = Mathf.Min(revolverMaxReserve, revolverReserveAmmo + 6);
            addedAny = true;
        }

        if (!addedAny) return false;
        RefreshAmmoHud();
        return true;
    }

    public void RefreshAmmoHud()
    {
        int cur = activeWeapon == WeaponType.Revolver ? revolverCurrentAmmo : currentAmmo;
        int res = activeWeapon == WeaponType.Revolver ? revolverReserveAmmo : reserveAmmo;
        UIManager.Instance?.UpdateWeaponAmmo(activeWeapon, cur, res, isReloading, GameSettings.EffectiveInfiniteAmmo);
    }

    public void RefreshSlotsAndAmmoHud()
    {
        UIManager.Instance?.UpdateWeaponSlots(activeWeapon, unlockedWeapons[0], unlockedWeapons[1], unlockedWeapons[2]);
        RefreshAmmoHud();
    }

    /// <summary>
    /// Resets magazines, reserve pools, reload/melee state, and weapon pose for a new round.
    /// </summary>
    public void ResetWeapon(bool playEquipSfx = false, bool resetToRifle = true)
    {
        CacheRestTransforms();
        currentAmmo = magazineSize;
        reserveAmmo = startingReserveAmmo;
        revolverCurrentAmmo = revolverMagazineSize;
        revolverReserveAmmo = revolverStartingReserve;

        isReloading = false;
        reloadElapsed = 0f;
        meleeHitPending = false;
        equipLockTimer = 0f;
        nextTimeToFire = 0f;
        muzzleFlashTimer = 0f;
        stanceRollCurrent = 0f;
        currentRecoilOffset = Vector3.zero;
        currentRecoilEuler = Vector3.zero;

        DisableAllMuzzleFlashes();

        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        pivot.localPosition = restPivotLocalPos;
        pivot.localRotation = restPivotLocalRot;
        if (magazineTransform != null)
            magazineTransform.localPosition = restMagLocalPos;

        if (resetToRifle)
        {
            activeWeapon = WeaponType.Rifle;
            previousWeapon = WeaponType.Rifle;
        }
        else if (!IsWeaponUnlocked(activeWeapon))
        {
            activeWeapon = WeaponType.Rifle;
        }

        ApplyActiveWeaponVisibility();

        if (weaponAnimator != null)
        {
            weaponAnimator.SetBool("IsMoving", false);
            weaponAnimator.speed = 1f;
            weaponAnimator.Play(idleStateName, 0, 0f);
        }

        if (revolverAnimator != null && activeWeapon == WeaponType.Revolver)
        {
            revolverAnimator.SetBool("IsMoving", false);
            revolverAnimator.speed = 1f;
            revolverAnimator.Play(idleStateName, 0, 0f);
        }

        if (knifeAnimator != null && activeWeapon == WeaponType.Knife)
        {
            knifeAnimator.SetBool("IsMoving", false);
            knifeAnimator.speed = 1f;
            knifeAnimator.Play(idleStateName, 0, 0f);
        }

        if (characterAnimator != null)
        {
            characterAnimator.ResetTrigger("Shoot");
            characterAnimator.ResetTrigger("Reload");
            characterAnimator.Play("Idle", 0, 0f);
        }

        if (playEquipSfx)
        {
            if (activeWeapon == WeaponType.Revolver) AudioManager.Instance?.PlayPistolEquip();
            else if (activeWeapon == WeaponType.Knife) AudioManager.Instance?.PlayKnifeEquip();
            else AudioManager.Instance?.PlayWeaponEquip();
        }

        UIManager.Instance?.SetReloadProgress(0f, false);
        RefreshSlotsAndAmmoHud();
    }
}
