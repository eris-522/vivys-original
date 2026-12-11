using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Enhances the AK-47 first-person viewmodel with crisp metal-vs-wood PBR response at runtime.
/// Generates a _MetallicGlossMap (R = metallic, A = smoothness) by inspecting the weapon's albedo texture
/// via a temporary RenderTexture blit, giving dark steel receivers clean specular highlights while keeping
/// warm wooden furniture naturally matte—without editing shared asset files on disk.
/// </summary>
public class WeaponMaterialPolish : MonoBehaviour
{
    [Header("Target Weapon Renderers")]
    [Tooltip("Weapon MeshRenderers to polish. Auto-discovers MeshRenderers under this transform if empty.")]
    public Renderer[] targetRenderers;

    [Header("Metal vs. Wood PBR Contrast")]
    [Range(0f, 1f)]
    public float metalMetallic = 0.76f;

    [Range(0f, 1f)]
    public float metalSmoothness = 0.62f;

    [Range(0f, 1f)]
    public float woodMetallic = 0.02f;

    [Range(0f, 1f)]
    public float woodSmoothness = 0.28f;

    private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly List<Texture2D> runtimeMasks = new List<Texture2D>();

    void OnEnable()
    {
        if (targetRenderers == null || targetRenderers.Length == 0)
            targetRenderers = GetComponentsInChildren<MeshRenderer>(true);

        ApplyWeaponPolish();
    }

    void OnDisable()
    {
        RestoreOriginalMaterials();
    }

    void OnDestroy()
    {
        CleanupRuntimeAssets();
    }

    /// <summary>
    /// Creates polished runtime material instances with a derived metal/wood _MetallicGlossMap
    /// while caching original shared materials so disabling cleanly reverts.
    /// </summary>
    public void ApplyWeaponPolish()
    {
        RestoreOriginalMaterials();
        CleanupRuntimeAssets();
        if (targetRenderers == null) return;

        var materialCache = new Dictionary<Material, Material>();

        foreach (Renderer rend in targetRenderers)
        {
            if (rend == null) continue;
            // Skip First-Person Arms or MuzzleFlash primitives—only polish gun meshes.
            if (rend.name.Contains("Muzzle") || rend.name.StartsWith("Left") || rend.name.StartsWith("Right"))
                continue;

            Material[] sharedMats = rend.sharedMaterials;
            if (sharedMats == null || sharedMats.Length == 0) continue;

            originalMaterials[rend] = sharedMats;
            Material[] newMats = new Material[sharedMats.Length];

            for (int i = 0; i < sharedMats.Length; i++)
            {
                Material src = sharedMats[i];
                if (src == null)
                {
                    newMats[i] = null;
                    continue;
                }

                if (!materialCache.TryGetValue(src, out Material polished))
                {
                    polished = CreatePolishedMaterialInstance(src);
                    materialCache[src] = polished;
                    runtimeMaterials.Add(polished);
                }

                newMats[i] = polished;
            }

            rend.sharedMaterials = newMats;
        }
    }

    /// <summary>
    /// Clones a weapon material into memory, upgrades it to URP Lit if needed, and assigns the
    /// procedural metal/wood MetallicGlossMap so wood stays satin-matte and steel picks up crisp highlights.
    /// </summary>
    private Material CreatePolishedMaterialInstance(Material source)
    {
        Material inst = new Material(source);
        inst.name = source.name + "_RuntimePolish";

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Texture albedo = inst.HasProperty("_BaseMap") ? inst.GetTexture("_BaseMap") : null;
        if (albedo == null && inst.HasProperty("_MainTex"))
            albedo = inst.GetTexture("_MainTex");

        // Ensure standard URP Lit workflow for clean metallic/smoothness contrast if shader was custom.
        if (urpLit != null && inst.shader != urpLit)
        {
            inst.shader = urpLit;
            if (albedo != null && inst.HasProperty("_BaseMap"))
                inst.SetTexture("_BaseMap", albedo);
        }

        Texture2D mask = albedo != null ? BuildMetallicSmoothnessMask(albedo) : null;
        if (mask != null)
        {
            runtimeMasks.Add(mask);
            inst.SetTexture("_MetallicGlossMap", mask);
            inst.EnableKeyword("_METALLICSPECGLOSSMAP");
            inst.SetFloat("_Metallic", 1f);
            inst.SetFloat("_Smoothness", 1f);
        }
        else
        {
            inst.SetFloat("_Metallic", metalMetallic);
            inst.SetFloat("_Smoothness", metalSmoothness);
        }

        if (inst.HasProperty("_SpecularHighlights")) inst.SetFloat("_SpecularHighlights", 1f);
        if (inst.HasProperty("_EnvironmentReflections")) inst.SetFloat("_EnvironmentReflections", 1f);

        return inst;
    }

    /// <summary>
    /// Reads the weapon albedo via a temporary RenderTexture blit (works on non-readable textures)
    /// and classifies warm wooden furniture vs. cool steel/receiver pixels into R (Metallic) and A (Smoothness).
    /// </summary>
    private Texture2D BuildMetallicSmoothnessMask(Texture sourceAlbedo)
    {
        int width = Mathf.Clamp(sourceAlbedo.width, 64, 512);
        int height = Mathf.Clamp(sourceAlbedo.height, 64, 512);

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture tempRT = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(sourceAlbedo, tempRT);
        RenderTexture.active = tempRT;

        Texture2D scratch = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        scratch.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        scratch.Apply(false, false);

        RenderTexture.active = prevActive;
        RenderTexture.ReleaseTemporary(tempRT);

        Color32[] srcPixels = scratch.GetPixels32();
        Destroy(scratch);

        Color32[] maskPixels = new Color32[srcPixels.Length];
        for (int i = 0; i < srcPixels.Length; i++)
        {
            float r = srcPixels[i].r / 255f;
            float g = srcPixels[i].g / 255f;
            float b = srcPixels[i].b / 255f;

            // Warm brown/amber wood hues have noticeably higher red than blue and moderate brightness.
            bool isWood = (r - b) > 0.08f && r > g * 0.95f && r > 0.18f;
            float m = isWood ? woodMetallic : metalMetallic;
            float s = isWood ? woodSmoothness : metalSmoothness;

            byte mByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(m) * 255f);
            byte sByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(s) * 255f);
            maskPixels[i] = new Color32(mByte, mByte, mByte, sByte);
        }

        Texture2D maskTex = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        {
            name = sourceAlbedo.name + "_MetallicSmoothness",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        maskTex.SetPixels32(maskPixels);
        maskTex.Apply(false, true);
        return maskTex;
    }

    /// <summary>
    /// Restores the original shared materials on every renderer.
    /// </summary>
    public void RestoreOriginalMaterials()
    {
        foreach (var kv in originalMaterials)
        {
            if (kv.Key != null)
                kv.Key.sharedMaterials = kv.Value;
        }
        originalMaterials.Clear();
    }

    private void CleanupRuntimeAssets()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);
        }
        runtimeMaterials.Clear();

        for (int i = 0; i < runtimeMasks.Count; i++)
        {
            if (runtimeMasks[i] != null) Destroy(runtimeMasks[i]);
        }
        runtimeMasks.Clear();
    }
}
