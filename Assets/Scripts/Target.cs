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
    private bool isEliminated;
    private int currentSlotIndex = -1;
    private float respawnTimer;
    private float hitFlashTimer;
    private float wobbleAngle;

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
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                RespawnAtFreeSlot();
            }
            return;
        }

        UpdateHitFeedback();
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
    /// Applies head (1-shot) or body (2-shot) raycast damage to this target.
    /// </summary>
    public void TakeHit(bool isHeadshot, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (isEliminated) return;
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying) return;

        float damage = isHeadshot ? headDamage : bodyDamage;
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
        isTelegraphing = false;
        SetTelegraphVisual(false, 0f);
        respawnTimer = respawnDelay;

        if (isHeadshot)
            AudioManager.Instance?.PlayHeadshot();
        else
            AudioManager.Instance?.PlayTargetEliminated();

        SetTargetActiveVisuals(false);
        GameManager.Instance?.RegisterTargetEliminated(isHeadshot);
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

    private void SetTargetActiveVisuals(bool active)
    {
        if (visualRoot != null) visualRoot.gameObject.SetActive(active);
        if (minimapBlip != null) minimapBlip.SetActive(active);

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
        isTelegraphing = false;
        hitFlashTimer = 0f;
        wobbleAngle = 0f;
        if (visualRoot != null) visualRoot.localRotation = Quaternion.identity;
        RestoreMaterialColors();
        SetTelegraphVisual(false, 0f);
        SetTargetActiveVisuals(true);
        ResetFireTimers();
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
