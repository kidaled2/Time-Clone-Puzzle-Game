using UnityEngine;

/// <summary>
/// Idle motion for the exit portal: the halo ring spins and bobs, and the light beam breathes.
/// Purely visual; it holds no gameplay state.
/// </summary>
public class ExitPortalAnimator : MonoBehaviour
{
    [SerializeField] private Transform halo;
    [SerializeField] private Renderer beamRenderer;
    [SerializeField] private float haloSpinSpeed = 50f;
    [SerializeField] private float haloBobHeight = 0.06f;
    [SerializeField] private float haloBobSpeed = 2f;
    [SerializeField] private float beamPulseSpeed = 2f;
    [SerializeField, Range(0f, 1f)] private float beamPulseAmount = 0.12f;

    private Vector3 haloRestPosition;
    private Vector3 beamRestScale;

    private void Awake()
    {
        if (halo != null)
        {
            haloRestPosition = halo.localPosition;
        }

        if (beamRenderer != null)
        {
            beamRestScale = beamRenderer.transform.localScale;
        }
    }

    private void Update()
    {
        float time = Time.time;
        if (halo != null)
        {
            halo.localPosition = haloRestPosition + Vector3.up * (Mathf.Sin(time * haloBobSpeed) * haloBobHeight);
            halo.localRotation = Quaternion.Euler(0f, time * haloSpinSpeed, 0f);
        }

        if (beamRenderer != null)
        {
            float pulse = 1f + Mathf.Sin(time * beamPulseSpeed) * beamPulseAmount;
            beamRenderer.transform.localScale = new Vector3(beamRestScale.x * pulse, beamRestScale.y, beamRestScale.z * pulse);
        }
    }
}
