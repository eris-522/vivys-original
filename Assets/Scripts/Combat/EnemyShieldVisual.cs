using UnityEngine;

/// <summary>
/// Manages the enemy's stylized URP energy shield visuals, collider activation, impact ripple flashes,
/// and shatter feedback when shield HP is depleted.
/// Uses MaterialPropertyBlock so each enemy flashes independently without allocating per-enemy materials.
/// </summary>
public class EnemyShieldVisual : MonoBehaviour
{
    private static readonly int HitPointId = Shader.PropertyToID("_HitPoint");
    private static readonly int HitIntensityId = Shader.PropertyToID("_HitIntensity");
    private static readonly int PulseIntensityId = Shader.PropertyToID("_PulseIntensity");

    [Header("Shield Components")]
    public Renderer shieldRenderer;
    public Collider shieldCollider;

    [Header("Hit & Shatter Feedback")]
    [Tooltip("Duration in seconds for the localized impact flash and scale punch to decay.")]
    public float hitDecaySpeed = 4.8f;

    [Tooltip("Brief uniform scale multiplier applied when absorbing a bullet hit.")]
    public float hitScalePunch = 1.045f;

    public Color shatterSparkColor = new Color(0.28f, 0.90f, 1.0f, 1f);

    private MaterialPropertyBlock propertyBlock;
    private Vector3 restLocalScale;
    private Vector3 lastHitPoint;
    private float hitIntensity;
    private float pulseIntensity;
    private bool cachedScale;

    /// <summary>
    /// Caches components, rest scale, and initializes the MaterialPropertyBlock cleanly.
    /// </summary>
    void Awake()
    {
        if (shieldRenderer == null)
            shieldRenderer = GetComponent<Renderer>();

        if (shieldCollider == null)
            shieldCollider = GetComponent<Collider>();

        restLocalScale = transform.localScale;
        cachedScale = true;
        propertyBlock = new MaterialPropertyBlock();
    }

    /// <summary>
    /// Animates impact flash decay and spring-back scale recovery while the shield is active.
    /// </summary>
    void Update()
    {
        if (hitIntensity <= 0.001f && pulseIntensity <= 0.001f)
            return;

        hitIntensity = Mathf.Max(0f, hitIntensity - hitDecaySpeed * Time.deltaTime);
        pulseIntensity = Mathf.Max(0f, pulseIntensity - (hitDecaySpeed * 0.75f) * Time.deltaTime);

        if (cachedScale)
            transform.localScale = Vector3.Lerp(transform.localScale, restLocalScale, 14f * Time.deltaTime);

        ApplyShaderProperties();
    }

    /// <summary>
    /// Enables or disables the shield mesh and hit collider together.
    /// </summary>
    public void SetShieldActive(bool active)
    {
        if (!cachedScale)
        {
            restLocalScale = transform.localScale;
            cachedScale = true;
        }

        if (!active)
            ResetShieldVisual();

        gameObject.SetActive(active);
        if (shieldCollider != null)
            shieldCollider.enabled = active;
    }

    /// <summary>
    /// Flashes the energy shield brightly around the exact world-space impact coordinate
    /// and triggers a subtle elastic expansion pulse.
    /// </summary>
    public void TriggerHitReaction(Vector3 worldHitPoint)
    {
        lastHitPoint = worldHitPoint;
        hitIntensity = 1.35f;
        pulseIntensity = 0.85f;

        if (cachedScale)
            transform.localScale = restLocalScale * hitScalePunch;

        ApplyShaderProperties();
    }

    /// <summary>
    /// Emits a brief cyan energy shatter burst at the breaking point and disables the shield cleanly.
    /// </summary>
    public void TriggerShieldBreak(Vector3 worldHitPoint)
    {
        SpawnShatterBurst(worldHitPoint);
        SetShieldActive(false);
    }

    /// <summary>
    /// Clears any residual impact flash and restores resting transform scale.
    /// </summary>
    public void ResetShieldVisual()
    {
        hitIntensity = 0f;
        pulseIntensity = 0f;
        if (cachedScale)
            transform.localScale = restLocalScale;
        ApplyShaderProperties();
    }

    /// <summary>
    /// Pushes runtime hit-point and flash intensities via MaterialPropertyBlock.
    /// </summary>
    private void ApplyShaderProperties()
    {
        if (shieldRenderer == null) return;
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        shieldRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetVector(HitPointId, new Vector4(lastHitPoint.x, lastHitPoint.y, lastHitPoint.z, 1f));
        propertyBlock.SetFloat(HitIntensityId, hitIntensity);
        propertyBlock.SetFloat(PulseIntensityId, pulseIntensity);
        shieldRenderer.SetPropertyBlock(propertyBlock);
    }

    /// <summary>
    /// Spawns a self-destroying burst of translucent energy shards when the shield breaks.
    /// </summary>
    private void SpawnShatterBurst(Vector3 worldPos)
    {
        GameObject burstObj = new GameObject("ShieldShatterVFX");
        burstObj.transform.position = worldPos;

        ParticleSystem ps = burstObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 0.35f;
        main.loop = false;
        main.startLifetime = 0.28f;
        main.startSpeed = 4.2f;
        main.startSize = 0.09f;
        main.startColor = shatterSparkColor;
        main.gravityModifier = 0.35f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        ParticleSystemRenderer pr = burstObj.GetComponent<ParticleSystemRenderer>();
        if (shieldRenderer != null && shieldRenderer.sharedMaterial != null)
            pr.sharedMaterial = shieldRenderer.sharedMaterial;

        ps.Play();
        Destroy(burstObj, 0.75f);
    }
}
