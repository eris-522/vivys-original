using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles raycast-based assault rifle firing, reserve-pool reloading, muzzle/tracer VFX, weapon recoil, and reload animations.
/// </summary>
public class WeaponController : MonoBehaviour
{
    [Header("Firing Settings")]
    public float fireRate = 0.14f;
    public float maxRange = 200f;
    public LayerMask hitMask = ~0;

    [Header("Ammo & Reserve Pool")]
    public int magazineSize = 38;
    public int startingReserveAmmo = 38;
    public int maxReserveAmmo = 152;
    public float reloadTime = 1.85f;

    [Header("Weapon Animator")]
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

    private int currentAmmo;
    private int reserveAmmo;
    private bool isReloading;
    private float reloadElapsed;
    private bool playedMagDraw;
    private bool playedMagIn;
    private bool playedCharge;
    private float nextTimeToFire;
    private float emptyClickCooldown;
    private float muzzleFlashTimer;
    private float bobTimer;

    private Vector3 restPivotLocalPos;
    private Quaternion restPivotLocalRot;
    private Vector3 restMagLocalPos;
    private bool restCached;

    private Vector3 currentRecoilOffset;
    private Vector3 currentRecoilEuler;

    public int CurrentAmmo => currentAmmo;
    public int ReserveAmmo => reserveAmmo;
    public bool IsReloading => isReloading;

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
        UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, isReloading, GameSettings.InfiniteAmmo);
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
            if (weaponAnimator != null) weaponAnimator.SetBool("IsMoving", false);
            RecoverWeaponPose();
            return;
        }

        if (emptyClickCooldown > 0f)
            emptyClickCooldown -= Time.deltaTime;

        if (isReloading)
        {
            UpdateReloadAnimation();
            return;
        }

        UpdateWeaponPose();

        if (Keyboard.current == null || Mouse.current == null) return;

        if (Keyboard.current.rKey.wasPressedThisFrame && !GameSettings.InfiniteAmmo && currentAmmo < magazineSize && reserveAmmo > 0)
        {
            StartReload();
            return;
        }

        if (Mouse.current.leftButton.isPressed && Time.time >= nextTimeToFire)
        {
            if (GameSettings.InfiniteAmmo || currentAmmo > 0)
            {
                nextTimeToFire = Time.time + fireRate;
                FireRaycastShot();
            }
            else if (reserveAmmo > 0)
            {
                StartReload();
            }
            else if (emptyClickCooldown <= 0f)
            {
                emptyClickCooldown = 0.35f;
                AudioManager.Instance?.PlayEmptyClick();
                UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, false, GameSettings.InfiniteAmmo);
            }
        }
    }

    private void UpdateMuzzleFlashTimer()
    {
        if (muzzleFlashTimer <= 0f) return;

        muzzleFlashTimer -= Time.deltaTime;
        if (muzzleFlashTimer <= 0f)
        {
            if (muzzleFlashObject != null) muzzleFlashObject.SetActive(false);
            if (muzzleLight != null) muzzleLight.enabled = false;
        }
    }

    private void UpdateWeaponPose()
    {
        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        currentRecoilOffset = Vector3.Lerp(currentRecoilOffset, Vector3.zero, recoilReturnSpeed * Time.deltaTime);
        currentRecoilEuler = Vector3.Lerp(currentRecoilEuler, Vector3.zero, recoilReturnSpeed * Time.deltaTime);

        Vector3 bobOffset = Vector3.zero;
        bool isMoving = playerController != null && playerController.IsMoving;
        if (weaponAnimator != null)
            weaponAnimator.SetBool("IsMoving", isMoving);

        if (isMoving)
        {
            bobTimer += Time.deltaTime * 11f;
            bobOffset = new Vector3(Mathf.Cos(bobTimer * 0.5f) * 0.008f, Mathf.Abs(Mathf.Sin(bobTimer)) * 0.01f, 0f);
        }
        else
        {
            bobTimer = 0f;
        }

        pivot.localPosition = restPivotLocalPos + currentRecoilOffset + bobOffset;
        pivot.localRotation = restPivotLocalRot * Quaternion.Euler(currentRecoilEuler);
    }

    private void RecoverWeaponPose()
    {
        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        pivot.localPosition = Vector3.Lerp(pivot.localPosition, restPivotLocalPos, 10f * Time.unscaledDeltaTime);
        pivot.localRotation = Quaternion.Slerp(pivot.localRotation, restPivotLocalRot, 10f * Time.unscaledDeltaTime);
    }

    private void StartReload()
    {
        if (isReloading || currentAmmo >= magazineSize || reserveAmmo <= 0) return;

        isReloading = true;
        reloadElapsed = 0f;
        playedMagDraw = false;
        playedMagIn = false;
        playedCharge = false;

        if (weaponAnimator != null)
        {
            weaponAnimator.SetBool("IsMoving", false);
            weaponAnimator.speed = 1f;
            weaponAnimator.Play(reloadStateName, 0, 0f);
        }

        if (characterAnimator != null)
        {
            characterAnimator.ResetTrigger("Shoot");
            characterAnimator.SetTrigger("Reload");
        }

        AudioManager.Instance?.PlayReloadMagOut();
        UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, true, GameSettings.InfiniteAmmo);
        UIManager.Instance?.SetReloadProgress(0f, true);
    }

    private void UpdateReloadAnimation()
    {
        reloadElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(reloadElapsed / reloadTime);
        UIManager.Instance?.SetReloadProgress(t, true);

        if (!playedMagDraw && t >= 0.30f)
        {
            playedMagDraw = true;
            AudioManager.Instance?.PlayReloadMagDraw();
        }
        if (!playedMagIn && t >= 0.60f)
        {
            playedMagIn = true;
            AudioManager.Instance?.PlayReloadMagIn();
        }
        if (!playedCharge && t >= 0.80f)
        {
            playedCharge = true;
            AudioManager.Instance?.PlayReloadCharge();
        }

        if (weaponAnimator != null)
        {
            RecoverWeaponPose();
        }
        else
        {
            Transform pivot = weaponPivot != null ? weaponPivot : transform;

            // Fallback procedural 3-phase reload when no Animator is attached
            float tiltWeight;
            float magDrop;

            if (t < 0.28f)
            {
                float p = t / 0.28f;
                tiltWeight = Mathf.SmoothStep(0f, 1f, p);
                magDrop = Mathf.SmoothStep(0f, 1f, p);
            }
            else if (t < 0.72f)
            {
                tiltWeight = 1f;
                magDrop = 1f;
            }
            else
            {
                float p = (t - 0.72f) / 0.28f;
                tiltWeight = Mathf.SmoothStep(1f, 0f, p);
                magDrop = Mathf.SmoothStep(1f, 0f, p);
            }

            Vector3 reloadPosOffset = new Vector3(-0.04f, -0.07f, -0.02f) * tiltWeight;
            Vector3 reloadRotOffset = new Vector3(18f, 8f, -24f) * tiltWeight;

            pivot.localPosition = restPivotLocalPos + reloadPosOffset;
            pivot.localRotation = restPivotLocalRot * Quaternion.Euler(reloadRotOffset);

            if (magazineTransform != null)
                magazineTransform.localPosition = restMagLocalPos + new Vector3(0f, -0.24f * magDrop, 0f);
        }

        if (t >= 1f)
        {
            CompleteReload();
        }
    }

    private void CompleteReload()
    {
        int needed = magazineSize - currentAmmo;
        int loaded = Mathf.Min(needed, reserveAmmo);
        currentAmmo += loaded;
        reserveAmmo -= loaded;
        isReloading = false;

        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        pivot.localPosition = restPivotLocalPos;
        pivot.localRotation = restPivotLocalRot;
        if (magazineTransform != null)
            magazineTransform.localPosition = restMagLocalPos;

        if (weaponAnimator != null)
            weaponAnimator.Play(idleStateName, 0, 0f);

        UIManager.Instance?.SetReloadProgress(0f, false);
        UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, false, GameSettings.InfiniteAmmo);
    }

    private void FireRaycastShot()
    {
        if (fpsCamera == null) return;

        if (!GameSettings.InfiniteAmmo)
            currentAmmo--;
        UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, false, GameSettings.InfiniteAmmo);
        GameManager.Instance?.RegisterShotFired();
        AudioManager.Instance?.PlayGunshot();

        if (weaponAnimator != null)
        {
            weaponAnimator.speed = 1f;
            weaponAnimator.Play(shootStateName, 0, 0f);
        }

        if (characterAnimator != null)
        {
            characterAnimator.SetTrigger("Shoot");
        }

        // Trigger weapon + camera recoil + crosshair bloom
        float pivotScale = weaponAnimator != null ? 0.35f : 1f;
        currentRecoilOffset += new Vector3(Random.Range(-0.003f, 0.003f), kickUpY * pivotScale, kickBackZ * pivotScale);
        currentRecoilEuler += new Vector3(kickPitchX * pivotScale, Random.Range(-0.8f, 0.8f), Random.Range(-1.5f, 1.5f));
        mouseLook?.AddRecoil(1.35f, Random.Range(-0.45f, 0.45f));
        UIManager.Instance?.AddCrosshairBloom(10f);

        TriggerMuzzleFlash();

        Ray ray = fpsCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool didHit = Physics.Raycast(ray, out RaycastHit hit, maxRange, hitMask, QueryTriggerInteraction.Ignore);
        Vector3 targetPoint = didHit ? hit.point : ray.GetPoint(maxRange);

        Vector3 startPoint = firePoint != null ? firePoint.position : fpsCamera.transform.position + fpsCamera.transform.forward * 0.4f;
        SpawnTracerAndBullet(startPoint, targetPoint);

        if (didHit)
        {
            SpawnImpactSparks(hit.point, hit.normal);

            TargetHitbox hitbox = hit.collider.GetComponent<TargetHitbox>();
            if (hitbox != null)
            {
                hitbox.RegisterHit(hit.point, hit.normal);
            }
            else
            {
                Target fallbackTarget = hit.collider.GetComponentInParent<Target>();
                if (fallbackTarget != null)
                {
                    fallbackTarget.TakeHit(false, hit.point, hit.normal);
                }
            }
        }
    }

    private void TriggerMuzzleFlash()
    {
        muzzleFlashTimer = 0.045f;
        if (muzzleFlashObject != null)
        {
            muzzleFlashObject.SetActive(true);
            muzzleFlashObject.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        if (muzzleLight != null)
            muzzleLight.enabled = true;

        if (muzzleParticles != null)
            muzzleParticles.Play();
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
    /// Adds reserve ammo from map crates; returns false if reserve is already full.
    /// </summary>
    public bool AddReserveAmmo(int amount)
    {
        if (reserveAmmo >= maxReserveAmmo) return false;
        reserveAmmo = Mathf.Min(maxReserveAmmo, reserveAmmo + amount);
        UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, isReloading, GameSettings.InfiniteAmmo);
        return true;
    }

    /// <summary>
    /// Resets magazine, reserve pool, reload animation, and weapon pose for a new round.
    /// </summary>
    public void ResetWeapon(bool playEquipSfx = false)
    {
        CacheRestTransforms();
        currentAmmo = magazineSize;
        reserveAmmo = startingReserveAmmo;
        isReloading = false;
        reloadElapsed = 0f;
        playedMagDraw = false;
        playedMagIn = false;
        playedCharge = false;
        nextTimeToFire = 0f;
        muzzleFlashTimer = 0f;
        currentRecoilOffset = Vector3.zero;
        currentRecoilEuler = Vector3.zero;

        if (muzzleFlashObject != null) muzzleFlashObject.SetActive(false);
        if (muzzleLight != null) muzzleLight.enabled = false;

        Transform pivot = weaponPivot != null ? weaponPivot : transform;
        pivot.localPosition = restPivotLocalPos;
        pivot.localRotation = restPivotLocalRot;
        if (magazineTransform != null)
            magazineTransform.localPosition = restMagLocalPos;

        if (weaponAnimator != null)
        {
            weaponAnimator.SetBool("IsMoving", false);
            weaponAnimator.speed = 1f;
            weaponAnimator.Play(idleStateName, 0, 0f);
        }

        if (characterAnimator != null)
        {
            characterAnimator.ResetTrigger("Shoot");
            characterAnimator.ResetTrigger("Reload");
            characterAnimator.Play("Idle", 0, 0f);
        }

        if (playEquipSfx)
            AudioManager.Instance?.PlayWeaponEquip();

        UIManager.Instance?.SetReloadProgress(0f, false);
        UIManager.Instance?.UpdateAmmo(currentAmmo, reserveAmmo, false, GameSettings.InfiniteAmmo);
    }
}
