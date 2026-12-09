using UnityEngine;

/// <summary>
/// Presentation for <see cref="CollapsingTile"/>; reads the tile's state and clock every frame and never changes gameplay.
/// Intact: four thick riveted plates with open seams, flush with the floor. Cracked: plates swap to a darker shared
/// material, glowing crack lines appear; while the countdown runs the cracks spread outward from the centre, glow
/// brighter and the plates part and sink, and in the last <see cref="shakeWindow"/> seconds they shake harder.
/// Collapsed: plates tilt outward and drop within <see cref="fallDuration"/>, a dust puff plays, then the cell is
/// left empty exactly like a fixed hole. Art comes from CollapsingTileArtBuilder; materials stay shared.
/// </summary>
public class CollapsingTileVisual : MonoBehaviour
{
    [SerializeField] private CollapsingTile tile;
    [SerializeField] private Renderer[] pieces;
    [Tooltip("Crack meshes shown while the tile is cracked (children of the pieces, pivot at the tile centre).")]
    [SerializeField] private GameObject[] cracks;
    [SerializeField] private Material intactMaterial;
    [SerializeField] private Material crackedMaterial;

    [Header("Cracked")]
    [SerializeField] private float occupiedSink = 0.015f;
    [SerializeField] private float countdownSink = 0.06f;
    [SerializeField] private float occupiedSpread = 0.008f;
    [SerializeField] private float countdownSpread = 0.03f;
    [SerializeField, Range(0.1f, 1f)] private float occupiedCrackScale = 0.5f;
    [SerializeField] private float occupiedGlow = 0.7f;
    [SerializeField] private float countdownGlow = 2.4f;
    [Tooltip("How fast the shown countdown eases back when an actor steps on again (progress per second).")]
    [SerializeField] private float restartEaseRate = 6f;
    [SerializeField] private float shakeWindow = 0.4f;
    [SerializeField] private float shakeAmplitude = 0.025f;
    [SerializeField] private float shakeFrequencyStart = 18f;
    [SerializeField] private float shakeFrequencyEnd = 46f;

    [Header("Collapse")]
    [SerializeField] private float fallDuration = 0.25f;
    [SerializeField] private float fallDistance = 0.8f;
    [SerializeField] private float fallTilt = 40f;
    [SerializeField] private Color dustTint = new Color(0.62f, 0.64f, 0.72f, 1f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Vector3[] restPositions;
    private Transform[] crackTransforms;
    private Renderer[] crackRenderers;
    private Color crackBaseColor = Color.white;
    private MaterialPropertyBlock block;
    private CollapsingTile.TileState shownState = (CollapsingTile.TileState)(-1);
    private bool piecesVisible = true;
    private float shownProgress;

    private void Awake()
    {
        if (tile == null)
        {
            tile = GetComponentInParent<CollapsingTile>();
        }

        block = new MaterialPropertyBlock();
        int count = pieces != null ? pieces.Length : 0;
        restPositions = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            if (pieces[i] != null)
            {
                restPositions[i] = pieces[i].transform.localPosition;
            }
        }

        int crackCount = cracks != null ? cracks.Length : 0;
        crackTransforms = new Transform[crackCount];
        crackRenderers = new Renderer[crackCount];
        for (int i = 0; i < crackCount; i++)
        {
            if (cracks[i] == null)
            {
                continue;
            }

            crackTransforms[i] = cracks[i].transform;
            crackRenderers[i] = cracks[i].GetComponent<Renderer>();
            Material material = crackRenderers[i] != null ? crackRenderers[i].sharedMaterial : null;
            if (material != null && material.HasProperty(BaseColorId))
            {
                crackBaseColor = material.GetColor(BaseColorId);
            }
        }
    }

    private void LateUpdate()
    {
        if (tile == null || pieces == null)
        {
            return;
        }

        CollapsingTile.TileState state = tile.State;
        if (state != shownState)
        {
            CollapsingTile.TileState previous = shownState;
            shownState = state;
            ApplyStateLook(state, previous);
        }

        switch (state)
        {
            case CollapsingTile.TileState.Cracked:
                PoseCracked();
                break;
            case CollapsingTile.TileState.Collapsed:
                PoseFalling(tile.TimeSinceCollapse);
                break;
        }
    }

    private void ApplyStateLook(CollapsingTile.TileState state, CollapsingTile.TileState previous)
    {
        Material material = state == CollapsingTile.TileState.Intact ? intactMaterial : crackedMaterial;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] != null && material != null)
            {
                pieces[i].sharedMaterial = material;
            }
        }

        SetCracksActive(state != CollapsingTile.TileState.Intact);
        SetPiecesVisible(true);
        shownProgress = 0f;

        if (state == CollapsingTile.TileState.Intact)
        {
            PoseRest(0f, 0f, Vector2.zero, 0f, 1f);
            PoseCracks(1f, occupiedGlow);
        }
        else if (state == CollapsingTile.TileState.Collapsed && previous == CollapsingTile.TileState.Cracked
                 && tile.TimeSinceCollapse < 0.2f && VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayTileCollapse(tile.transform.position, dustTint);
        }
    }

    private void PoseCracked()
    {
        // Shown progress follows the countdown directly; when an actor steps back on it eases back instead of snapping.
        float target = tile.CountdownNormalized;
        shownProgress = target >= shownProgress
            ? target
            : Mathf.MoveTowards(shownProgress, target, restartEaseRate * Time.deltaTime);

        float progress = shownProgress * shownProgress * (3f - 2f * shownProgress);
        Vector2 shake = Vector2.zero;
        if (tile.IsCountingDown)
        {
            float remaining = tile.CountdownRemaining;
            if (remaining < shakeWindow)
            {
                // Frequency and amplitude rise toward the collapse; phase comes from the countdown, not frame time.
                float urgency = 1f - (remaining / Mathf.Max(0.0001f, shakeWindow));
                float frequency = Mathf.Lerp(shakeFrequencyStart, shakeFrequencyEnd, urgency);
                float elapsed = tile.CollapseDelay - remaining;
                float amplitude = shakeAmplitude * (0.4f + 0.6f * urgency);
                shake = new Vector2(Mathf.Sin(elapsed * frequency * Mathf.PI * 2f), Mathf.Cos(elapsed * frequency * 1.7f * Mathf.PI * 2f)) * amplitude;
            }
        }

        PoseRest(
            Mathf.Lerp(occupiedSink, countdownSink, progress),
            Mathf.Lerp(occupiedSpread, countdownSpread, progress),
            shake,
            0f,
            1f);
        PoseCracks(Mathf.Lerp(occupiedCrackScale, 1f, progress), Mathf.Lerp(occupiedGlow, countdownGlow, progress));
    }

    private void PoseFalling(float timeSinceCollapse)
    {
        float t = Mathf.Clamp01(timeSinceCollapse / Mathf.Max(0.0001f, fallDuration));
        if (t >= 1f)
        {
            SetPiecesVisible(false);
            return;
        }

        float eased = t * t;
        PoseRest(countdownSink + eased * fallDistance, countdownSpread * (1f + 2f * t), Vector2.zero, eased * fallTilt, 1f - 0.35f * eased);
        PoseCracks(1f, countdownGlow * (1f - t));
    }

    private void PoseRest(float sink, float spread, Vector2 shake, float tilt, float scale)
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null)
            {
                continue;
            }

            Vector3 rest = restPositions[i];
            Vector3 outward = new Vector3(Mathf.Sign(rest.x), 0f, Mathf.Sign(rest.z));
            // Alternate shake direction per piece so the slab visibly breaks up.
            float side = (i & 1) == 0 ? 1f : -1f;
            Transform pieceTransform = pieces[i].transform;
            pieceTransform.localPosition = rest + outward * spread + new Vector3(shake.x * side, -sink, shake.y * -side);
            // Tilt the outer edge down: rotate about the horizontal axis perpendicular to the outward direction.
            pieceTransform.localRotation = tilt != 0f
                ? Quaternion.AngleAxis(tilt, new Vector3(outward.z, 0f, -outward.x))
                : Quaternion.identity;
            pieceTransform.localScale = new Vector3(scale, scale, scale);
        }
    }

    private void PoseCracks(float crackScale, float glow)
    {
        Color color = crackBaseColor * glow;
        color.a = 1f;
        block.SetColor(BaseColorId, color);
        for (int i = 0; i < crackTransforms.Length; i++)
        {
            if (crackTransforms[i] == null)
            {
                continue;
            }

            crackTransforms[i].localScale = new Vector3(crackScale, 1f, crackScale);
            if (crackRenderers[i] != null)
            {
                crackRenderers[i].SetPropertyBlock(block);
            }
        }
    }

    private void SetCracksActive(bool active)
    {
        if (cracks == null)
        {
            return;
        }

        for (int i = 0; i < cracks.Length; i++)
        {
            if (cracks[i] != null && cracks[i].activeSelf != active)
            {
                cracks[i].SetActive(active);
            }
        }
    }

    private void SetPiecesVisible(bool visible)
    {
        if (piecesVisible == visible)
        {
            return;
        }

        piecesVisible = visible;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] != null)
            {
                pieces[i].enabled = visible;
            }
        }

        if (!visible)
        {
            SetCracksActive(false);
        }
    }
}
