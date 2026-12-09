using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ground-floor tile that cracks when an actor steps onto it and collapses <see cref="collapseDelay"/>
/// seconds after the last actor has left. A collapsed tile opens a Wall-layer blocker (the same blocking
/// path a closed <see cref="SlidingDoor"/> uses), so the player bumps and a replaying clone waits.
/// Occupancy is logical: it follows accepted grid steps (player and clones report the same events), not
/// physics triggers, so a clone replay reproduces the player's recorded result. Every turn reset restores it.
/// </summary>
public class CollapsingTile : MonoBehaviour
{
    public enum TileState
    {
        Intact,
        Cracked,
        Collapsed
    }

    [Header("Rule")]
    [Tooltip("Seconds between the last actor leaving the tile and the tile collapsing.")]
    [SerializeField, Min(0.05f)] private float collapseDelay = 1f;

    [Header("References")]
    [Tooltip("Wall-layer collider enabled while the tile is collapsed.")]
    [SerializeField] private BoxCollider holeBlocker;

    // Every enabled tile, so actors can report steps without a scene search. Iterated, never allocated per step.
    private static readonly List<CollapsingTile> ActiveTiles = new List<CollapsingTile>(16);
    private static readonly Collider[] BoxHits = new Collider[8];
    private static readonly Vector3 BoxCheckHalfExtents = new Vector3(0.3f, 0.3f, 0.3f);
    private const float GroundFloorMaxY = 1.2f;
    private const float BoxCheckY = 0.5f;

    private readonly List<int> occupants = new List<int>(4);
    private Vector2Int cell;
    private TileState state = TileState.Intact;
    private float countdownStartTime = -1f;
    private float collapseTime = -1f;
    private int wallLayerMask;

    /// <summary>Current logical state.</summary>
    public TileState State => state;

    /// <summary>Grid cell (x, z) this tile covers.</summary>
    public Vector2Int Cell => cell;

    /// <summary>Seconds between the last actor leaving and the collapse.</summary>
    public float CollapseDelay => collapseDelay;

    /// <summary>True while the tile is cracked, empty and counting down to collapse.</summary>
    public bool IsCountingDown => state == TileState.Cracked && countdownStartTime >= 0f;

    /// <summary>Countdown progress 0-1 (1 = collapse); 0 while no countdown runs.</summary>
    public float CountdownNormalized => IsCountingDown
        ? Mathf.Clamp01((Time.time - countdownStartTime) / collapseDelay)
        : 0f;

    /// <summary>Seconds left before the collapse; collapseDelay while no countdown runs, 0 once collapsed.</summary>
    public float CountdownRemaining
    {
        get
        {
            if (state == TileState.Collapsed)
            {
                return 0f;
            }

            return IsCountingDown ? Mathf.Max(0f, collapseDelay - (Time.time - countdownStartTime)) : collapseDelay;
        }
    }

    /// <summary>Seconds since the tile collapsed (negative when it is not collapsed). Drives the fall animation.</summary>
    public float TimeSinceCollapse => state == TileState.Collapsed ? Time.time - collapseTime : -1f;

    /// <summary>Number of actors logically standing on the tile.</summary>
    public int OccupantCount => occupants.Count;

    private void Awake()
    {
        Vector3 position = transform.position;
        cell = new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));

        int wallLayer = LayerMask.NameToLayer("Wall");
        wallLayerMask = wallLayer >= 0 ? 1 << wallLayer : 0;

        if (holeBlocker == null)
        {
            Transform blocker = transform.Find("HoleBlocker");
            if (blocker != null)
            {
                holeBlocker = blocker.GetComponent<BoxCollider>();
            }
        }

        if (holeBlocker != null && wallLayer >= 0)
        {
            holeBlocker.gameObject.layer = wallLayer;
        }

        ApplyBlocker();
    }

    private void OnEnable()
    {
        if (!ActiveTiles.Contains(this))
        {
            ActiveTiles.Add(this);
        }
    }

    private void OnDisable()
    {
        ActiveTiles.Remove(this);
    }

    private void Update()
    {
        if (state != TileState.Cracked || occupants.Count > 0 || countdownStartTime < 0f)
        {
            return;
        }

        // A box resting on a cracked tile holds it up; the countdown restarts once the box is pushed off.
        if (HasBoxOnTile())
        {
            countdownStartTime = Time.time;
            return;
        }

        if (Time.time - countdownStartTime >= collapseDelay)
        {
            Collapse();
        }
    }

    /// <summary>
    /// Reports an accepted grid step of an actor (player or clone). Call it when the step is accepted,
    /// before the actor starts moving. Steps off the ground floor are ignored.
    /// </summary>
    public static void NotifyActorStep(Object actor, Vector3 from, Vector3 to)
    {
        if (actor == null)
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

        // Enter first, so a tile never sees a zero-occupant gap when an actor steps between two tiles.
        for (int i = 0; i < ActiveTiles.Count; i++)
        {
            CollapsingTile tile = ActiveTiles[i];
            if (toGround && tile.cell.x == toX && tile.cell.y == toZ)
            {
                tile.AddOccupant(actorKey);
            }
        }

        if (!fromGround || (fromX == toX && fromZ == toZ && toGround))
        {
            return;
        }

        for (int i = 0; i < ActiveTiles.Count; i++)
        {
            CollapsingTile tile = ActiveTiles[i];
            if (tile.cell.x == fromX && tile.cell.y == fromZ)
            {
                tile.RemoveOccupant(actorKey);
            }
        }
    }

    /// <summary>True when a collapsed tile covers the given ground-floor world position.</summary>
    public static bool IsHoleAt(Vector3 worldPosition)
    {
        if (worldPosition.y >= GroundFloorMaxY)
        {
            return false;
        }

        int x = Mathf.RoundToInt(worldPosition.x);
        int z = Mathf.RoundToInt(worldPosition.z);
        for (int i = 0; i < ActiveTiles.Count; i++)
        {
            CollapsingTile tile = ActiveTiles[i];
            if (tile.state == TileState.Collapsed && tile.cell.x == x && tile.cell.y == z)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Restores the intact tile: clears occupants and countdown and closes the blocker.</summary>
    public void ResetTile()
    {
        occupants.Clear();
        state = TileState.Intact;
        countdownStartTime = -1f;
        collapseTime = -1f;
        ApplyBlocker();
    }

    private void AddOccupant(int actorKey)
    {
        if (state == TileState.Collapsed)
        {
            return;
        }

        if (!occupants.Contains(actorKey))
        {
            occupants.Add(actorKey);
        }

        state = TileState.Cracked;
        countdownStartTime = -1f;
    }

    private void RemoveOccupant(int actorKey)
    {
        if (!occupants.Remove(actorKey))
        {
            return;
        }

        if (occupants.Count == 0 && state == TileState.Cracked)
        {
            countdownStartTime = Time.time;
        }
    }

    private void Collapse()
    {
        state = TileState.Collapsed;
        countdownStartTime = -1f;
        collapseTime = Time.time;
        ApplyBlocker();
    }

    private void ApplyBlocker()
    {
        if (holeBlocker != null)
        {
            holeBlocker.enabled = state == TileState.Collapsed;
        }
    }

    private bool HasBoxOnTile()
    {
        if (wallLayerMask == 0)
        {
            return false;
        }

        int hitCount = Physics.OverlapBoxNonAlloc(
            new Vector3(cell.x, BoxCheckY, cell.y),
            BoxCheckHalfExtents,
            BoxHits,
            Quaternion.identity,
            wallLayerMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            if (BoxHits[i].TryGetComponent(out PushableBox _))
            {
                return true;
            }
        }

        return false;
    }
}
