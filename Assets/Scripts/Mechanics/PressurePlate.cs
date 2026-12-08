using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PressurePlate : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private string plateId = "Plate_1";

    [Header("Visual Variant")]
    [SerializeField] private MechanicColorVariant colorVariant = MechanicColorVariant.Cyan;
    [SerializeField] private bool deriveVariantFromId = true;

    [Header("Visual Renderers")]
    [SerializeField] private MeshRenderer plateRenderer;
    [SerializeField] private MeshRenderer baseRenderer;
    [SerializeField] private MeshRenderer[] accentRenderers;
    [SerializeField] private MeshRenderer glowRenderer;

    [Header("Press")]
    [Tooltip("How far the surface sinks when pressed, in the plate's local units.")]
    [SerializeField] private float pressDepth = 0.28f;

    [Header("Door Pairing")]
    [SerializeField] private SlidingDoor pairedDoor;

    public bool IsActivated { get; private set; }
    public string PlateId => plateId;

    private readonly HashSet<string> actorsOnPlate = new HashSet<string>();
    private Coroutine colorCoroutine;
    private Color currentSurfaceColor;
    private MaterialPropertyBlock propertyBlock;
    private Transform surfaceTransform;
    private Vector3 surfaceRestPosition;

    private void Awake()
    {
        if (deriveVariantFromId)
        {
            colorVariant = MechanicColorPalette.InferFromId(plateId);
        }

        if (plateRenderer == null)
        {
            Transform surface = transform.Find("Plate_Surface");
            plateRenderer = surface != null ? surface.GetComponent<MeshRenderer>() : GetComponent<MeshRenderer>();
        }

        if (baseRenderer == null)
        {
            baseRenderer = GetComponent<MeshRenderer>();
        }

        if (glowRenderer == null)
        {
            Transform glow = transform.Find("Plate_Glow");
            if (glow != null)
            {
                glowRenderer = glow.GetComponent<MeshRenderer>();
            }
        }

        if (plateRenderer != null && plateRenderer.transform != transform)
        {
            surfaceTransform = plateRenderer.transform;
            surfaceRestPosition = surfaceTransform.localPosition;
        }

        if (accentRenderers == null || accentRenderers.Length == 0)
        {
            accentRenderers = GetNamedRenderers("Accent");
        }

        if (pairedDoor != null)
        {
            pairedDoor.SetVariant(colorVariant);
        }

        ApplyStaticVisuals();
        SetSurfaceColor(MechanicColorPalette.GetPlateInactiveColor(colorVariant));
    }

    private void OnTriggerEnter(Collider other)
    {
        IActorTag actor = other.GetComponent<IActorTag>();
        if (actor == null)
        {
            return;
        }

        actorsOnPlate.Add(actor.ActorId);
        EvaluateState();
    }

    private void OnTriggerExit(Collider other)
    {
        IActorTag actor = other.GetComponent<IActorTag>();
        if (actor == null)
        {
            return;
        }

        actorsOnPlate.Remove(actor.ActorId);
        EvaluateState();
    }

    private void EvaluateState()
    {
        bool shouldBeActive = actorsOnPlate.Count > 0;
        if (shouldBeActive == IsActivated)
        {
            return;
        }

        IsActivated = shouldBeActive;

        if (IsActivated && VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayPressurePlateActivate(transform.position, MechanicColorPalette.GetAccent(colorVariant));
        }

        if (pairedDoor != null)
        {
            if (IsActivated)
            {
                pairedDoor.Open();
            }
            else
            {
                pairedDoor.Close();
            }
        }

        if (plateRenderer == null)
        {
            return;
        }

        if (colorCoroutine != null)
        {
            StopCoroutine(colorCoroutine);
        }

        Color target = IsActivated
            ? MechanicColorPalette.GetPlateActiveColor(colorVariant)
            : MechanicColorPalette.GetPlateInactiveColor(colorVariant);

        colorCoroutine = StartCoroutine(LerpColor(target));
    }

    private IEnumerator LerpColor(Color target)
    {
        if (plateRenderer == null)
        {
            yield break;
        }

        Color start = currentSurfaceColor;
        float startDepth = GetSurfaceDepth();
        float targetDepth = IsActivated ? pressDepth : 0f;
        SetGlow(IsActivated);
        float elapsed = 0f;
        const float duration = 0.2f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            SetAnimatedSurfaceColor(Color.Lerp(start, target, t));
            SetSurfaceDepth(Mathf.Lerp(startDepth, targetDepth, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }

        SetSurfaceDepth(targetDepth);
        SetSurfaceColor(target);
        colorCoroutine = null;
    }

    private float GetSurfaceDepth()
    {
        return surfaceTransform != null ? surfaceRestPosition.y - surfaceTransform.localPosition.y : 0f;
    }

    private void SetSurfaceDepth(float depth)
    {
        if (surfaceTransform != null)
        {
            surfaceTransform.localPosition = surfaceRestPosition - new Vector3(0f, depth, 0f);
        }
    }

    /// <summary>Soft additive square under the pressed plate, tinted with the mechanic colour.</summary>
    private void SetGlow(bool visible)
    {
        if (glowRenderer == null)
        {
            return;
        }

        if (visible)
        {
            Color tint = MechanicColorPalette.GetAccent(colorVariant);
            tint.a = 0.85f;
            glowRenderer.sharedMaterial = MechanicMaterialCache.Get(glowRenderer.sharedMaterial, tint, Color.black);
        }

        glowRenderer.enabled = visible;
    }

    private MeshRenderer[] GetNamedRenderers(string namePart)
    {
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        var matches = new System.Collections.Generic.List<MeshRenderer>();

        foreach (MeshRenderer renderer in renderers)
        {
            if (renderer.gameObject.name.Contains(namePart))
            {
                matches.Add(renderer);
            }
        }

        return matches.ToArray();
    }

    private void ApplyStaticVisuals()
    {
        SetRendererColor(baseRenderer, MechanicColorPalette.GetFrameColor(), false);

        Color accent = MechanicColorPalette.GetAccent(colorVariant);
        if (accentRenderers == null)
        {
            return;
        }

        foreach (MeshRenderer renderer in accentRenderers)
        {
            SetRendererColor(renderer, accent, true);
        }
    }

    private void SetSurfaceColor(Color color)
    {
        currentSurfaceColor = color;
        if (plateRenderer != null)
        {
            // Resting colours use the shared tinted material; drop the temporary fade override.
            plateRenderer.SetPropertyBlock(null);
        }

        SetRendererColor(plateRenderer, color, true);
    }

    /// <summary>Per-frame colour during the 0.2 s fade, kept on a property block so no material is created per frame.</summary>
    private void SetAnimatedSurfaceColor(Color color)
    {
        currentSurfaceColor = color;
        if (plateRenderer == null)
        {
            return;
        }

        propertyBlock ??= new MaterialPropertyBlock();
        plateRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        propertyBlock.SetColor(EmissionColorId, GetEmission(color, true));
        plateRenderer.SetPropertyBlock(propertyBlock);
    }

    private static void SetRendererColor(MeshRenderer renderer, Color color, bool emissive)
    {
        if (renderer == null)
        {
            return;
        }

        renderer.sharedMaterial = MechanicMaterialCache.Get(renderer.sharedMaterial, color, GetEmission(color, emissive));
    }

    private static Color GetEmission(Color color, bool emissive)
    {
        Color emissionColor = emissive ? color * 0.5f : Color.black;
        emissionColor.a = 1f;
        return emissionColor;
    }

    /// <summary>
    /// Restores the plate to its default inactive state.
    /// </summary>
    public void ResetPlate()
    {
        actorsOnPlate.Clear();
        IsActivated = false;

        if (colorCoroutine != null)
        {
            StopCoroutine(colorCoroutine);
            colorCoroutine = null;
        }

        ApplyStaticVisuals();
        SetSurfaceDepth(0f);
        SetGlow(false);
        SetSurfaceColor(MechanicColorPalette.GetPlateInactiveColor(colorVariant));
    }
}
