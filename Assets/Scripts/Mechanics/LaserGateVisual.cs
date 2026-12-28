using UnityEngine;

/// <summary>
/// Presentation for <see cref="LaserGate"/>; reads the gate every frame and never changes gameplay.
/// Intact: a thin bright core with a soft halo runs from the emitter lens to the receiver lens, short dashes slide
/// along it from emitter to receiver, the receiver lens glows and its four crown teeth sit dim. On the paired door
/// top a dim "beam bar" (a line with a dot at each end) marks it as a beam door.
/// Cut: the beam shortens to the emitter-side face of the nearest cutter with a spark there; the rest is not drawn.
/// The receiver lens goes dark and its crown lights and bobs; the door bar splits into two lit halves.
/// Holding: whole beam, lit lens, blinking crown, split door bar pulsing slowly.
/// Materials are shared per colour variant and swapped, never instantiated; the door bar is created once at start.
/// Nothing is allocated per frame. The posts are oriented and the beam is laid out by <see cref="Layout"/>, which the
/// scene authoring also calls in edit mode so the scene view shows the whole beam.
/// </summary>
public class LaserGateVisual : MonoBehaviour
{
    [SerializeField] private LaserGate gate;

    [Header("Emitter Parts")]
    [SerializeField] private Transform emitterVisual;
    [SerializeField] private Transform beamRoot;
    [SerializeField] private Transform beamCore;
    [SerializeField] private Transform beamHalo;
    [SerializeField] private Renderer beamCoreRenderer;
    [SerializeField] private Renderer beamHaloRenderer;
    [SerializeField] private Renderer emitterLensRenderer;
    [SerializeField] private Transform[] dashes;
    [SerializeField] private Transform spark;
    [SerializeField] private Transform[] sparkBits;
    [SerializeField] private Renderer[] sparkRenderers;

    [Header("Shared Materials (index = MechanicColorVariant)")]
    [SerializeField] private Material[] litMaterials;
    [SerializeField] private Material[] dimMaterials;
    [SerializeField] private Material[] haloMaterials;

    [Header("Door Bar")]
    [SerializeField] private Mesh lintelBarMesh;
    [SerializeField] private Mesh lintelDotMesh;
    [Tooltip("Bar and dot baked into one mesh per half (one renderer per half). Falls back to bar + dot when empty.")]
    [SerializeField] private Mesh lintelHalfMesh;
    [SerializeField] private float lintelHalfLength = 0.32f;
    [SerializeField] private float lintelSplitOffset = 0.1f;

    [Header("Geometry")]
    [Tooltip("Distance from a post centre to its lens face, along the beam.")]
    [SerializeField] private float lensOffset = 0.28f;
    [SerializeField] private float coreWidth = 0.09f;
    [SerializeField] private float haloWidth = 0.26f;
    [Tooltip("Gap kept between the beam end and the centre-side face of a cutting actor.")]
    [SerializeField] private float actorStopDistance = 0.32f;

    [Header("Motion")]
    [SerializeField] private float shortenTime = 0.05f;
    [SerializeField] private float extendTime = 0.1f;
    [SerializeField] private float dashSpeed = 2.4f;
    [SerializeField] private float dashSpacing = 0.75f;
    [SerializeField] private float crownRise = 0.08f;
    [SerializeField] private float crownTime = 0.15f;
    [SerializeField] private float crownBob = 0.025f;
    [SerializeField] private float crownBlinkFrequency = 3f;
    [SerializeField] private float sparkSpin = 540f;
    [SerializeField] private float lintelTime = 0.15f;
    [SerializeField] private float holdPulse = 0.18f;
    [SerializeField] private float holdPulseFrequency = 1.2f;

    private Material litMaterial;
    private Material dimMaterial;
    private float fullLength;
    private float shownLength;
    private float crownShown;
    private float lintelShown;
    private Renderer receiverLensRenderer;
    private Transform crown;
    private Vector3 crownRest;
    private Renderer[] crownTeeth;
    private bool receiverLensLit = true;
    private int crownMode = -1;
    private SlidingDoor lintelDoor;
    private Transform lintelRoot;
    private Transform lintelLeft;
    private Transform lintelRight;
    private Renderer[] lintelRenderers;
    private bool lintelLit;

    private void Awake()
    {
        if (gate == null)
        {
            gate = GetComponent<LaserGate>();
        }
    }

    private void Start()
    {
        int index = gate != null ? (int)gate.ColorVariant : 0;
        litMaterial = Pick(litMaterials, index);
        dimMaterial = Pick(dimMaterials, index);
        ApplyVariant(index);
        Layout();
        FindReceiverParts();
        BuildLintelBar();
        shownLength = fullLength;
        Render(Time.deltaTime, Time.time, true);
    }

    private void Update()
    {
        if (gate == null)
        {
            return;
        }

        Render(Time.deltaTime, Time.time, false);
    }

    /// <summary>Swaps the variant's shared materials onto the emitter beam parts (also used by scene authoring).</summary>
    public void ApplyVariant(int index)
    {
        Material lit = Pick(litMaterials, index);
        Material halo = Pick(haloMaterials, index);
        SetMaterial(beamCoreRenderer, lit);
        SetMaterial(beamHaloRenderer, halo);
        SetMaterial(emitterLensRenderer, lit);
        if (sparkRenderers != null)
        {
            for (int i = 0; i < sparkRenderers.Length; i++)
            {
                SetMaterial(sparkRenderers[i], lit);
            }
        }
    }

    /// <summary>Turns both posts to face each other and lays the whole beam between their lenses.</summary>
    public void Layout()
    {
        Transform receiver = gate != null ? gate.Receiver : null;
        if (receiver == null || emitterVisual == null)
        {
            return;
        }

        Vector3 delta = receiver.position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude < 0.01f)
        {
            return;
        }

        Quaternion facing = Quaternion.LookRotation(delta.normalized, Vector3.up);
        emitterVisual.rotation = facing;
        Transform receiverVisual = receiver.Find("Visual");
        if (receiverVisual != null)
        {
            receiverVisual.rotation = Quaternion.LookRotation(-delta.normalized, Vector3.up);
        }

        fullLength = Mathf.Max(0.05f, delta.magnitude - 2f * lensOffset);
        SetBeamLength(fullLength);
        if (spark != null)
        {
            spark.gameObject.SetActive(false);
        }
    }

    private void Render(float deltaTime, float time, bool snap)
    {
        LaserGate.GateState state = gate.State;
        bool cut = state == LaserGate.GateState.Cut;

        // Beam length: to the emitter-side face of the nearest cutter while cut, else the whole span.
        float target = fullLength;
        if (cut && gate.FirstCutIndex >= 0)
        {
            float stop = gate.FirstCutIsBox ? 0.5f : actorStopDistance;
            target = Mathf.Clamp(gate.FirstCutIndex + 1f - stop - lensOffset, 0.02f, fullLength);
        }

        if (snap)
        {
            shownLength = target;
        }
        else
        {
            float time01 = target < shownLength ? shortenTime : extendTime;
            shownLength = Mathf.MoveTowards(shownLength, target, fullLength / Mathf.Max(0.001f, time01) * deltaTime);
        }

        SetBeamLength(shownLength);
        RenderDashes(time);
        RenderSpark(cut && Mathf.Approximately(shownLength, target), time);
        RenderReceiver(state, deltaTime, time, snap);
        RenderLintel(state, deltaTime, time, snap);
    }

    private void SetBeamLength(float length)
    {
        if (beamCore != null)
        {
            beamCore.localPosition = new Vector3(0f, 0f, length * 0.5f);
            beamCore.localScale = new Vector3(coreWidth, coreWidth, length);
        }

        if (beamHalo != null)
        {
            beamHalo.localPosition = new Vector3(0f, 0f, length * 0.5f);
            beamHalo.localScale = new Vector3(haloWidth, haloWidth, length);
        }
    }

    private void RenderDashes(float time)
    {
        if (dashes == null || dashes.Length == 0)
        {
            return;
        }

        float cycle = dashSpacing * dashes.Length;
        for (int i = 0; i < dashes.Length; i++)
        {
            Transform dash = dashes[i];
            if (dash == null)
            {
                continue;
            }

            float z = Mathf.Repeat(time * dashSpeed + i * dashSpacing, cycle);
            bool visible = z < shownLength - 0.1f;
            if (dash.gameObject.activeSelf != visible)
            {
                dash.gameObject.SetActive(visible);
            }

            if (visible)
            {
                dash.localPosition = new Vector3(0f, 0f, z);
            }
        }
    }

    private void RenderSpark(bool show, float time)
    {
        if (spark == null)
        {
            return;
        }

        if (spark.gameObject.activeSelf != show)
        {
            spark.gameObject.SetActive(show);
        }

        if (!show)
        {
            return;
        }

        spark.localPosition = new Vector3(0f, 0f, shownLength);
        spark.localRotation = Quaternion.Euler(0f, 0f, time * sparkSpin);
        if (sparkBits == null)
        {
            return;
        }

        for (int i = 0; i < sparkBits.Length; i++)
        {
            if (sparkBits[i] == null)
            {
                continue;
            }

            float flicker = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(time * 23f + i * 1.7f));
            sparkBits[i].localScale = Vector3.one * flicker;
        }
    }

    private void RenderReceiver(LaserGate.GateState state, float deltaTime, float time, bool snap)
    {
        bool lensLit = state != LaserGate.GateState.Cut;
        if (receiverLensRenderer != null && lensLit != receiverLensLit)
        {
            receiverLensLit = lensLit;
            receiverLensRenderer.sharedMaterial = lensLit ? litMaterial : dimMaterial;
        }

        if (crown == null)
        {
            return;
        }

        float raised = state == LaserGate.GateState.Intact ? 0f : 1f;
        crownShown = snap ? raised : Mathf.MoveTowards(crownShown, raised, deltaTime / Mathf.Max(0.001f, crownTime));
        float bob = state == LaserGate.GateState.Cut ? crownBob * Mathf.Sin(time * Mathf.PI * 2f) : 0f;
        crown.localPosition = crownRest + new Vector3(0f, crownRise * crownShown + bob, 0f);

        // 0 = dim, 1 = lit, 2 = blink off (holding).
        int mode = state == LaserGate.GateState.Intact ? 0 : 1;
        if (state == LaserGate.GateState.Holding && Mathf.Repeat(time * crownBlinkFrequency, 1f) >= 0.5f)
        {
            mode = 2;
        }

        if (mode == crownMode || crownTeeth == null)
        {
            return;
        }

        crownMode = mode;
        for (int i = 0; i < crownTeeth.Length; i++)
        {
            crownTeeth[i].sharedMaterial = mode == 1 ? litMaterial : dimMaterial;
        }
    }

    private void RenderLintel(LaserGate.GateState state, float deltaTime, float time, bool snap)
    {
        if (lintelLeft == null)
        {
            return;
        }

        lintelRoot.localPosition = new Vector3(0f, lintelDoor.TopLocalY, 0f);
        float split = state == LaserGate.GateState.Intact ? 0f : 1f;
        lintelShown = snap ? split : Mathf.MoveTowards(lintelShown, split, deltaTime / Mathf.Max(0.001f, lintelTime));
        float offset = lintelHalfLength * 0.5f + lintelSplitOffset * lintelShown;
        lintelLeft.localPosition = new Vector3(-offset, 0f, 0f);
        lintelRight.localPosition = new Vector3(offset, 0f, 0f);

        float pulse = 1f;
        if (state == LaserGate.GateState.Holding)
        {
            pulse = 1f + holdPulse * (0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 2f * holdPulseFrequency));
        }

        Vector3 scale = new Vector3(1f, pulse, pulse);
        lintelLeft.localScale = scale;
        lintelRight.localScale = new Vector3(-1f, pulse, pulse);

        bool lit = state != LaserGate.GateState.Intact;
        if (lit != lintelLit)
        {
            lintelLit = lit;
            for (int i = 0; i < lintelRenderers.Length; i++)
            {
                lintelRenderers[i].sharedMaterial = lit ? litMaterial : dimMaterial;
            }
        }
    }

    private void FindReceiverParts()
    {
        Transform receiver = gate != null ? gate.Receiver : null;
        if (receiver == null)
        {
            return;
        }

        Transform lens = receiver.Find("Visual/Receiver_Lens");
        if (lens != null)
        {
            receiverLensRenderer = lens.GetComponent<Renderer>();
            receiverLensRenderer.sharedMaterial = litMaterial;
        }

        crown = receiver.Find("Visual/Crown");
        if (crown != null)
        {
            crownRest = crown.localPosition;
            crownTeeth = crown.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < crownTeeth.Length; i++)
            {
                crownTeeth[i].sharedMaterial = dimMaterial;
            }

            crownMode = 0;
        }
    }

    /// <summary>Two halves (a bar with a dot at its outer end) on top of the paired door, sinking with it; created once.</summary>
    private void BuildLintelBar()
    {
        SlidingDoor door = gate != null ? gate.PairedDoor : null;
        if (door == null || lintelBarMesh == null || lintelDotMesh == null)
        {
            return;
        }

        // Names avoid "Door_", "Accent", "Frame" and "Pocket": SlidingDoor tints children by name.
        Transform root = new GameObject("BeamBar").transform;
        root.SetParent(door.transform, false);
        root.localPosition = new Vector3(0f, door.TopLocalY, 0f);
        lintelRoot = root;
        lintelDoor = door;
        bool merged = lintelHalfMesh != null;
        lintelRenderers = new Renderer[merged ? 2 : 4];
        lintelLeft = CreateHalf(root, "BeamBar_L", 0, merged);
        lintelRight = CreateHalf(root, "BeamBar_R", merged ? 1 : 2, merged);
        lintelLit = false;
    }

    private Transform CreateHalf(Transform root, string partName, int rendererSlot, bool merged)
    {
        Transform half = new GameObject(partName).transform;
        half.SetParent(root, false);
        if (merged)
        {
            lintelRenderers[rendererSlot] = CreatePart(half, partName + "_Mesh", lintelHalfMesh, Vector3.zero);
            return half;
        }

        lintelRenderers[rendererSlot] = CreatePart(half, partName + "_Line", lintelBarMesh, Vector3.zero);
        lintelRenderers[rendererSlot + 1] = CreatePart(half, partName + "_Dot", lintelDotMesh,
            new Vector3(-lintelHalfLength * 0.5f, 0f, 0f));
        return half;
    }

    private Renderer CreatePart(Transform parent, string partName, Mesh mesh, Vector3 localPosition)
    {
        var part = new GameObject(partName);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var meshRenderer = part.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = dimMaterial;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return meshRenderer;
    }

    private static void SetMaterial(Renderer target, Material material)
    {
        if (target != null && material != null)
        {
            target.sharedMaterial = material;
        }
    }

    private static T Pick<T>(T[] items, int index) where T : Object
    {
        return items != null && index >= 0 && index < items.Length ? items[index] : null;
    }
}
