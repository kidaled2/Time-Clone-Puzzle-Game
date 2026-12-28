using System.Collections;
using UnityEngine;

/// <summary>
/// One-cell barrier that rises out of a flush threshold. Opening sinks the whole barrier into the floor, so an open
/// door leaves nothing in the cell that an actor, a box or a neighbouring wall could cut through.
/// The collider toggles at once; the motion is visual only.
/// </summary>
public class SlidingDoor : MonoBehaviour
{
    [Header("Visual Variant")]
    [SerializeField] private MechanicColorVariant colorVariant = MechanicColorVariant.Cyan;
    [SerializeField] private MeshRenderer[] panelRenderers;
    [SerializeField] private MeshRenderer[] accentRenderers;
    [SerializeField] private MeshRenderer[] frameRenderers;

    [Header("Barrier")]
    [Tooltip("Parent of every part above the floor. Its pivot lies on the floor, so scaling y sinks the barrier.")]
    [SerializeField] private Transform barrier;
    [SerializeField, Min(0f)] private float barrierHeight = 0.86f;

    [Header("Settings")]
    [SerializeField] private float slideDuration = 0.4f;
    [Tooltip("Share of the barrier height left above the floor when open.")]
    [SerializeField, Range(0.001f, 1f)] private float openHeightScale = 0.1f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;
    [SerializeField] private float audioVolume = 1f;

    private bool isOpen;
    private Coroutine slideCoroutine;
    private BoxCollider doorCollider;

    /// <summary>Current top of the barrier in door-local space; timer strips and beam bars ride on it.</summary>
    public float TopLocalY => barrier != null
        ? barrier.localPosition.y + barrierHeight * barrier.localScale.y
        : 0f;

    private void Awake()
    {
        if (barrier == null)
        {
            barrier = transform.Find("Barrier");
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        doorCollider = GetComponent<BoxCollider>();

        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            gameObject.layer = wallLayer;
        }

        CacheRenderers();
        ApplyVisuals();
    }

    public void SetVariant(MechanicColorVariant variant)
    {
        colorVariant = variant;
        ApplyVisuals();
    }

    /// <summary>
    /// Opens the door and disables blocking collision.
    /// </summary>
    public void Open()
    {
        if (isOpen)
        {
            return;
        }

        isOpen = true;
        ApplyVisuals();
        if (doorCollider != null)
        {
            doorCollider.enabled = false;
        }

        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayDoorOpen(transform.position, transform.rotation, MechanicColorPalette.GetAccent(colorVariant));
        }

        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
        }

        PlayClip(openClip);

        SlideTo(openHeightScale);
    }

    /// <summary>
    /// Closes the door and enables blocking collision.
    /// </summary>
    public void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        ApplyVisuals();
        if (doorCollider != null)
        {
            doorCollider.enabled = true;
        }

        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
        }

        PlayClip(closeClip);

        SlideTo(1f);
    }

    private void SlideTo(float heightScale)
    {
        if (barrier != null)
        {
            slideCoroutine = StartCoroutine(Slide(heightScale));
        }
    }

    private IEnumerator Slide(float target)
    {
        float elapsed = 0f;
        float start = barrier.localScale.y;
        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(0.0001f, slideDuration));
            SetHeightScale(Mathf.Lerp(start, target, t));
            yield return null;
        }

        SetHeightScale(target);
        slideCoroutine = null;
    }

    private void SetHeightScale(float heightScale)
    {
        barrier.localScale = new Vector3(1f, heightScale, 1f);
    }

    private void CacheRenderers()
    {
        if (panelRenderers == null || panelRenderers.Length == 0)
        {
            panelRenderers = GetNamedRenderers("Door_");
        }

        if (accentRenderers == null || accentRenderers.Length == 0)
        {
            accentRenderers = GetNamedRenderers("Accent");
        }

        if (frameRenderers == null || frameRenderers.Length == 0)
        {
            frameRenderers = GetNamedRenderers("Frame", "Pocket");
        }
    }

    private MeshRenderer[] GetNamedRenderers(params string[] nameParts)
    {
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        var matches = new System.Collections.Generic.List<MeshRenderer>();

        foreach (MeshRenderer renderer in renderers)
        {
            foreach (string namePart in nameParts)
            {
                if (renderer.gameObject.name.Contains(namePart))
                {
                    matches.Add(renderer);
                    break;
                }
            }
        }

        return matches.ToArray();
    }

    /// <summary>
    /// Closed doors glow in their mechanic colour (panel circuit lines and frame trim); an open door dims
    /// so the eye reads it as passable. Each state maps to one shared cached material.
    /// </summary>
    private void ApplyVisuals()
    {
        Color accent = MechanicColorPalette.GetAccent(colorVariant);
        ApplyColor(panelRenderers, MechanicColorPalette.GetDoorPanelColor(colorVariant), accent * (isOpen ? 0.15f : 0.6f));
        ApplyColor(accentRenderers, accent, accent * (isOpen ? 0.18f : 0.65f));
        ApplyColor(frameRenderers, MechanicColorPalette.GetFrameColor(), Color.black);
    }

    private void ApplyColor(MeshRenderer[] renderers, Color color, Color emissionColor)
    {
        if (renderers == null)
        {
            return;
        }

        emissionColor.a = 1f;

        foreach (MeshRenderer renderer in renderers)
        {
            if (renderer == null)
            {
                continue;
            }

            renderer.sharedMaterial = MechanicMaterialCache.Get(renderer.sharedMaterial, color, emissionColor);
        }
    }

    private void PlayClip(AudioClip clip)
    {
        if (audioSource == null || clip == null)
        {
            return;
        }

        audioSource.PlayOneShot(clip, audioVolume * TimeClone.Audio.SoundSettings.EffectsVolume);
    }

    /// <summary>
    /// Restores the door to the closed state and re-enables collision.
    /// </summary>
    public void ResetDoor()
    {
        StopAllCoroutines();
        slideCoroutine = null;
        isOpen = false;
        ApplyVisuals();

        if (barrier != null)
        {
            SetHeightScale(1f);
        }

        if (doorCollider != null)
        {
            doorCollider.enabled = true;
        }
    }
}
