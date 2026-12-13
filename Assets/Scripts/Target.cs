using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls stylized combat targets: 1-shot headshots, 2-shot bodyshots, multi-tier respawning, and enemy return fire.
/// </summary>
public class Target : MonoBehaviour
{
    [Header("Health & Scoring")]
    public float maxHealth = 100f;
    public float bodyDamage = 50f;
    public float headDamage = 100f;
    public float respawnDelay = 1.2f;

    [Header("Enemy Return Fire")]
    public bool canShootBack = true;
    public float detectionRange = 28f;
    public float fireCooldownMin = 2.6f;
    public float fireCooldownMax = 4.6f;
    public float telegraphDuration = 0.75f;
    public LayerMask lineOfSightMask = ~0;
    public Transform muzzlePoint;
    public GameObject enemyProjectilePrefab;
    public Renderer telegraphRenderer;
    public Light telegraphLight;

    [Header("Difficulty, Shield & Death Fall")]
    public GameObject shieldVisual;
    public EnemyShieldVisual shieldController;
    public float maxShield = 50f;
    public float deathFallDuration = 0.65f;
    public float deathCorpseHoldDuration = 0.45f;
    public float strafeDistance = 1.65f;
    public float strafeSpeed = 1.6f;

    [Header("Visuals & Hitboxes")]
    public Transform visualRoot;
    public Renderer[] flashRenderers;
    public Collider[] hitColliders;
    public GameObject minimapBlip;
    public GameObject worldHealthBarRoot;
    public Image worldHealthFill;

    private static readonly HashSet<int> OccupiedSlots = new HashSet<int>();
    private static Transform[] sharedSpawnPoints;

    private float currentHealth;
    private float currentShield;
    private bool hasShieldEnabled;
    private bool canMoveEnabled;
    private bool isEliminated;
    private bool isDying;
    private float deathElapsed;
    private float deathRollDir;
    private int currentSlotIndex = -1;
    private float respawnTimer;
    private float hitFlashTimer;
    private float wobbleAngle;

    private Vector3 spawnAnchorPosition;
    private Vector3 strafeAxis = Vector3.right;
    private float currentStrafeOffset;
    private float strafeDir = 1f;

    private float nextFireTimer;
    private float telegraphTimer;
    private bool isTelegraphing;
    private Transform playerTarget;

    private Color[] baseColors;
    private Color[] baseEmissions;

    public static void SetSharedSpawnPoints(Transform[] spawnPoints)
    {
        sharedSpawnPoints = spawnPoints;
        OccupiedSlots.Clear();
    }

    void Awake()
    {
        CacheMaterialColors();
        if (shieldController == null && shieldVisual != null)
            shieldController = shieldVisual.GetComponent<EnemyShieldVisual>();
    }

    void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            playerTarget = playerObj.transform;

        currentHealth = maxHealth;
        UpdateHealthBar();
        ResetFireTimers();
    }

    private void CacheMaterialColors()
    {
        if (flashRenderers == null) return;
        baseColors = new Color[flashRenderers.Length];
        baseEmissions = new Color[flashRenderers.Length];

        for (int i = 0; i < flashRenderers.Length; i++)
        {
            if (flashRenderers[i] == null || flashRenderers[i].material == null) continue;
            Material mat = flashRenderers[i].material;
            baseColors[i] = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            baseEmissions[i] = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
        }
    }

    void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            SetTelegraphVisual(false, 0f);
            return;
        }

        if (isEliminated)
        {
            if (isDying)
            {
                deathElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(deathElapsed / Mathf.Max(0.05f, deathFallDuration));
                float fallT = t * t;
                if (visualRoot != null)
                {
                    visualRoot.localRotation = Quaternion.Euler(-90f * fallT, 0f, deathRollDir * fallT);
                    visualRoot.localPosition = new Vector3(0f, -0.06f * fallT, -0.12f * fallT);
                }

                if (deathElapsed >= deathFallDuration + deathCorpseHoldDuration)
                {
                    isDying = false;
                    if (visualRoot != null) visualRoot.gameObject.SetActive(false);
                }
            }

            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                RespawnAtFreeSlot();
            }
            return;
        }

        UpdateHitFeedback();
        UpdateStrafeMovement();
        FacePlayerHorizontally();
        UpdateWorldHealthBarRotation();
        UpdateReturnFire();
    }

    private void UpdateHitFeedback()
    {
        if (hitFlashTimer > 0f)
        {
            hitFlashTimer -= Time.deltaTime;
            if (hitFlashTimer <= 0f)
                RestoreMaterialColors();
        }

        if (wobbleAngle > 0.01f && visualRoot != null)
        {
            wobbleAngle = Mathf.Lerp(wobbleAngle, 0f, 12f * Time.deltaTime);
            visualRoot.localRotation = Quaternion.Euler(-wobbleAngle, 0f, 0f);
        }
    }

    private void UpdateStrafeMovement()
    {
        if (!canMoveEnabled || isEliminated) return;

        float step = strafeDir * strafeSpeed * Time.deltaTime;
        float nextOffset = currentStrafeOffset + step;
        if (Mathf.Abs(nextOffset) >= strafeDistance)
        {
            currentStrafeOffset = Mathf.Clamp(nextOffset, -strafeDistance, strafeDistance);
            strafeDir = -Mathf.Sign(currentStrafeOffset);
            return;
        }

        Vector3 moveDir = strafeAxis * Mathf.Sign(step);
        Vector3 candidatePos = spawnAnchorPosition + strafeAxis * nextOffset;

        // Reverse cleanly if encountering a wall or rooftop edge
        bool wallAhead = Physics.Raycast(transform.position + Vector3.up * 1.0f, moveDir, 0.7f, ~0, QueryTriggerInteraction.Ignore);
        bool groundAhead = Physics.Raycast(candidatePos + moveDir * 0.35f + Vector3.up * 0.5f, Vector3.down, 1.35f, ~0, QueryTriggerInteraction.Ignore);

        if (wallAhead || !groundAhead)
        {
            strafeDir *= -1f;
            return;
        }

        currentStrafeOffset = nextOffset;
        transform.position = candidatePos;
    }

    private void FacePlayerHorizontally()
    {
        if (playerTarget == null) return;
        Vector3 dir = playerTarget.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 5f * Time.deltaTime);
        }
    }

    private void UpdateWorldHealthBarRotation()
    {
        if (worldHealthBarRoot == null || !worldHealthBarRoot.activeSelf) return;
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            worldHealthBarRoot.transform.rotation = Quaternion.LookRotation(
                worldHealthBarRoot.transform.position - mainCam.transform.position);
        }
    }

    private void UpdateReturnFire()
    {
        if (!canShootBack || playerTarget == null || enemyProjectilePrefab == null || muzzlePoint == null)
            return;

        if (isTelegraphing)
        {
            telegraphTimer -= Time.deltaTime;
            float pulse = 1f - Mathf.Clamp01(telegraphTimer / telegraphDuration);
            SetTelegraphVisual(true, pulse);

            if (telegraphTimer <= 0f)
            {
                isTelegraphing = false;
                SetTelegraphVisual(false, 0f);
                FireAtPlayer();
                ResetFireTimers();
            }
            return;
        }

        nextFireTimer -= Time.deltaTime;
        if (nextFireTimer <= 0f)
        {
            if (HasLineOfSightToPlayer())
            {
                isTelegraphing = true;
                telegraphTimer = telegraphDuration;
            }
            else
            {
                nextFireTimer = 0.75f;
            }
        }
    }

    private bool HasLineOfSightToPlayer()
    {
        Vector3 eyePos = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.4f;
        Vector3 playerChest = playerTarget.position + Vector3.up * 1.35f;
        Vector3 toPlayer = playerChest - eyePos;
        float dist = toPlayer.magnitude;

        if (dist > detectionRange || dist < 0.5f) return false;

        if (Physics.Raycast(eyePos, toPlayer / dist, out RaycastHit hit, dist, lineOfSightMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<PlayerHealth>() != null)
                return true;
            return false;
        }

        return true;
    }

    private void FireAtPlayer()
    {
        if (playerTarget == null || enemyProjectilePrefab == null || muzzlePoint == null) return;

        Vector3 aimTarget = playerTarget.position + Vector3.up * 1.35f + new Vector3(
            Random.Range(-0.22f, 0.22f),
            Random.Range(-0.15f, 0.15f),
            Random.Range(-0.22f, 0.22f));

        Vector3 dir = (aimTarget - muzzlePoint.position).normalized;
        Instantiate(enemyProjectilePrefab, muzzlePoint.position, Quaternion.LookRotation(dir));
        AudioManager.Instance?.PlayEnemyShot();
    }

    /// <summary>
    /// Applies head (1-shot) or body (2-shot) raycast or melee damage to this target.
    /// </summary>
    public void TakeHit(bool isHeadshot, Vector3 hitPoint, Vector3 hitNormal, float damageOverride = -1f, bool breakShieldInstant = false)
    {
        if (isEliminated) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        int diff = GameSettings.EffectiveDifficulty;

        // Difficulty 1: every hit is an instant 1-shot elimination
        if (diff == 1)
        {
            currentHealth = 0f;
            GameManager.Instance?.RegisterShotHit(isHeadshot, true);
            Eliminate(isHeadshot);
            return;
        }

        // Difficulty 3 & 4: absorb hit onto active energy shield first
        if (currentShield > 0f)
        {
            float shieldDmg = breakShieldInstant ? currentShield : (damageOverride > 0f ? damageOverride : bodyDamage);
            currentShield = Mathf.Max(0f, currentShield - shieldDmg);
            TriggerShieldHitFlash();
            wobbleAngle = 10f;
            GameManager.Instance?.RegisterShotHit(false, false);

            if (currentShield <= 0f)
            {
                if (shieldController != null)
                    shieldController.TriggerShieldBreak(hitPoint);
                else if (shieldVisual != null)
                    shieldVisual.SetActive(false);

                AudioManager.Instance?.PlayShieldBreak();
            }
            else
            {
                shieldController?.TriggerHitReaction(hitPoint);
                AudioManager.Instance?.PlayBodyHit();
            }
            return;
        }

        float damage = damageOverride > 0f
            ? (isHeadshot ? Mathf.Max(headDamage, damageOverride) : damageOverride)
            : (isHeadshot ? headDamage : bodyDamage);
        currentHealth -= damage;
        bool eliminated = currentHealth <= 0f;

        GameManager.Instance?.RegisterShotHit(isHeadshot, eliminated);

        if (eliminated)
        {
            Eliminate(isHeadshot);
        }
        else
        {
            TriggerHitFlash(isHeadshot);
            wobbleAngle = 14f;
            UpdateHealthBar();
            AudioManager.Instance?.PlayBodyHit();
        }
    }

    private void Eliminate(bool isHeadshot)
    {
        isEliminated = true;
        isDying = true;
        deathElapsed = 0f;
        deathRollDir = Random.value < 0.5f ? -12f : 12f;
        isTelegraphing = false;
        SetTelegraphVisual(false, 0f);
        respawnTimer = deathFallDuration + deathCorpseHoldDuration + 0.35f;

        if (isHeadshot)
            AudioManager.Instance?.PlayHeadshot();
        else
            AudioManager.Instance?.PlayTargetEliminated();

        DisableCombatKeepVisualForFall();
        GameManager.Instance?.RegisterTargetEliminated(isHeadshot);
    }

    private void TriggerShieldHitFlash()
    {
        hitFlashTimer = 0.12f;
        if (flashRenderers == null) return;

        Color flash = new Color(0.25f, 0.85f, 1f);
        foreach (var r in flashRenderers)
        {
            if (r == null || r.material == null) continue;
            if (r.material.HasProperty("_BaseColor"))
                r.material.SetColor("_BaseColor", flash);
            if (r.material.HasProperty("_EmissionColor"))
            {
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", flash * 1.4f);
            }
        }
    }

    private void TriggerHitFlash(bool isHeadshot)
    {
        hitFlashTimer = 0.12f;
        if (flashRenderers == null) return;

        Color flash = isHeadshot ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.35f, 0.3f);
        foreach (var r in flashRenderers)
        {
            if (r == null || r.material == null) continue;
            if (r.material.HasProperty("_BaseColor"))
                r.material.SetColor("_BaseColor", flash);
            if (r.material.HasProperty("_EmissionColor"))
            {
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", flash * 1.4f);
            }
        }
    }

    private void RestoreMaterialColors()
    {
        if (flashRenderers == null || baseColors == null) return;

        for (int i = 0; i < flashRenderers.Length; i++)
        {
            if (flashRenderers[i] == null || flashRenderers[i].material == null) continue;
            if (flashRenderers[i].material.HasProperty("_BaseColor"))
                flashRenderers[i].material.SetColor("_BaseColor", baseColors[i]);
            if (flashRenderers[i].material.HasProperty("_EmissionColor"))
                flashRenderers[i].material.SetColor("_EmissionColor", baseEmissions[i]);
        }
    }

    private void SetTelegraphVisual(bool active, float pulse)
    {
        if (telegraphLight != null)
        {
            telegraphLight.enabled = active;
            telegraphLight.intensity = active ? Mathf.Lerp(1.5f, 4.5f, pulse) : 0f;
        }

        if (telegraphRenderer != null && telegraphRenderer.material != null)
        {
            Color col = active ? Color.Lerp(new Color(1f, 0.45f, 0.1f), Color.red, pulse) * 2.5f : new Color(0.5f, 0.1f, 0.1f);
            if (telegraphRenderer.material.HasProperty("_EmissionColor"))
            {
                telegraphRenderer.material.EnableKeyword("_EMISSION");
                telegraphRenderer.material.SetColor("_EmissionColor", col);
            }
        }
    }

    private void UpdateHealthBar()
    {
        if (worldHealthBarRoot != null)
            worldHealthBarRoot.SetActive(!isEliminated && currentHealth < maxHealth);

        if (worldHealthFill != null)
            worldHealthFill.fillAmount = Mathf.Clamp01(currentHealth / maxHealth);
    }

    private void DisableCombatKeepVisualForFall()
    {
        if (minimapBlip != null) minimapBlip.SetActive(false);
        if (shieldController != null) shieldController.SetShieldActive(false);
        else if (shieldVisual != null) shieldVisual.SetActive(false);
        if (worldHealthBarRoot != null) worldHealthBarRoot.SetActive(false);

        if (hitColliders != null)
        {
            foreach (var col in hitColliders)
            {
                if (col != null) col.enabled = false;
            }
        }
    }

    private void SetTargetActiveVisuals(bool active)
    {
        if (visualRoot != null) visualRoot.gameObject.SetActive(active);
        if (minimapBlip != null) minimapBlip.SetActive(active);
        if (shieldController != null) shieldController.SetShieldActive(active && currentShield > 0f);
        else if (shieldVisual != null) shieldVisual.SetActive(active && currentShield > 0f);

        if (hitColliders != null)
        {
            foreach (var col in hitColliders)
            {
                if (col != null) col.enabled = active;
            }
        }

        UpdateHealthBar();
    }

    private void RespawnAtFreeSlot()
    {
        if (sharedSpawnPoints == null || sharedSpawnPoints.Length == 0)
        {
            ResetAtCurrentPosition();
            AudioManager.Instance?.PlayEnemySpawnAt(transform.position);
            return;
        }

        List<int> candidates = new List<int>();
        for (int i = 0; i < sharedSpawnPoints.Length; i++)
        {
            if (i != currentSlotIndex && !OccupiedSlots.Contains(i))
                candidates.Add(i);
        }

        if (candidates.Count == 0)
        {
            for (int i = 0; i < sharedSpawnPoints.Length; i++)
            {
                if (!OccupiedSlots.Contains(i))
                    candidates.Add(i);
            }
        }

        if (candidates.Count > 0)
        {
            if (currentSlotIndex >= 0)
                OccupiedSlots.Remove(currentSlotIndex);

            int chosen = candidates[Random.Range(0, candidates.Count)];
            currentSlotIndex = chosen;
            OccupiedSlots.Add(chosen);
            transform.position = sharedSpawnPoints[chosen].position;
        }

        ResetAtCurrentPosition();
        AudioManager.Instance?.PlayEnemySpawnAt(transform.position);
    }

    private void ResetAtCurrentPosition()
    {
        currentHealth = maxHealth;
        isEliminated = false;
        isDying = false;
        deathElapsed = 0f;
        isTelegraphing = false;
        hitFlashTimer = 0f;
        wobbleAngle = 0f;

        spawnAnchorPosition = transform.position;
        currentStrafeOffset = 0f;
        strafeDir = Random.value < 0.5f ? -1f : 1f;
        if (playerTarget != null)
        {
            Vector3 toPlayer = playerTarget.position - spawnAnchorPosition;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f)
                strafeAxis = Vector3.Cross(Vector3.up, toPlayer.normalized).normalized;
        }
        else
        {
            strafeAxis = transform.right;
            strafeAxis.y = 0f;
            if (strafeAxis.sqrMagnitude < 0.01f) strafeAxis = Vector3.right;
            strafeAxis.Normalize();
        }

        if (visualRoot != null)
        {
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
        }

        ApplyDifficultyRules(true);
        RestoreMaterialColors();
        SetTelegraphVisual(false, 0f);
        SetTargetActiveVisuals(true);
        ResetFireTimers();
    }

    /// <summary>
    /// Applies current effective difficulty rules (return fire, shields, strafing).
    /// </summary>
    public void ApplyDifficultyRules(bool resetShield = false)
    {
        int diff = GameSettings.EffectiveDifficulty;
        canShootBack = diff >= 2;
        bool wantShield = diff >= 3;
        canMoveEnabled = diff >= 4;

        if (!wantShield)
        {
            currentShield = 0f;
            hasShieldEnabled = false;
        }
        else if (resetShield || !hasShieldEnabled)
        {
            currentShield = maxShield;
            hasShieldEnabled = true;
        }

        if (shieldController == null && shieldVisual != null)
            shieldController = shieldVisual.GetComponent<EnemyShieldVisual>();

        bool showShield = !isEliminated && currentShield > 0f;
        if (shieldController != null)
            shieldController.SetShieldActive(showShield);
        else if (shieldVisual != null)
            shieldVisual.SetActive(showShield);

        if (!canShootBack && isTelegraphing)
        {
            isTelegraphing = false;
            SetTelegraphVisual(false, 0f);
        }
    }

    private void ResetFireTimers()
    {
        nextFireTimer = Random.Range(fireCooldownMin, fireCooldownMax);
        telegraphTimer = 0f;
        isTelegraphing = false;
    }

    /// <summary>
    /// Places the target on a deterministic starting spawn slot when a new round begins.
    /// </summary>
    public void ResetForNewRound(int assignedSlot)
    {
        if (sharedSpawnPoints != null && assignedSlot >= 0 && assignedSlot < sharedSpawnPoints.Length)
        {
            currentSlotIndex = assignedSlot;
            OccupiedSlots.Add(assignedSlot);
            transform.position = sharedSpawnPoints[assignedSlot].position;
        }

        ResetAtCurrentPosition();
    }
}
