using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Applies subtle, non-destructive height-based and spatial-hash plaster/stone tint variation
/// across environment meshes using MaterialPropertyBlock.
/// Breaks up flat single-atlas architecture without modifying shared materials or enemy silhouettes.
/// Disabling the component clears every MaterialPropertyBlock cleanly.
/// </summary>
public class HeightBasedPlasterVariation : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    [Header("Target Environment")]
    [Tooltip("Root Transform holding static map geometry. Searches for 'Environment' if unassigned.")]
    public Transform environmentRoot;

    [Header("Height Gradient & Subtle Per-Prop Variance")]
    [Tooltip("Slightly cooler grounded stone tint applied near ground level.")]
    public Color lowStoneTint = new Color(0.91f, 0.93f, 0.96f, 1f);

    [Tooltip("Slightly warmer sunlit plaster tint applied toward upper walls and rooftops.")]
    public Color highPlasterTint = new Color(1.04f, 1.00f, 0.95f, 1f);

    public float minHeight = 0f;
    public float maxHeight = 6.5f;

    [Tooltip("Gentle +/- brightness/warmth variation per mesh to break up repetitive modular blocks.")]
    [Range(0f, 0.12f)]
    public float subtlePerPropVariance = 0.035f;

    private readonly List<MeshRenderer> affectedRenderers = new List<MeshRenderer>();
    private MaterialPropertyBlock propertyBlock;

    void OnEnable()
    {
        if (environmentRoot == null)
        {
            GameObject env = GameObject.Find("Environment");
            if (env != null) environmentRoot = env.transform;
        }

        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        ApplyVariation();
    }

    void OnDisable()
    {
        ClearVariation();
    }

    /// <summary>
    /// Iterates environment MeshRenderers and applies a height-interpolated _BaseColor tint
    /// blended with each prop's original material color and a deterministic position hash.
    /// </summary>
    public void ApplyVariation()
    {
        ClearVariation();
        if (environmentRoot == null) return;

        int minimapLayer = LayerMask.NameToLayer("MinimapOnly");
        MeshRenderer[] renderers = environmentRoot.GetComponentsInChildren<MeshRenderer>(true);

        foreach (MeshRenderer mr in renderers)
        {
            if (mr == null || mr.sharedMaterial == null) continue;
            if (mr.gameObject.layer == minimapLayer) continue;

            // Never tint combat targets, ammo pickups, or player objects.
            if (mr.GetComponentInParent<Target>() != null ||
                mr.GetComponentInParent<AmmoPickup>() != null ||
                mr.GetComponentInParent<PlayerController>() != null)
            {
                continue;
            }

            float centerY = mr.bounds.center.y;
            float heightT = Mathf.InverseLerp(minHeight, maxHeight, centerY);
            Color gradientTint = Color.Lerp(lowStoneTint, highPlasterTint, heightT);

            float hash = DeterministicHash(mr.bounds.center);
            float variance = 1f + (hash * 2f - 1f) * subtlePerPropVariance;

            Color baseMatColor = Color.white;
            if (mr.sharedMaterial.HasProperty(BaseColorId))
                baseMatColor = mr.sharedMaterial.GetColor(BaseColorId);
            else if (mr.sharedMaterial.HasProperty(LegacyColorId))
                baseMatColor = mr.sharedMaterial.GetColor(LegacyColorId);

            Color finalColor = new Color(
                baseMatColor.r * gradientTint.r * variance,
                baseMatColor.g * gradientTint.g * variance,
                baseMatColor.b * gradientTint.b * variance,
                baseMatColor.a);

            propertyBlock.Clear();
            propertyBlock.SetColor(BaseColorId, finalColor);
            propertyBlock.SetColor(LegacyColorId, finalColor);
            mr.SetPropertyBlock(propertyBlock);
            affectedRenderers.Add(mr);
        }
    }

    /// <summary>
    /// Clears all runtime MaterialPropertyBlock overrides so every mesh reverts to its exact shared material.
    /// </summary>
    public void ClearVariation()
    {
        for (int i = 0; i < affectedRenderers.Count; i++)
        {
            if (affectedRenderers[i] != null)
                affectedRenderers[i].SetPropertyBlock(null);
        }
        affectedRenderers.Clear();
    }

    /// <summary>
    /// Produces a stable pseudo-random [0..1] value from a world-space position.
    /// </summary>
    private static float DeterministicHash(Vector3 pos)
    {
        float dot = pos.x * 12.9898f + pos.y * 78.233f + pos.z * 37.719f;
        float s = Mathf.Sin(dot) * 43758.5453f;
        return s - Mathf.Floor(s);
    }
}
