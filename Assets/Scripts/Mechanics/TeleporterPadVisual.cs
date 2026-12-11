using UnityEngine;

/// <summary>
/// Look of a <see cref="TeleporterPad"/>. Shape and motion carry the state, colour is one violet for every pad:
/// Ready = open three-blade iris turning slowly with rising motes; Occupied = iris open and still, base glow at
/// half; Closed (twin busy) = the blades meet in the middle as a star cap, nothing moves. A teleport flashes both
/// pads (scale pulse and a short light column); a refused step makes the closed pad pulse and the cap shiver.
/// A box resting on the pad shows a thin ring at its base. Glow and column fades swap shared tinted materials
/// (MechanicMaterialCache, quantised steps) instead of property blocks, so the pad stays SRP Batcher compatible
/// and allocates nothing per frame once each step has been seen. The iris blades and the motes are each drawn
/// by one MergedPartsMesh. Meshes and materials come from TeleporterArtBuilder.
/// </summary>
[RequireComponent(typeof(TeleporterPad))]
public class TeleporterPadVisual : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private const float GlowStep = 0.05f;
    private const float AlphaStep = 1f / 12f;

    [Header("Parts")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Renderer glowRenderer;
    [SerializeField] private Renderer circleFrameRenderer;
    [SerializeField] private Renderer squareFrameRenderer;
    [SerializeField] private Transform iris;
    [SerializeField] private Transform[] irisBlades = new Transform[3];
    [SerializeField] private Renderer cargoRingRenderer;
    [SerializeField] private Transform column;
    [SerializeField] private Renderer columnRenderer;
    [SerializeField] private Transform[] motes = new Transform[0];

    [Header("Motion")]
    [SerializeField] private float irisSpinDegreesPerSecond = 30f;
    [SerializeField] private float irisOpenRadius = 0.16f;
    [SerializeField] private float irisCloseDuration = 0.2f;
    [SerializeField] private float glowReady = 1f;
    [SerializeField] private float glowOccupied = 0.5f;
    [SerializeField] private float glowClosed = 0.3f;
    [SerializeField] private float flashDuration = 0.2f;
    [SerializeField] private float flashScale = 1.15f;
    [SerializeField] private float columnDuration = 0.35f;
    [SerializeField] private float columnHeight = 1.4f;
    [SerializeField] private float blockedPulseDuration = 0.2f;
    [SerializeField] private float moteRiseHeight = 0.6f;
    [SerializeField] private float moteCycleSeconds = 1.6f;

    private TeleporterPad pad;
    private Material glowBaseMaterial;
    private Material columnBaseMaterial;
    private int glowStepShown = int.MinValue;
    private int columnStepShown = int.MinValue;
    private Color glowColor;
    private Color columnColor;
    private float irisAngle;
    private float closeAmount;
    private float glowLevel = 1f;
    private float flashStartTime = -1f;
    private float blockedStartTime = -1f;
    private Vector3 rootRestScale = Vector3.one;

    private void Awake()
    {
        pad = GetComponent<TeleporterPad>();
        glowBaseMaterial = glowRenderer != null ? glowRenderer.sharedMaterial : null;
        columnBaseMaterial = columnRenderer != null ? columnRenderer.sharedMaterial : null;
        if (visualRoot != null)
        {
            rootRestScale = visualRoot.localScale;
        }

        glowColor = glowRenderer != null && glowRenderer.sharedMaterial != null
            ? glowRenderer.sharedMaterial.GetColor(BaseColorId)
            : TeleporterPad.Violet;
        columnColor = columnRenderer != null && columnRenderer.sharedMaterial != null
            ? columnRenderer.sharedMaterial.GetColor(BaseColorId)
            : TeleporterPad.Violet;

        ApplyShape();
        if (column != null)
        {
            column.gameObject.SetActive(false);
        }

        if (cargoRingRenderer != null)
        {
            cargoRingRenderer.enabled = false;
        }
    }

    private void OnEnable()
    {
        if (pad == null)
        {
            pad = GetComponent<TeleporterPad>();
        }

        pad.Teleported += HandleTeleported;
        pad.BlockedAttempt += HandleBlocked;
        pad.StateChanged += HandleStateChanged;
    }

    private void OnDisable()
    {
        pad.Teleported -= HandleTeleported;
        pad.BlockedAttempt -= HandleBlocked;
        pad.StateChanged -= HandleStateChanged;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (pad == null)
        {
            pad = GetComponent<TeleporterPad>();
        }

        ApplyShape();
    }
#endif

    private void ApplyShape()
    {
        if (pad == null)
        {
            return;
        }

        bool circle = pad.Shape == PadShape.Circle;
        if (circleFrameRenderer != null)
        {
            circleFrameRenderer.enabled = circle;
        }

        if (squareFrameRenderer != null)
        {
            squareFrameRenderer.enabled = !circle;
        }
    }

    private void HandleTeleported(TeleporterPad source)
    {
        flashStartTime = Time.time;
        if (column != null)
        {
            column.gameObject.SetActive(true);
        }
    }

    private void HandleBlocked(TeleporterPad source)
    {
        blockedStartTime = Time.time;
    }

    private void HandleStateChanged(TeleporterPad source)
    {
        if (cargoRingRenderer != null)
        {
            cargoRingRenderer.enabled = pad.HasBox;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        PadState state = pad.State;

        // Iris: open while Ready/Occupied, closed into a star cap while the twin is busy.
        float closeTarget = state == PadState.Closed ? 1f : 0f;
        closeAmount = Mathf.MoveTowards(closeAmount, closeTarget, dt / Mathf.Max(0.01f, irisCloseDuration));
        if (state == PadState.Ready)
        {
            irisAngle = Mathf.Repeat(irisAngle + irisSpinDegreesPerSecond * dt, 360f);
        }

        float shiver = 0f;
        float pulse = 1f;
        if (blockedStartTime >= 0f)
        {
            float t = (Time.time - blockedStartTime) / blockedPulseDuration;
            if (t >= 1f)
            {
                blockedStartTime = -1f;
            }
            else
            {
                shiver = Mathf.Sin(t * Mathf.PI * 6f) * 10f * (1f - t);
                pulse = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
            }
        }

        UpdateIris(shiver);

        float flash = 1f;
        if (flashStartTime >= 0f)
        {
            float t = (Time.time - flashStartTime) / flashDuration;
            if (t < 1f)
            {
                flash = 1f + Mathf.Sin(t * Mathf.PI) * (flashScale - 1f);
            }

            UpdateColumn(Time.time - flashStartTime);
        }

        if (visualRoot != null)
        {
            visualRoot.localScale = rootRestScale * (flash * pulse);
        }

        float glowTarget = state == PadState.Ready ? glowReady : state == PadState.Occupied ? glowOccupied : glowClosed;
        if (flashStartTime >= 0f && Time.time - flashStartTime < flashDuration)
        {
            glowTarget = 1.6f;
        }

        glowLevel = Mathf.MoveTowards(glowLevel, glowTarget, dt * 4f);
        int glowStep = Mathf.RoundToInt(glowLevel / GlowStep);
        if (glowRenderer != null && glowBaseMaterial != null && glowStep != glowStepShown)
        {
            glowStepShown = glowStep;
            Color tint = glowColor * (glowStep * GlowStep);
            tint.a = glowColor.a;
            glowRenderer.sharedMaterial = MechanicMaterialCache.Get(glowBaseMaterial, tint, Color.black);
        }

        UpdateMotes(state == PadState.Ready);
    }

    private void UpdateIris(float shiverDegrees)
    {
        if (iris != null)
        {
            iris.localRotation = Quaternion.Euler(0f, irisAngle + shiverDegrees * closeAmount, 0f);
        }

        if (irisBlades == null)
        {
            return;
        }

        float radius = Mathf.Lerp(irisOpenRadius, 0f, closeAmount);
        for (int i = 0; i < irisBlades.Length; i++)
        {
            Transform blade = irisBlades[i];
            if (blade == null)
            {
                continue;
            }

            float angle = i * 120f;
            float rad = angle * Mathf.Deg2Rad;
            blade.localPosition = new Vector3(Mathf.Sin(rad) * radius, blade.localPosition.y, Mathf.Cos(rad) * radius);
            // Open: tangent to the circle (a broken triangle). Closed: radial bars crossing in the middle (a star).
            blade.localRotation = Quaternion.Euler(0f, angle + Mathf.Lerp(0f, 90f, closeAmount), 0f);
        }
    }

    private void UpdateColumn(float age)
    {
        if (column == null)
        {
            flashStartTime = age >= flashDuration ? -1f : flashStartTime;
            return;
        }

        float t = age / columnDuration;
        if (t >= 1f)
        {
            column.gameObject.SetActive(false);
            if (age >= flashDuration)
            {
                flashStartTime = -1f;
            }

            return;
        }

        float rise = 1f - (1f - t) * (1f - t);
        column.localScale = new Vector3(1f, Mathf.Max(0.01f, rise * columnHeight), 1f);
        int alphaStep = Mathf.CeilToInt((1f - t) / AlphaStep);
        if (columnRenderer != null && columnBaseMaterial != null && alphaStep != columnStepShown)
        {
            columnStepShown = alphaStep;
            Color c = columnColor;
            c.a = columnColor.a * Mathf.Clamp01(alphaStep * AlphaStep);
            columnRenderer.sharedMaterial = MechanicMaterialCache.Get(columnBaseMaterial, c, Color.black);
        }
    }

    private void UpdateMotes(bool active)
    {
        if (motes == null)
        {
            return;
        }

        for (int i = 0; i < motes.Length; i++)
        {
            Transform mote = motes[i];
            if (mote == null)
            {
                continue;
            }

            if (!active)
            {
                mote.localScale = Vector3.zero;
                continue;
            }

            float phase = Mathf.Repeat(Time.time / moteCycleSeconds + i / (float)motes.Length, 1f);
            float angle = (i * 137.5f) * Mathf.Deg2Rad;
            float r = 0.12f + 0.06f * (i % 2);
            mote.localPosition = new Vector3(Mathf.Sin(angle) * r, 0.08f + phase * moteRiseHeight, Mathf.Cos(angle) * r);
            mote.localScale = Vector3.one * (1f - phase);
        }
    }
}
