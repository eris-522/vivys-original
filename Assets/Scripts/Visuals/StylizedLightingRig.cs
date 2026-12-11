using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Configures stylized-3D desert shooter lighting at runtime:
/// - Warm golden-sun directional light at an angled key direction for crisp architectural silhouettes.
/// - Cool slate-blue trilight ambient fill so shadowed faces stay rich and readable instead of flat grey/brown.
/// - Subtle warm linear distance fog to separate background rooftops from near-field enemy targets.
/// Non-destructive and easily reversible: disabling this component restores the original light and RenderSettings.
/// </summary>
public class StylizedLightingRig : MonoBehaviour
{
    [Header("Key Sun Light")]
    [Tooltip("Primary directional light. Auto-discovered in the active scene if left unassigned.")]
    public Light sunLight;

    [Tooltip("Euler angle of the sun key light for strong diagonal shadows across desert cover.")]
    public Vector3 sunEulerAngles = new Vector3(44f, -36f, 0f);

    [Tooltip("Warm golden key light color.")]
    public Color sunColor = new Color(1.0f, 0.90f, 0.72f);

    [Tooltip("Sun key intensity balanced against cool sky fill so highlights don't clip.")]
    [Range(0.5f, 3.0f)]
    public float sunIntensity = 1.45f;

    [Header("Cool Slate-Blue Shadow Fill (Trilight Ambient)")]
    [Tooltip("Upper hemisphere cool sky bounce.")]
    public Color ambientSkyColor = new Color(0.58f, 0.72f, 0.88f);

    [Tooltip("Horizon/shadow fill tint (cool slate-blue) giving stylized warm/cool contrast.")]
    public Color ambientEquatorColor = new Color(0.38f, 0.48f, 0.62f);

    [Tooltip("Deep ground bounce fill inside corners and beneath crates.")]
    public Color ambientGroundColor = new Color(0.24f, 0.29f, 0.37f);

    [Header("Atmospheric Desert Fog")]
    public bool configureFog = true;
    public Color fogColor = new Color(0.84f, 0.76f, 0.64f);
    public float fogStartDistance = 28f;
    public float fogEndDistance = 105f;

    private bool hasCachedOriginals;
    private Quaternion origSunRot;
    private Color origSunColor;
    private float origSunIntensity;
    private AmbientMode origAmbientMode;
    private Color origAmbientSky;
    private Color origAmbientEquator;
    private Color origAmbientGround;
    private bool origFogEnabled;
    private FogMode origFogMode;
    private Color origFogColor;
    private float origFogStart;
    private float origFogEnd;

    void OnEnable()
    {
        if (sunLight == null)
            sunLight = FindPrimaryDirectionalLight();

        CacheOriginalLighting();
        ApplyLighting();
    }

    void OnDisable()
    {
        RestoreOriginalLighting();
    }

    /// <summary>
    /// Locates the first active directional light in the scene if none was assigned in the Inspector.
    /// </summary>
    private static Light FindPrimaryDirectionalLight()
    {
        foreach (Light candidate in FindObjectsByType<Light>())
        {
            if (candidate != null && candidate.type == LightType.Directional && candidate.enabled)
                return candidate;
        }
        return null;
    }

    /// <summary>
    /// Snapshots original Directional Light and RenderSettings values once so disabling reverts cleanly.
    /// </summary>
    private void CacheOriginalLighting()
    {
        if (hasCachedOriginals) return;

        if (sunLight != null)
        {
            origSunRot = sunLight.transform.rotation;
            origSunColor = sunLight.color;
            origSunIntensity = sunLight.intensity;
        }

        origAmbientMode = RenderSettings.ambientMode;
        origAmbientSky = RenderSettings.ambientSkyColor;
        origAmbientEquator = RenderSettings.ambientEquatorColor;
        origAmbientGround = RenderSettings.ambientGroundColor;
        origFogEnabled = RenderSettings.fog;
        origFogMode = RenderSettings.fogMode;
        origFogColor = RenderSettings.fogColor;
        origFogStart = RenderSettings.fogStartDistance;
        origFogEnd = RenderSettings.fogEndDistance;
        hasCachedOriginals = true;
    }

    /// <summary>
    /// Applies warm golden key light, cool slate-blue trilight shadow fill, and atmospheric depth fog.
    /// </summary>
    public void ApplyLighting()
    {
        if (sunLight != null)
        {
            sunLight.transform.rotation = Quaternion.Euler(sunEulerAngles);
            sunLight.color = sunColor;
            sunLight.intensity = sunIntensity;
            sunLight.shadows = LightShadows.Soft;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambientSkyColor;
        RenderSettings.ambientEquatorColor = ambientEquatorColor;
        RenderSettings.ambientGroundColor = ambientGroundColor;

        if (configureFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStartDistance;
            RenderSettings.fogEndDistance = fogEndDistance;
        }
    }

    /// <summary>
    /// Restores the scene's original Directional Light and RenderSettings values.
    /// </summary>
    public void RestoreOriginalLighting()
    {
        if (!hasCachedOriginals) return;

        if (sunLight != null)
        {
            sunLight.transform.rotation = origSunRot;
            sunLight.color = origSunColor;
            sunLight.intensity = origSunIntensity;
        }

        RenderSettings.ambientMode = origAmbientMode;
        RenderSettings.ambientSkyColor = origAmbientSky;
        RenderSettings.ambientEquatorColor = origAmbientEquator;
        RenderSettings.ambientGroundColor = origAmbientGround;
        RenderSettings.fog = origFogEnabled;
        RenderSettings.fogMode = origFogMode;
        RenderSettings.fogColor = origFogColor;
        RenderSettings.fogStartDistance = origFogStart;
        RenderSettings.fogEndDistance = origFogEnd;
    }
}
