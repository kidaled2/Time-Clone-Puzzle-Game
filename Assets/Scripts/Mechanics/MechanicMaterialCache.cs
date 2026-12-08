using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shares one tinted runtime material per (base material, colour, emission) so doors and plates
/// of the same variant stay SRP Batcher compatible instead of each using a MaterialPropertyBlock.
/// </summary>
public static class MechanicMaterialCache
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private static readonly Dictionary<(int, Color, Color), Material> Materials =
        new Dictionary<(int, Color, Color), Material>();

    private static readonly Dictionary<Material, Material> TintedToBase = new Dictionary<Material, Material>();

    /// <summary>
    /// Returns the shared tint of <paramref name="material"/>. Passing a material this cache already
    /// tinted re-tints from its original base, so variants can change without stacking copies.
    /// Keywords are inherited from the base material unchanged, so the look matches the old property blocks.
    /// </summary>
    public static Material Get(Material material, Color color, Color emission)
    {
        if (material == null)
        {
            return null;
        }

        Material baseMaterial = TintedToBase.TryGetValue(material, out Material original) && original != null
            ? original
            : material;

        var key = (baseMaterial.GetInstanceID(), color, emission);
        if (Materials.TryGetValue(key, out Material tinted) && tinted != null)
        {
            return tinted;
        }

        tinted = new Material(baseMaterial)
        {
            name = baseMaterial.name + " (Tinted)",
            hideFlags = HideFlags.DontSave
        };
        tinted.SetColor(BaseColorId, color);
        tinted.SetColor(ColorId, color);
        tinted.SetColor(EmissionColorId, emission);

        Materials[key] = tinted;
        TintedToBase[tinted] = baseMaterial;
        return tinted;
    }
}
