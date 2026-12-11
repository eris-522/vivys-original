using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Creates and manages a modular runtime URP Global Volume for crisp stylized-3D visuals:
/// - ACES Tonemapping for filmic highlight roll-off without washing out sunlit sand or dark weapon metal.
/// - Restrained Bloom (high threshold, low intensity) so muzzle flashes & visors pop without blurring targets.
/// - Subtle Color Adjustments & Split Toning reinforcing cool shadows and warm sunlit highlights.
/// - Enables Post-Processing + SMAA on the target camera and cleanly reverts when disabled.
/// </summary>
public class StylizedPostProcessController : MonoBehaviour
{
    [Header("Camera & Volume")]
    [Tooltip("Main gameplay camera. Defaults to Camera.main if unassigned.")]
    public Camera targetCamera;

    [Tooltip("Enables clean Subpixel Morphological Anti-Aliasing (SMAA) on the camera.")]
    public bool enableSmaaAntialiasing = true;

    [Tooltip("Priority above default scene volumes so this stylized profile takes effect cleanly.")]
    public float volumePriority = 10f;

    [Header("Tonemapping & Restrained Bloom")]
    public bool useAcesTonemapping = true;

    [Tooltip("High threshold protects bright desert walls and preserves enemy silhouette contrast.")]
    public float bloomThreshold = 1.15f;

    [Range(0f, 1f)]
    public float bloomIntensity = 0.18f;

    [Range(0f, 1f)]
    public float bloomScatter = 0.58f;

    [Header("Color Adjustments & Split Toning")]
    [Range(-1f, 1f)]
    public float postExposure = 0.05f;

    [Range(-30f, 30f)]
    public float contrast = 8f;

    [Range(-30f, 30f)]
    public float saturation = 6f;

    [Tooltip("Cool slate shadow tint paired with warm golden highlights.")]
    public Color splitShadowTint = new Color(0.42f, 0.53f, 0.68f);

    public Color splitHighlightTint = new Color(1.0f, 0.94f, 0.84f);

    [Range(-50f, 50f)]
    public float splitBalance = -8f;

    private Volume runtimeVolume;
    private VolumeProfile runtimeProfile;
    private UniversalAdditionalCameraData cameraData;
    private bool hasCachedCameraState;
    private bool origRenderPostProcessing;
    private AntialiasingMode origAntialiasing;

    void OnEnable()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        EnableCameraPostProcessing();
        EnsureRuntimeVolume();
        ApplyPostProcessSettings();

        if (runtimeVolume != null)
            runtimeVolume.enabled = true;
    }

    void OnDisable()
    {
        if (runtimeVolume != null)
            runtimeVolume.enabled = false;

        RestoreCameraState();
    }

    void OnDestroy()
    {
        if (runtimeProfile != null)
            Destroy(runtimeProfile);
    }

    /// <summary>
    /// Ensures URP Post-Processing and optional SMAA are enabled on the target camera.
    /// </summary>
    private void EnableCameraPostProcessing()
    {
        if (targetCamera == null) return;

        cameraData = targetCamera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData == null) return;

        if (!hasCachedCameraState)
        {
            origRenderPostProcessing = cameraData.renderPostProcessing;
            origAntialiasing = cameraData.antialiasing;
            hasCachedCameraState = true;
        }

        cameraData.renderPostProcessing = true;
        if (enableSmaaAntialiasing)
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
    }

    /// <summary>
    /// Restores the camera's original post-processing and anti-aliasing settings on disable.
    /// </summary>
    private void RestoreCameraState()
    {
        if (!hasCachedCameraState || cameraData == null) return;

        cameraData.renderPostProcessing = origRenderPostProcessing;
        cameraData.antialiasing = origAntialiasing;
    }

    /// <summary>
    /// Creates an isolated runtime Global Volume and VolumeProfile so shared asset files stay untouched.
    /// </summary>
    private void EnsureRuntimeVolume()
    {
        if (runtimeVolume == null)
        {
            runtimeVolume = GetComponent<Volume>();
            if (runtimeVolume == null)
                runtimeVolume = gameObject.AddComponent<Volume>();
        }

        runtimeVolume.isGlobal = true;
        runtimeVolume.priority = volumePriority;
        runtimeVolume.weight = 1f;

        if (runtimeProfile == null)
            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

        runtimeVolume.sharedProfile = runtimeProfile;
    }

    /// <summary>
    /// Populates ACES Tonemapping, restrained Bloom, ColorAdjustments, and SplitToning on the runtime profile.
    /// </summary>
    public void ApplyPostProcessSettings()
    {
        if (runtimeProfile == null) return;

        if (!runtimeProfile.TryGet(out Tonemapping tonemap))
            tonemap = runtimeProfile.Add<Tonemapping>(true);
        tonemap.active = true;
        tonemap.mode.Override(useAcesTonemapping ? TonemappingMode.ACES : TonemappingMode.None);

        if (!runtimeProfile.TryGet(out Bloom bloom))
            bloom = runtimeProfile.Add<Bloom>(true);
        bloom.active = true;
        bloom.threshold.Override(bloomThreshold);
        bloom.intensity.Override(bloomIntensity);
        bloom.scatter.Override(bloomScatter);
        bloom.highQualityFiltering.Override(true);

        if (!runtimeProfile.TryGet(out ColorAdjustments colorAdj))
            colorAdj = runtimeProfile.Add<ColorAdjustments>(true);
        colorAdj.active = true;
        colorAdj.postExposure.Override(postExposure);
        colorAdj.contrast.Override(contrast);
        colorAdj.saturation.Override(saturation);

        if (!runtimeProfile.TryGet(out SplitToning splitToning))
            splitToning = runtimeProfile.Add<SplitToning>(true);
        splitToning.active = true;
        splitToning.shadows.Override(splitShadowTint);
        splitToning.highlights.Override(splitHighlightTint);
        splitToning.balance.Override(splitBalance);
    }
}
