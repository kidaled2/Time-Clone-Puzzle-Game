using System.Collections.Generic;
using TimeClone.Recording;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Clone counter: one icon per clone slot, in the shape of that clone's status ring (clone 1 circle,
/// clone 2 diamond). Available clones are filled, used clones are outlines, and the next clone (the one
/// CLONE creates) is enlarged with a white halo. A REC dot next to the counter is filled while the player's
/// moves are being recorded and hollow otherwise; it is hidden in the last turn, when no CLONE is left.
/// The canvas is only dirtied when a turn or the recording state changes.
/// </summary>
public class CloneCounterUI : MonoBehaviour
{
    [Header("Icon Settings")]
    [SerializeField] private Transform iconContainer;
    [SerializeField] private GameObject cloneIconPrefab;
    [SerializeField] private int maxDisplayIcons = 2;
    [SerializeField] private float nextIconScale = 1.15f;

    [Header("Colors")]
    [Tooltip("Icon colour per clone slot, matching the clone ring colours.")]
    [SerializeField] private Color[] slotColors =
    {
        new Color(0.25f, 0.95f, 1f, 1f),
        new Color(1f, 0.32f, 0.9f, 1f),
    };
    [Tooltip("Alpha of a used clone's outline icon; fill vs outline carries the meaning, not colour.")]
    [SerializeField, Range(0f, 1f)] private float usedAlpha = 0.8f;
    [SerializeField] private Color haloColor = new Color(1f, 1f, 1f, 0.95f);

    [Header("Recording")]
    [SerializeField] private MovementRecorder recorder;
    [SerializeField] private GameObject recIndicator;
    [SerializeField] private RawImage recDot;
    [SerializeField] private Color recColor = new Color(1f, 0.3f, 0.36f, 1f);

    private readonly List<RawImage> icons = new List<RawImage>();
    private readonly List<RawImage> halos = new List<RawImage>();
    private int builtSlots = -1;
    private bool recAllowed = true;
    private int shownRecState = -1;
    private bool loggedMissingIconContainer;
    private bool loggedMissingIconPrefab;
    private bool loggedMissingImageComponent;

    private void Awake()
    {
        BuildIcons(0);
        if (recorder == null)
        {
            recorder = FindFirstObjectByType<MovementRecorder>();
        }

        if (recDot != null)
        {
            recDot.color = recColor;
        }

        ApplyRecState();
    }

    private void Update()
    {
        ApplyRecState();
    }

    public void UpdateCloneDisplay(int currentTurn, int maxTurns)
    {
        int normalizedMaxDisplayIcons = Mathf.Max(0, maxDisplayIcons);
        int effectiveMaxTurns = maxTurns > 0 ? maxTurns : normalizedMaxDisplayIcons + 1;
        int totalSlots = Mathf.Clamp(effectiveMaxTurns - 1, 0, normalizedMaxDisplayIcons);
        if (totalSlots != builtSlots)
        {
            BuildIcons(totalSlots);
        }

        int clonesRemaining = Mathf.Clamp(effectiveMaxTurns - currentTurn, 0, totalSlots);
        int nextIndex = icons.Count - clonesRemaining;
        for (int i = 0; i < icons.Count; i++)
        {
            // Icons run left to right in clone order; CLONE consumes the leftmost available one.
            int iconFromRight = icons.Count - 1 - i;
            bool isAvailable = iconFromRight < clonesRemaining;
            bool isNext = i == nextIndex;
            int slot = Mathf.Min(i, 1);

            RawImage icon = icons[i];
            icon.uvRect = CloneIconAtlas.Uv(CloneIconAtlas.Shape(slot, isAvailable));
            Color color = GetSlotColor(slot);
            if (!isAvailable)
            {
                color.a *= usedAlpha;
            }

            icon.color = color;
            icon.rectTransform.localScale = Vector3.one * (isNext ? nextIconScale : 1f);

            RawImage halo = halos[i];
            if (halo != null)
            {
                halo.uvRect = CloneIconAtlas.Uv(CloneIconAtlas.Halo(slot));
                halo.color = haloColor;
                halo.gameObject.SetActive(isNext);
            }
        }

        recAllowed = clonesRemaining > 0;
        ApplyRecState();
    }

    private Color GetSlotColor(int slot)
    {
        return slotColors != null && slot < slotColors.Length ? slotColors[slot] : Color.white;
    }

    private void ApplyRecState()
    {
        if (recIndicator == null)
        {
            return;
        }

        // 0 hidden, 1 idle (hollow), 2 recording (filled).
        int state = !recAllowed ? 0 : (recorder != null && recorder.IsRecording ? 2 : 1);
        if (state == shownRecState)
        {
            return;
        }

        shownRecState = state;
        recIndicator.SetActive(state != 0);
        if (recDot != null && state != 0)
        {
            recDot.uvRect = CloneIconAtlas.Uv(state == 2 ? CloneIconAtlas.RecFill : CloneIconAtlas.RecLine);
        }
    }

    private void BuildIcons(int slotCount)
    {
        if (iconContainer == null)
        {
            if (!loggedMissingIconContainer)
            {
                Debug.LogWarning("[CloneCounterUI] iconContainer is not assigned.");
                loggedMissingIconContainer = true;
            }

            return;
        }

        if (cloneIconPrefab == null)
        {
            if (!loggedMissingIconPrefab)
            {
                Debug.LogWarning("[CloneCounterUI] cloneIconPrefab is not assigned.");
                loggedMissingIconPrefab = true;
            }

            return;
        }

        for (int i = iconContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(iconContainer.GetChild(i).gameObject);
        }

        icons.Clear();
        halos.Clear();

        for (int i = 0; i < slotCount; i++)
        {
            GameObject icon = Instantiate(cloneIconPrefab, iconContainer);
            if (icon.TryGetComponent(out RawImage image))
            {
                icons.Add(image);
                Transform haloTransform = icon.transform.Find("NextHalo");
                halos.Add(haloTransform != null ? haloTransform.GetComponent<RawImage>() : null);
            }
            else if (!loggedMissingImageComponent)
            {
                Debug.LogWarning("[CloneCounterUI] cloneIconPrefab is missing a RawImage component.");
                loggedMissingImageComponent = true;
            }
        }

        builtSlots = slotCount;
    }
}
