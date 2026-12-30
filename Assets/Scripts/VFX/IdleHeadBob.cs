using System.Collections;
using UnityEngine;

public class IdleHeadBob : MonoBehaviour
{
    [Header("Bob Settings")]
    [SerializeField] private Transform headTransform;
    [SerializeField] private float bobHeight = 0.04f;
    [SerializeField] private float bobSpeed = 1.8f;
    [SerializeField] private float returnSpeed = 8f;

    [Header("Idle Delay")]
    [SerializeField] private float idleDelay = 0.15f;

    private Vector3 headRestLocalPos;
    private bool isMoving;
    private bool isBobbing;
    private Coroutine bobCoroutine;
    private Coroutine returnCoroutine;
    private Coroutine delayedStartCoroutine;

    private void Awake()
    {
        if (headTransform == null)
        {
            Transform found = transform.Find("Character_Root/Head");
            if (found != null)
            {
                headTransform = found;
            }
        }

        if (headTransform != null)
        {
            headRestLocalPos = headTransform.localPosition;
        }
    }

    private void Start()
    {
        OnMovementEnd();
    }

    private void OnDisable()
    {
        StopAllHeadMotion();
        ResetHeadToRest();
    }

    private void OnDestroy()
    {
        StopAllHeadMotion();
    }

    public void OnMovementStart()
    {
        isMoving = true;

        if (delayedStartCoroutine != null)
        {
            StopCoroutine(delayedStartCoroutine);
            delayedStartCoroutine = null;
        }

        StopBob();
        StartReturn();
    }

    public void OnMovementEnd()
    {
        isMoving = false;

        if (delayedStartCoroutine != null)
        {
            StopCoroutine(delayedStartCoroutine);
        }

        delayedStartCoroutine = StartCoroutine(DelayedBobStart());
    }

    private IEnumerator DelayedBobStart()
    {
        yield return new WaitForSeconds(idleDelay);
        delayedStartCoroutine = null;

        if (!isMoving)
        {
            StartBob();
        }
    }

    private void StartBob()
    {
        if (isBobbing || headTransform == null)
        {
            return;
        }

        isBobbing = true;

        if (bobCoroutine != null)
        {
            StopCoroutine(bobCoroutine);
        }

        bobCoroutine = StartCoroutine(BobCoroutine());
    }

    private void StopBob()
    {
        isBobbing = false;

        if (bobCoroutine != null)
        {
            StopCoroutine(bobCoroutine);
            bobCoroutine = null;
        }
    }

    private void StartReturn()
    {
        if (headTransform == null)
        {
            return;
        }

        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
        }

        returnCoroutine = StartCoroutine(ReturnCoroutine());
    }

    private void StopAllHeadMotion()
    {
        if (delayedStartCoroutine != null)
        {
            StopCoroutine(delayedStartCoroutine);
            delayedStartCoroutine = null;
        }

        StopBob();

        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
            returnCoroutine = null;
        }
    }

    private void ResetHeadToRest()
    {
        if (headTransform != null)
        {
            headTransform.localPosition = headRestLocalPos;
        }
    }

    private IEnumerator BobCoroutine()
    {
        float time = 0f;
        while (true)
        {
            time += Time.deltaTime * bobSpeed;
            float yOffset = Mathf.Sin(time * Mathf.PI * 2f) * bobHeight;
            if (headTransform != null)
            {
                headTransform.localPosition = headRestLocalPos + Vector3.up * yOffset;
            }

            yield return null;
        }
    }

    private IEnumerator ReturnCoroutine()
    {
        while (headTransform != null && Vector3.Distance(headTransform.localPosition, headRestLocalPos) > 0.001f)
        {
            headTransform.localPosition = Vector3.MoveTowards(
                headTransform.localPosition,
                headRestLocalPos,
                returnSpeed * Time.deltaTime);
            yield return null;
        }

        if (headTransform != null)
        {
            headTransform.localPosition = headRestLocalPos;
        }

        returnCoroutine = null;
    }
}
