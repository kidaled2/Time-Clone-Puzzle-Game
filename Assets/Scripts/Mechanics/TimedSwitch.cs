using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ground-floor button that opens its paired <see cref="SlidingDoor"/> for <see cref="openDuration"/> seconds,
/// counted from the moment an actor steps onto it (standing on it does not extend the window; stepping on again
/// restarts it). When the window ends the door closes, unless an actor or a box is logically in the door cell,
/// or an actor left that cell less than <see cref="DoorClearDelay"/> seconds ago: then the door holds and closes
/// once the cell is clear. Presses and door occupancy follow accepted grid steps reported by the player and the
/// clones through the same call (no physics triggers), so a clone replay reproduces the recorded result.
/// Boxes never press a switch. Every turn reset restores the idle switch and the closed door.
/// </summary>
public class TimedSwitch : MonoBehaviour
{
    public enum SwitchState
    {
        Idle,
        Open,
        Holding
    }

    [SerializeField] private string switchId = "Switch_1";

    [Header("Visual Variant")]
    [SerializeField] private MechanicColorVariant colorVariant = MechanicColorVariant.Cyan;
    [SerializeField] private bool deriveVariantFromId = true;

    [Header("Rule")]
    [Tooltip("Seconds the paired door stays open after the latest press.")]
    [SerializeField, Min(0.1f)] private float openDuration = 3f;

    [Header("Door Pairing")]
    [SerializeField] private SlidingDoor pairedDoor;

    private const float DoorClearDelay = 0.15f;
    private const float GroundFloorMaxY = 1.2f;
    private const float WarningSeconds = 1f;

    // Every enabled switch, so actors can report steps without a scene search. Iterated, never allocated per step.
    private static readonly List<TimedSwitch> ActiveSwitches = new List<TimedSwitch>(8);

    private readonly List<int> doorOccupants = new List<int>(4);
    private Vector2Int cell;
    private Vector2Int doorCell;
    private bool doorOpened;
    private float lastPressTime = -1f;
    private float lastDoorExitTime = -1f;

    public string SwitchId => switchId;

    public MechanicColorVariant ColorVariant => colorVariant;

    public SlidingDoor PairedDoor => pairedDoor;

    /// <summary>Idle (door closed), Open (window running) or Holding (window over, door cell not yet clear).</summary>
    public SwitchState State
    {
        get
        {
            if (!doorOpened)
            {
                return SwitchState.Idle;
            }

            return Time.time < lastPressTime + openDuration ? SwitchState.Open : SwitchState.Holding;
        }
    }

    public float OpenDuration => openDuration;

    /// <summary>Seconds left in the window: openDuration while idle, 0 while holding.</summary>
    public float Remaining
    {
        get
        {
            if (!doorOpened)
            {
                return openDuration;
            }

            return Mathf.Max(0f, lastPressTime + openDuration - Time.time);
        }
    }

    /// <summary>Remaining / openDuration (1 = full window, 0 = empty).</summary>
    public float RemainingNormalized => Remaining / openDuration;

    /// <summary>Window progress 0-1 while open (0 at the press, 1 at the end); 0 while idle, 1 while holding.</summary>
    public float CountdownNormalized => doorOpened ? 1f - RemainingNormalized : 0f;

    /// <summary>True in the last second of the window (the last half when the window is shorter than 2 s).</summary>
    public bool IsWarning => State == SwitchState.Open && Remaining <= Mathf.Min(WarningSeconds, openDuration * 0.5f);

    /// <summary>Seconds since the latest press (negative before any press this turn).</summary>
    public float TimeSincePress => lastPressTime >= 0f ? Time.time - lastPressTime : -1f;

    public Vector2Int Cell => cell;

    public Vector2Int DoorCell => doorCell;

    public int DoorOccupantCount => doorOccupants.Count;

    private void Awake()
    {
        if (deriveVariantFromId)
        {
            colorVariant = MechanicColorPalette.InferFromId(switchId);
        }

        Vector3 position = transform.position;
        cell = new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));

        if (pairedDoor != null)
        {
            Vector3 doorPosition = pairedDoor.transform.position;
            doorCell = new Vector2Int(Mathf.RoundToInt(doorPosition.x), Mathf.RoundToInt(doorPosition.z));
            pairedDoor.SetVariant(colorVariant);
        }
    }

    private void OnEnable()
    {
        if (!ActiveSwitches.Contains(this))
        {
            ActiveSwitches.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveSwitches.Remove(this);
    }

    private void Update()
    {
        if (!doorOpened || Time.time < lastPressTime + openDuration)
        {
            return;
        }

        if (doorOccupants.Count > 0
            || PushableBox.IsBoxAt(doorCell.x, doorCell.y, GroundFloorMaxY)
            || (lastDoorExitTime >= 0f && Time.time - lastDoorExitTime < DoorClearDelay))
        {
            return;
        }

        doorOpened = false;
        if (pairedDoor != null)
        {
            pairedDoor.Close();
        }
    }

    /// <summary>
    /// Reports an accepted grid step of an actor (player or clone). Call it when the step is accepted,
    /// before the actor starts moving. Steps off the ground floor are ignored.
    /// </summary>
    public static void NotifyActorStep(Object actor, Vector3 from, Vector3 to)
    {
        if (actor == null || ActiveSwitches.Count == 0)
        {
            return;
        }

        int actorKey = actor.GetInstanceID();
        bool fromGround = from.y < GroundFloorMaxY;
        bool toGround = to.y < GroundFloorMaxY;
        int fromX = Mathf.RoundToInt(from.x);
        int fromZ = Mathf.RoundToInt(from.z);
        int toX = Mathf.RoundToInt(to.x);
        int toZ = Mathf.RoundToInt(to.z);
        bool sameCell = fromX == toX && fromZ == toZ;

        for (int i = 0; i < ActiveSwitches.Count; i++)
        {
            TimedSwitch timedSwitch = ActiveSwitches[i];

            // Press: the step lands on the switch from another cell.
            if (toGround && timedSwitch.cell.x == toX && timedSwitch.cell.y == toZ
                && !(fromGround && sameCell))
            {
                timedSwitch.Press();
            }

            // Door occupancy: enter first, then leave (the CollapsingTile order).
            if (toGround && timedSwitch.doorCell.x == toX && timedSwitch.doorCell.y == toZ
                && !timedSwitch.doorOccupants.Contains(actorKey))
            {
                timedSwitch.doorOccupants.Add(actorKey);
            }

            if (fromGround && !(sameCell && toGround)
                && timedSwitch.doorCell.x == fromX && timedSwitch.doorCell.y == fromZ
                && timedSwitch.doorOccupants.Remove(actorKey))
            {
                timedSwitch.lastDoorExitTime = Time.time;
            }
        }
    }

    /// <summary>Restores every switch in the scene to idle. Called at each turn start.</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < ActiveSwitches.Count; i++)
        {
            ActiveSwitches[i].ResetSwitch();
        }
    }

    /// <summary>Idle switch, empty door cell, closed door.</summary>
    public void ResetSwitch()
    {
        doorOccupants.Clear();
        doorOpened = false;
        lastPressTime = -1f;
        lastDoorExitTime = -1f;

        // A late step report from the previous turn may have reopened the door after the door reset.
        if (pairedDoor != null)
        {
            pairedDoor.ResetDoor();
        }
    }

    private void Press()
    {
        lastPressTime = Time.time;
        if (!doorOpened)
        {
            doorOpened = true;
            if (pairedDoor != null)
            {
                pairedDoor.Open();
            }
        }

        if (VFXManager.Instance != null)
        {
            VFXManager.Instance.PlayPressurePlateActivate(transform.position, MechanicColorPalette.GetAccent(colorVariant));
        }
    }
}
