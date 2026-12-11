using UnityEngine;

/// <summary>
/// Thin ring under a clone that shows which clone it is (clone 1 cyan circle, clone 2 magenta screen diamond,
/// clone 3 cyan screen diamond) and how its replay is going: a progress arc that fills over the recording, a soft breath while the
/// clone waits, a dashed line plus one shake and edge notch when a recorded step was blocked, and a fade-out
/// once the recording has ended. Reads CloneController state in LateUpdate and writes a per-slot material,
/// so it allocates nothing per frame and stays SRP Batcher compatible (no MaterialPropertyBlock).
/// </summary>
[DisallowMultipleComponent]
public sealed class CloneStatusRing : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int WidthScaleId = Shader.PropertyToID("_WidthScale");
    private static readonly int DashId = Shader.PropertyToID("_Dash");
    private static readonly int NotchId = Shader.PropertyToID("_Notch");
    private static readonly int NotchDirId = Shader.PropertyToID("_NotchDir");

    // One material per clone slot, reused for every respawn (clones are rebuilt each turn).
    private static readonly Material[] SlotMaterials = new Material[3];

    [SerializeField] private CloneController clone;
    [SerializeField] private MeshRenderer ringRenderer;
    [Tooltip("Ring colour per clone slot: clone 1 cyan circle, clone 2 magenta diamond.")]
    [SerializeField] private Color[] slotColors =
    {
        new Color(0.25f, 0.95f, 1f, 1f),
        new Color(1f, 0.32f, 0.9f, 1f),
    };

    [Tooltip("Ring height relative to the clone pivot; just above pressure plates.")]
    [SerializeField] private float heightOffset = -0.35f;

    [Header("Waiting breath")]
    [SerializeField] private float breathPeriod = 1.6f;
    [SerializeField] private float breathMinAlpha = 0.6f;
    [SerializeField] private float breathWidthGain = 0.15f;

    [Header("Blocked")]
    [SerializeField] private float shakeDistance = 0.08f;
    [SerializeField] private float shakeDuration = 0.1f;
    [SerializeField] private float notchDuration = 0.25f;

    [Header("Finished")]
    [SerializeField] private float fadeDuration = 0.4f;

    private Material material;
    private int slot = -1;
    private bool wasBlocked;
    private float blockedStartTime = -10f;
    private Vector3 shakeDirection;
    private float finishedStartTime = -1f;

    private void Reset()
    {
        clone = GetComponentInParent<CloneController>();
        ringRenderer = GetComponent<MeshRenderer>();
    }

    private void Awake()
    {
        if (clone == null)
        {
            clone = GetComponentInParent<CloneController>();
        }

        if (ringRenderer == null)
        {
            ringRenderer = GetComponent<MeshRenderer>();
        }
    }

    private void Start()
    {
        // CloneController.Initialize runs right after Instantiate, so the actor id is final here.
        ConfigureSlot(GetSlot());
    }

    private int GetSlot()
    {
        string id = clone != null ? clone.ActorId : null;
        if (string.IsNullOrEmpty(id))
        {
            return 0;
        }

        int digit = id[id.Length - 1] - '1';
        return Mathf.Clamp(digit, 0, SlotMaterials.Length - 1);
    }

    private void ConfigureSlot(int newSlot)
    {
        slot = newSlot;
        if (ringRenderer == null)
        {
            return;
        }

        material = SlotMaterials[slot];
        if (material == null)
        {
            Material source = ringRenderer.sharedMaterial;
            if (source == null)
            {
                return;
            }

            material = new Material(source)
            {
                name = source.name + " (Slot " + (slot + 1) + ")",
                hideFlags = HideFlags.DontSave
            };
            SlotMaterials[slot] = material;
        }

        // Clone 3 reuses clone 1's colour: no new palette entry, the square shape tells it apart.
        int colorSlot = slot == 2 ? 0 : slot;
        material.SetColor(ColorId, slotColors != null && colorSlot < slotColors.Length ? slotColors[colorSlot] : Color.white);
        material.SetFloat(ShapeId, slot == 0 ? 0f : 1f);
        ringRenderer.sharedMaterial = material;
        ringRenderer.enabled = true;
    }

    private void LateUpdate()
    {
        if (clone == null || material == null)
        {
            return;
        }

        float now = Time.time;
        Vector3 offset = new Vector3(0f, heightOffset, 0f);

        if (clone.IsFinished)
        {
            if (finishedStartTime < 0f)
            {
                finishedStartTime = now;
            }

            float fade = 1f - Mathf.Clamp01((now - finishedStartTime) / Mathf.Max(0.01f, fadeDuration));
            if (fade <= 0f)
            {
                ringRenderer.enabled = false;
                return;
            }

            // Finished wins over blocked: a recording that ends while blocked fades out as a plain ring.
            SetState(1f, fade, 1f, 0f, 0f);
            Place(offset);
            return;
        }

        bool blocked = clone.IsBlocked;
        if (blocked && !wasBlocked)
        {
            // Shake and notch play once when the clone enters the blocked state, not while it stays blocked.
            blockedStartTime = now;
            shakeDirection = clone.BlockedDirection;
        }

        wasBlocked = blocked;

        float alpha = 1f;
        float width = 1f;
        float notch = 0f;
        float sinceBlocked = now - blockedStartTime;
        if (blocked)
        {
            if (sinceBlocked < shakeDuration)
            {
                offset += shakeDirection * (shakeDistance * Mathf.Sin(Mathf.PI * sinceBlocked / shakeDuration));
            }

            notch = 1f - Mathf.Clamp01(sinceBlocked / Mathf.Max(0.01f, notchDuration));
        }
        else if (!clone.IsStepping)
        {
            float breath = 0.5f - 0.5f * Mathf.Cos(now * (2f * Mathf.PI / Mathf.Max(0.1f, breathPeriod)));
            alpha = Mathf.Lerp(breathMinAlpha, 1f, breath);
            width = 1f + breathWidthGain * breath;
        }

        SetState(clone.Progress, alpha, width, blocked ? 1f : 0f, notch);
        if (notch > 0f)
        {
            material.SetVector(NotchDirId, new Vector4(shakeDirection.x, shakeDirection.z, 0f, 0f));
        }

        Place(offset);
    }

    private void SetState(float progress, float alpha, float width, float dash, float notch)
    {
        material.SetFloat(ProgressId, progress);
        material.SetFloat(AlphaId, alpha);
        material.SetFloat(WidthScaleId, width);
        material.SetFloat(DashId, dash);
        material.SetFloat(NotchId, notch);
    }

    /// <summary>Keeps the ring flat and grid-aligned under the clone whatever way the clone faces.</summary>
    private void Place(Vector3 offset)
    {
        transform.SetPositionAndRotation(clone.transform.position + offset, Quaternion.identity);
    }
}
