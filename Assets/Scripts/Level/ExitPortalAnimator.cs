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
    private float completionStartTime = -1f;
    private float haloAngle;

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

    /// <summary>Level-complete surge: the halo spins up, rises and widens, and the beam swells.</summary>
    public void PlayCompletion()
    {
        completionStartTime = Time.time;
    }

    private void Update()
    {
        float time = Time.time;
        float surge = completionStartTime >= 0f ? Mathf.SmoothStep(0f, 1f, (time - completionStartTime) / 0.6f) : 0f;

        if (halo != null)
        {
            float spin = haloSpinSpeed * (1f + surge * 5f);
            halo.localPosition = haloRestPosition + Vector3.up * (Mathf.Sin(time * haloBobSpeed) * haloBobHeight + surge * 0.6f);
            haloAngle = Mathf.Repeat(haloAngle + spin * Time.deltaTime, 360f);
            halo.localRotation = Quaternion.Euler(0f, haloAngle, 0f);
            halo.localScale = Vector3.one * (1f + surge * 1.4f);
        }

        if (beamRenderer != null)
        {
            float pulse = (1f + Mathf.Sin(time * beamPulseSpeed) * beamPulseAmount) * (1f + surge * 0.8f);
            beamRenderer.transform.localScale = new Vector3(beamRestScale.x * pulse, beamRestScale.y * (1f + surge * 0.5f), beamRestScale.z * pulse);
        }
    }
}
