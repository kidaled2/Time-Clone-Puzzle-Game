using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Straight beam from this emitter post to its <see cref="receiver"/> post along one row or column. While anything
/// stands logically in a beam cell (the player, a clone or a box) the beam is cut and the paired
/// <see cref="SlidingDoor"/> is open. When the beam is whole again the door closes at once, unless an actor or a box
/// is logically in the door cell, or an actor left that cell less than <see cref="DoorClearDelay"/> seconds ago:
/// then it holds and closes once the cell is clear. Actor cuts follow accepted grid steps reported by the player and
/// the clones through the same call (no physics triggers), so a clone replay reproduces the recorded result. Boxes
/// cut through their logical cell; a fallen box does not. Every turn reset restores the whole beam and the closed door.
/// </summary>
public class LaserGate : MonoBehaviour
{
    public enum GateState
    {
        /// <summary>Beam whole, door closed.</summary>
        Intact,
        /// <summary>Something is in the beam, door open.</summary>
        Cut,
        /// <summary>Beam whole, door still open because its cell is occupied or was left under 0.15 s ago.</summary>
        Holding
    }

    public const float DoorClearDelay = 0.15f;
    public const float GroundFloorMaxY = 1.2f;
    public const int MaxBeamCells = 8;
    private const int MaxActors = 4;

    [SerializeField] private string gateId = "Gate_1";

    [Header("Visual Variant")]
    [SerializeField] private MechanicColorVariant colorVariant = MechanicColorVariant.Cyan;
    [SerializeField] private bool deriveVariantFromId = true;

    [Header("Beam")]
    [Tooltip("Receiver post. The beam cells are the cells strictly between this emitter and the receiver.")]
    [SerializeField] private Transform receiver;

    [Header("Door Pairing")]
    [SerializeField] private SlidingDoor pairedDoor;

    // Every enabled gate, so actors can report steps without a scene search. Iterated, never allocated per step.
    private static readonly List<LaserGate> ActiveGates = new List<LaserGate>(8);

    private readonly Vector2Int[] beamCells = new Vector2Int[MaxBeamCells];
    private readonly int[] actorKeys = new int[MaxActors];
    private readonly int[] actorCellIndex = new int[MaxActors];
    private readonly List<int> doorOccupants = new List<int>(MaxActors);
    private int beamCellCount;
    private int actorCount;
    private Vector2Int emitterCell;
    private Vector2Int receiverCell;
    private Vector2Int doorCell;
    private bool doorOpened;
    private bool isCut;
    private bool firstCutIsBox;
    private int firstCutIndex = -1;
    private float lastDoorExitTime = -1f;
    private GateState shownState = GateState.Intact;
    private int shownFirstCut = -1;

    /// <summary>Raised from Update at most once per frame when <see cref="State"/> or <see cref="FirstCutIndex"/> changes.</summary>
    public event System.Action<LaserGate> StateChanged;

    public string GateId => gateId;

    public MechanicColorVariant ColorVariant => colorVariant;

    public SlidingDoor PairedDoor => pairedDoor;

    public Transform Receiver => receiver;

    public GateState State
    {
        get
        {
            if (isCut)
            {
                return GateState.Cut;
            }

            return doorOpened ? GateState.Holding : GateState.Intact;
        }
    }

    public bool IsCut => isCut;

    public int BeamCellCount => beamCellCount;

    /// <summary>Beam cell closest to the emitter that holds an actor or a box; -1 while the beam is whole.</summary>
    public int FirstCutIndex => firstCutIndex;

    /// <summary>True when the cutter at <see cref="FirstCutIndex"/> is a box (the visual ends the beam on its face).</summary>
    public bool FirstCutIsBox => firstCutIsBox;

    public int ActorCutterCount => actorCount;

    public Vector2Int EmitterCell => emitterCell;

    public Vector2Int ReceiverCell => receiverCell;

    public Vector2Int DoorCell => doorCell;

    public int DoorOccupantCount => doorOccupants.Count;

    public Vector2Int GetBeamCell(int index)
    {
        return beamCells[index];
    }

    private void Awake()
    {
        if (deriveVariantFromId)
        {
            colorVariant = MechanicColorPalette.InferFromId(gateId);
        }

        emitterCell = ToCell(transform.position);
        ComputeBeamCells();

        if (pairedDoor != null)
        {
            doorCell = ToCell(pairedDoor.transform.position);
            pairedDoor.SetVariant(colorVariant);
        }
        else
        {
            Debug.LogError("LaserGate " + gateId + " has no paired door.", this);
        }
    }

    private void OnEnable()
    {
        if (!ActiveGates.Contains(this))
        {
            ActiveGates.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveGates.Remove(this);
    }

    private void Update()
    {
        Evaluate();
    }

    /// <summary>Recomputes the cut from actor and box occupancy and drives the door. Allocation-free.</summary>
    private void Evaluate()
    {
        int first = -1;
        for (int i = 0; i < actorCount; i++)
        {
            if (first < 0 || actorCellIndex[i] < first)
            {
                first = actorCellIndex[i];
            }
        }

        bool box = false;
        int boxLimit = first < 0 ? beamCellCount : first;
        for (int i = 0; i < boxLimit; i++)
        {
            if (PushableBox.IsBoxAt(beamCells[i].x, beamCells[i].y, GroundFloorMaxY))
            {
                first = i;
                box = true;
                break;
            }
        }

        // An actor and a box never share a ground cell, but keep the box flag right if they ever do.
        if (!box && first >= 0 && PushableBox.IsBoxAt(beamCells[first].x, beamCells[first].y, GroundFloorMaxY))
        {
            box = true;
        }

        firstCutIndex = first;
        firstCutIsBox = box;
        isCut = first >= 0;

        if (isCut)
        {
            if (!doorOpened)
            {
                doorOpened = true;
                if (pairedDoor != null)
                {
                    pairedDoor.Open();
                }
            }
        }
        else if (doorOpened
                 && doorOccupants.Count == 0
                 && !PushableBox.IsBoxAt(doorCell.x, doorCell.y, GroundFloorMaxY)
                 && !(lastDoorExitTime >= 0f && Time.time - lastDoorExitTime < DoorClearDelay))
        {
            doorOpened = false;
            if (pairedDoor != null)
            {
                pairedDoor.Close();
            }
        }

        GateState state = State;
        if (state != shownState || firstCutIndex != shownFirstCut)
        {
            shownState = state;
            shownFirstCut = firstCutIndex;
            StateChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// Reports an accepted grid step of an actor (player or clone). Call it when the step is accepted, before the
    /// actor starts moving, with <paramref name="to"/> the arrival cell (after a teleporter). Steps off the ground
    /// floor do not cut a beam.
    /// </summary>
    public static void NotifyActorStep(Object actor, Vector3 from, Vector3 to)
    {
        if (actor == null || ActiveGates.Count == 0)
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

        for (int i = 0; i < ActiveGates.Count; i++)
        {
            LaserGate gate = ActiveGates[i];

            // Beam: one update per actor (enter and leave in one call), so walking along the beam never clears it.
            gate.SetActorCell(actorKey, toGround ? gate.IndexOfBeamCell(toX, toZ) : -1);

            // Door occupancy: enter first, then leave (the CollapsingTile order).
            if (toGround && gate.doorCell.x == toX && gate.doorCell.y == toZ
                && !gate.doorOccupants.Contains(actorKey))
            {
                gate.doorOccupants.Add(actorKey);
            }

            if (fromGround && !(sameCell && toGround)
                && gate.doorCell.x == fromX && gate.doorCell.y == fromZ
                && gate.doorOccupants.Remove(actorKey))
            {
                gate.lastDoorExitTime = Time.time;
            }
        }
    }

    /// <summary>Restores every gate in the scene to a whole beam and a closed door. Called at each turn start.</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < ActiveGates.Count; i++)
        {
            ActiveGates[i].ResetGate();
        }
    }

    /// <summary>No actor cutters, empty door cell, whole beam, closed door. Boxes are re-read on the next Update.</summary>
    public void ResetGate()
    {
        actorCount = 0;
        doorOccupants.Clear();
        doorOpened = false;
        isCut = false;
        firstCutIsBox = false;
        firstCutIndex = -1;
        lastDoorExitTime = -1f;

        // A late step report from the previous turn may have reopened the door after the door reset.
        if (pairedDoor != null)
        {
            pairedDoor.ResetDoor();
        }

        if (shownState != GateState.Intact || shownFirstCut != -1)
        {
            shownState = GateState.Intact;
            shownFirstCut = -1;
            StateChanged?.Invoke(this);
        }
    }

    private void SetActorCell(int actorKey, int cellIndex)
    {
        for (int i = 0; i < actorCount; i++)
        {
            if (actorKeys[i] != actorKey)
            {
                continue;
            }

            if (cellIndex >= 0)
            {
                actorCellIndex[i] = cellIndex;
            }
            else
            {
                actorCount--;
                actorKeys[i] = actorKeys[actorCount];
                actorCellIndex[i] = actorCellIndex[actorCount];
            }

            return;
        }

        if (cellIndex >= 0 && actorCount < MaxActors)
        {
            actorKeys[actorCount] = actorKey;
            actorCellIndex[actorCount] = cellIndex;
            actorCount++;
        }
    }

    private int IndexOfBeamCell(int x, int z)
    {
        for (int i = 0; i < beamCellCount; i++)
        {
            if (beamCells[i].x == x && beamCells[i].y == z)
            {
                return i;
            }
        }

        return -1;
    }

    private void ComputeBeamCells()
    {
        beamCellCount = 0;
        if (receiver == null)
        {
            Debug.LogError("LaserGate " + gateId + " has no receiver.", this);
            return;
        }

        receiverCell = ToCell(receiver.position);
        Vector2Int delta = receiverCell - emitterCell;
        if ((delta.x != 0 && delta.y != 0) || delta == Vector2Int.zero)
        {
            Debug.LogError("LaserGate " + gateId + ": emitter " + emitterCell + " and receiver " + receiverCell
                + " must share a row or a column.", this);
            return;
        }

        var step = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
        int length = Mathf.Abs(delta.x + delta.y) - 1;
        if (length > MaxBeamCells)
        {
            Debug.LogError("LaserGate " + gateId + ": beam of " + length + " cells exceeds " + MaxBeamCells + ".", this);
            length = MaxBeamCells;
        }

        for (int i = 0; i < length; i++)
        {
            beamCells[i] = emitterCell + step * (i + 1);
        }

        beamCellCount = length;
        WarnAboutBlockedBeam();
    }

    /// <summary>Design rule: the beam path holds no wall, door or mechanic. Warns only; the beam is never blocked.</summary>
    private void WarnAboutBlockedBeam()
    {
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer < 0)
        {
            return;
        }

        int mask = 1 << wallLayer;
        for (int i = 0; i < beamCellCount; i++)
        {
            var centre = new Vector3(beamCells[i].x, 0.5f, beamCells[i].y);
            Collider[] hits = Physics.OverlapBox(centre, new Vector3(0.2f, 0.3f, 0.2f), Quaternion.identity, mask,
                QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits.Length; h++)
            {
                // Boxes are the one solid thing a beam is meant to meet.
                if (hits[h].GetComponentInParent<PushableBox>() == null)
                {
                    Debug.LogWarning("LaserGate " + gateId + ": beam cell " + beamCells[i] + " holds " + hits[h].name
                        + "; beam paths must stay clear of walls and doors.", this);
                }
            }
        }
    }

    private static Vector2Int ToCell(Vector3 position)
    {
        return new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
    }
}
