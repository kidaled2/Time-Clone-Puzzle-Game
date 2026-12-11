using System.Collections.Generic;
using UnityEngine;

public enum PadShape
{
    Circle,
    Square
}

public enum PadState
{
    /// <summary>Free, and its twin is free: a step onto it teleports.</summary>
    Ready,
    /// <summary>An actor or a box is on this pad.</summary>
    Occupied,
    /// <summary>The twin is occupied: a step onto this pad is refused.</summary>
    Closed
}

public enum TeleportResult
{
    None,
    Teleport,
    Blocked
}

/// <summary>
/// Ground-floor pad paired with a twin of the same shape. An accepted step that ends on a pad moves the actor
/// (player or clone) to the twin in the same step; a box pushed onto a pad lands on the twin. When the twin holds
/// an actor or a box (or this pad's own cell holds a box) the step is refused through the usual blocked path.
/// The recording keeps the pad cell, and a clone resolves the twin itself through <see cref="Resolve"/>, so the
/// replay goes through the same rule. Occupancy is logical and follows accepted steps (no physics triggers);
/// every turn reset clears it. Arrival is not a step, so an actor standing on the twin does not teleport back.
/// </summary>
public class TeleporterPad : MonoBehaviour
{
    /// <summary>Shared violet of every pad (HUD Violet).</summary>
    public static readonly Color Violet = new Color(0.66f, 0.42f, 1f, 1f);

    public const float GroundFloorMaxY = 1.2f;

    // Every enabled pad, so actors can resolve steps without a scene search. Iterated, never allocated per step.
    private static readonly List<TeleporterPad> ActivePads = new List<TeleporterPad>(8);

    [SerializeField] private PadShape shape = PadShape.Circle;
    [SerializeField] private TeleporterPad partner;

    private readonly List<int> occupants = new List<int>(4);
    private Vector2Int cell;
    private PadState state = PadState.Ready;

    /// <summary>Raised on both pads when an actor or a box teleports between them.</summary>
    public event System.Action<TeleporterPad> Teleported;

    /// <summary>Raised on a pad when a step or push onto it is refused because the twin is busy.</summary>
    public event System.Action<TeleporterPad> BlockedAttempt;

    /// <summary>Raised whenever <see cref="State"/> or box occupancy may have changed.</summary>
    public event System.Action<TeleporterPad> StateChanged;

    public PadShape Shape => shape;

    public TeleporterPad Partner => partner;

    public Vector2Int Cell => cell;

    public int OccupantCount => occupants.Count;

    public PadState State => state;

    /// <summary>True when a box logically rests on this pad.</summary>
    public bool HasBox => PushableBox.IsBoxAt(cell.x, cell.y, GroundFloorMaxY);

    private void Awake()
    {
        Vector3 position = transform.position;
        cell = new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));

        if (partner == null)
        {
            Debug.LogError("[TeleporterPad] " + name + " has no partner.", this);
        }
        else if (partner.shape != shape)
        {
            Debug.LogError("[TeleporterPad] " + name + " and " + partner.name + " have different shapes.", this);
        }
        else if (partner.partner != this)
        {
            Debug.LogError("[TeleporterPad] " + name + " and " + partner.name + " are not paired both ways.", this);
        }
    }

    private void OnEnable()
    {
        if (!ActivePads.Contains(this))
        {
            ActivePads.Add(this);
        }
    }

    private void OnDisable()
    {
        ActivePads.Remove(this);
    }

    /// <summary>
    /// Resolves a step (or a box push) whose final cell is <paramref name="target"/>. None: not a ground-floor pad.
    /// Teleport: <paramref name="destination"/> is the twin at the target's height. Blocked: the twin holds an actor
    /// or a box, or a box is on its way onto this pad. Same call for the player, clones and boxes.
    /// </summary>
    public static TeleportResult Resolve(Vector3 target, out Vector3 destination)
    {
        destination = target;
        TeleporterPad pad = FindPad(target);
        if (pad == null)
        {
            return TeleportResult.None;
        }

        TeleporterPad twin = pad.partner;
        if (twin == null)
        {
            return TeleportResult.None;
        }

        if (pad.HasBox || twin.occupants.Count > 0 || twin.HasBox)
        {
            pad.BlockedAttempt?.Invoke(pad);
            return TeleportResult.Blocked;
        }

        destination = new Vector3(twin.cell.x, target.y, twin.cell.y);
        return TeleportResult.Teleport;
    }

    /// <summary>
    /// Reports an accepted grid step of an actor with its final cell (the twin after a teleport). Enter first,
    /// then leave (the <see cref="CollapsingTile"/> order). Steps off the ground floor are ignored.
    /// </summary>
    public static void NotifyActorStep(Object actor, Vector3 from, Vector3 to)
    {
        if (actor == null || ActivePads.Count == 0)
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
        bool changed = false;

        for (int i = 0; i < ActivePads.Count; i++)
        {
            TeleporterPad pad = ActivePads[i];
            if (toGround && pad.cell.x == toX && pad.cell.y == toZ && !pad.occupants.Contains(actorKey))
            {
                pad.occupants.Add(actorKey);
                changed = true;

                // Arrival on a pad only happens through a teleport: flash both ends.
                pad.Teleported?.Invoke(pad);
                if (pad.partner != null)
                {
                    pad.partner.Teleported?.Invoke(pad.partner);
                }
            }
        }

        for (int i = 0; i < ActivePads.Count; i++)
        {
            TeleporterPad pad = ActivePads[i];
            if (fromGround && !(sameCell && toGround) && pad.cell.x == fromX && pad.cell.y == fromZ
                && pad.occupants.Remove(actorKey))
            {
                changed = true;
            }
        }

        if (changed)
        {
            RefreshAll();
        }
    }

    /// <summary>Box side of a teleport: refreshes pad states and flashes the pair the box went through.</summary>
    public static void NotifyBoxTeleport(Vector3 padCell)
    {
        TeleporterPad pad = FindPad(padCell);
        if (pad != null)
        {
            pad.Teleported?.Invoke(pad);
            if (pad.partner != null)
            {
                pad.partner.Teleported?.Invoke(pad.partner);
            }
        }

        RefreshAll();
    }

    /// <summary>Call when a box's logical cell changed or was reset, so pad states follow.</summary>
    public static void MarkDirty()
    {
        RefreshAll();
    }

    /// <summary>True when a ground-floor pad covers (x, z).</summary>
    public static bool IsPadCell(int x, int z)
    {
        for (int i = 0; i < ActivePads.Count; i++)
        {
            if (ActivePads[i].cell.x == x && ActivePads[i].cell.y == z)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Clears every pad's occupancy. Called at each turn start.</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < ActivePads.Count; i++)
        {
            ActivePads[i].occupants.Clear();
        }

        RefreshAll();
    }

    /// <summary>Clears this pad's occupancy.</summary>
    public void ResetPad()
    {
        occupants.Clear();
        RefreshAll();
    }

    private static TeleporterPad FindPad(Vector3 position)
    {
        if (position.y >= GroundFloorMaxY)
        {
            return null;
        }

        int x = Mathf.RoundToInt(position.x);
        int z = Mathf.RoundToInt(position.z);
        for (int i = 0; i < ActivePads.Count; i++)
        {
            TeleporterPad pad = ActivePads[i];
            if (pad.cell.x == x && pad.cell.y == z)
            {
                return pad;
            }
        }

        return null;
    }

    private static void RefreshAll()
    {
        for (int i = 0; i < ActivePads.Count; i++)
        {
            ActivePads[i].RefreshState();
        }
    }

    private void RefreshState()
    {
        if (occupants.Count > 0 || HasBox)
        {
            state = PadState.Occupied;
        }
        else if (partner != null && (partner.occupants.Count > 0 || partner.HasBox))
        {
            state = PadState.Closed;
        }
        else
        {
            state = PadState.Ready;
        }

        StateChanged?.Invoke(this);
    }
}
