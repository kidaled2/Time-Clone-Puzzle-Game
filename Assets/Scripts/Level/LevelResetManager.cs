using System.Collections;
using System.Collections.Generic;
using TimeClone.Player;
using TimeClone.Recording;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelResetManager : MonoBehaviour
{
    [Header("Config")]
    [SerializeField] private LevelConfig levelConfig;

    [Header("References")]
    [SerializeField] private Transform playerStartPosition;
    [SerializeField] private PlayerMovementController player;
    [SerializeField] private PlayerInputHandler inputHandler;
    [SerializeField] private MovementRecorder recorder;
    [SerializeField] private GameObject clonePrefab;
    [SerializeField] private List<PressurePlate> allPlates = new List<PressurePlate>();
    [SerializeField] private List<SlidingDoor> allDoors = new List<SlidingDoor>();

    [Header("Boxes")]
    [SerializeField] private List<PushableBox> allBoxes = new List<PushableBox>();

    [Header("Collapsing Tiles")]
    [SerializeField] private List<CollapsingTile> allTiles = new List<CollapsingTile>();

    [Header("Clone Materials")]
    [SerializeField] private Material cloneMaterial1Body;
    [SerializeField] private Material cloneMaterial1Rim;
    [SerializeField] private Material cloneMaterial2Body;
    [SerializeField] private Material cloneMaterial2Rim;

    // One flash-capable body material per clone slot, reused for every respawn in this scene.
    private readonly List<Material> cloneBodyRuntimeMaterials = new List<Material>(2);

    [Header("Exit")]
    [SerializeField] private LevelExit levelExit;

    [Header("UI")]
    [SerializeField] private GameObject endTurnButton;
    [SerializeField] private CloneCounterUI cloneCounterUI;

    [Header("Timer")]
    [SerializeField] private TurnTimer turnTimer;
    [SerializeField] private TurnTimerUI turnTimerUI;
    [Tooltip("Failure card shown when the timer runs out, before the level restarts.")]
    [SerializeField] private TimeUpBanner timeUpBanner;
    [SerializeField, Min(0f)] private float timeUpRestartDelay = 1.8f;

    /// <summary>
    /// True from level start until the player's first move: the timer is frozen so the player can plan.
    /// Only the first turn has this phase; later turns keep the timer running.
    /// </summary>
    public bool IsPlanning => waitingForFirstMove
        && currentTurn == 1
        && !isResetting
        && !isLevelComplete
        && (turnTimer == null || !turnTimer.IsRunning);

    private int currentTurn = 1;
    private readonly List<List<MovementFrame>> allRecordings = new List<List<MovementFrame>>();
    private readonly List<CloneController> activeClones = new List<CloneController>();
    private Vector3 playerStart;
    private bool isResetting;
    private bool isLevelComplete;
    private bool hasWarnedMissingCloneCounterUI;
    private bool waitingForFirstMove;
    private bool recordingStartedAtTurnStart;
    private float turnRecordingStartTime;
    private bool hasPendingFirstMoveFrame;
    private MovementFrame pendingFirstMoveFrame;
    private Button endTurnControl;

    private void Awake()
    {
        playerStart = playerStartPosition != null && playerStartPosition.gameObject != null
            ? playerStartPosition.position
            : (player != null ? player.transform.position : Vector3.zero);

        SyncBoxReferences();
        SyncTileReferences();
        TryAutoBindEndTurnButton();

        if (turnTimer != null)
        {
            turnTimer.OnTimerExpired += OnTurnTimerExpired;
        }

        if (player != null)
        {
            player.OnMoveConfirmed += OnPlayerFirstMove;
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < cloneBodyRuntimeMaterials.Count; i++)
        {
            if (cloneBodyRuntimeMaterials[i] != null)
            {
                Destroy(cloneBodyRuntimeMaterials[i]);
            }
        }

        cloneBodyRuntimeMaterials.Clear();

        if (endTurnControl != null)
        {
            endTurnControl.onClick.RemoveListener(EndTurn);
        }

        if (turnTimer != null)
        {
            turnTimer.OnTimerExpired -= OnTurnTimerExpired;
        }

        if (player != null)
        {
            player.OnMoveConfirmed -= OnPlayerFirstMove;
        }
    }

    private void Start()
    {
        StartTurn();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            EndTurn();
        }

        UpdateEndTurnInteractivity();

        if (turnTimer != null && turnTimer.IsRunning && turnTimerUI != null)
        {
            turnTimerUI.UpdateDisplay(turnTimer.TimeRemaining);
        }
    }

    /// <summary>
    /// Ends the current turn, stores the recording, and advances/reset flow when allowed.
    /// </summary>
    public void EndTurn()
    {
        if (!CanEndTurn())
        {
            return;
        }

        isResetting = true;
        recorder.StopRecording();
        List<MovementFrame> frames = recorder.GetRecordedFrames();
        EnsureFirstMoveFrameRecorded(frames);
        allRecordings.Add(frames);
        UpdateEndTurnInteractivity();

        StartCoroutine(ResetAndStartNextTurn());
    }

    private bool CanEndTurn()
    {
        return !isResetting
            && !isLevelComplete
            && Time.timeScale > 0f
            && hasPendingFirstMoveFrame
            && levelConfig != null
            && recorder != null
            && currentTurn < levelConfig.maxTurns;
    }

    /// <summary>
    /// Freezes the level once the player reaches the exit: the timer stops and no further
    /// movement or clone command is accepted while the completion sequence plays.
    /// </summary>
    public void HandleLevelCompleted()
    {
        isLevelComplete = true;

        if (turnTimer != null)
        {
            turnTimer.StopTimer();
        }

        if (inputHandler != null)
        {
            inputHandler.SetInputEnabled(false);
        }

        UpdateEndTurnInteractivity();
    }

    private IEnumerator ResetAndStartNextTurn()
    {
        SyncBoxReferences();

        if (levelExit != null)
        {
            levelExit.SetActive(false);
        }

        if (inputHandler != null)
        {
            inputHandler.SetInputEnabled(false);
        }

        yield return new WaitForSeconds(0.3f);

        for (int i = 0; i < allPlates.Count; i++)
        {
            if (allPlates[i] != null)
            {
                allPlates[i].ResetPlate();
            }
        }

        for (int i = 0; i < allDoors.Count; i++)
        {
            if (allDoors[i] != null)
            {
                allDoors[i].ResetDoor();
            }
        }

        for (int i = 0; i < allBoxes.Count; i++)
        {
            if (allBoxes[i] != null)
            {
                allBoxes[i].ResetBox();
            }
        }

        for (int i = 0; i < activeClones.Count; i++)
        {
            if (activeClones[i] != null)
            {
                Destroy(activeClones[i].gameObject);
            }
        }

        activeClones.Clear();

        if (player != null)
        {
            player.TeleportTo(playerStart);
            Physics.SyncTransforms();
        }

        yield return null;

        // After the destroyed clones are gone and the player is back at the start, so no late step
        // report from the previous turn can crack a restored tile.
        for (int i = 0; i < allTiles.Count; i++)
        {
            if (allTiles[i] != null)
            {
                allTiles[i].ResetTile();
            }
        }

        TimedSwitch.ResetAll();
        LaserGate.ResetAll();
        TeleporterPad.ResetAll();
        ResonanceLock.ResetAll();

        currentTurn++;

        for (int i = 0; i < allRecordings.Count; i++)
        {
            SpawnClone(i, allRecordings[i]);
        }

        yield return new WaitForSeconds(0.1f);

        if (levelExit != null)
        {
            levelExit.SetActive(true);
        }

        StartTurn();
        isResetting = false;
    }

    private void OnTurnTimerExpired()
    {
        if (isResetting || isLevelComplete)
        {
            return;
        }

        isResetting = true;
        Debug.Log("[LevelResetManager] Turn timer expired - reloading level.");

        if (turnTimer != null)
        {
            turnTimer.StopTimer();
        }

        if (turnTimerUI != null)
        {
            turnTimerUI.Hide();
        }

        if (inputHandler != null)
        {
            inputHandler.SetInputEnabled(false);
        }

        if (player != null)
        {
            player.StopAllPlayerCoroutines();
        }

        if (timeUpBanner == null)
        {
            timeUpBanner = FindFirstObjectByType<TimeUpBanner>(FindObjectsInactive.Include);
        }

        if (timeUpBanner != null)
        {
            timeUpBanner.Show();
            StartCoroutine(RestartAfterTimeUp());
            return;
        }

        RestartLevel();
    }

    private IEnumerator RestartAfterTimeUp()
    {
        // Scaled time, so pausing on the failure card holds the restart.
        yield return new WaitForSeconds(timeUpRestartDelay);
        RestartLevel();
    }

    private static void RestartLevel()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.buildIndex >= 0)
        {
            SceneManager.LoadScene(activeScene.buildIndex);
        }
        else
        {
            SceneManager.LoadScene(activeScene.path);
        }
    }

    private void StartTurn()
    {
        if (recorder != null)
        {
            recorder.ClearRecording();
        }

        waitingForFirstMove = true;
        hasPendingFirstMoveFrame = false;
        recordingStartedAtTurnStart = false;

        // Once clones exist they replay from the start of the turn, and the player's recording
        // shares that clock so the next turn replays every actor with the same relative timing.
        // Turn 1 has no clones, so its recording still starts with the first move.
        if (HasActiveClones())
        {
            if (recorder != null)
            {
                recorder.StartRecording();
            }

            turnRecordingStartTime = Time.time;
            recordingStartedAtTurnStart = true;
            StartActiveCloneReplays();
        }

        if (inputHandler != null)
        {
            inputHandler.SetInputEnabled(true);
        }

        if (turnTimer != null && currentTurn == 1)
        {
            turnTimer.ResetTimer();
        }

        if (turnTimerUI != null)
        {
            turnTimerUI.Show();
            if (turnTimer != null)
            {
                turnTimerUI.UpdateDisplay(turnTimer.TimeRemaining);
            }
        }

        UpdateCloneUI();
        Debug.Log($"[LevelResetManager] Turn {currentTurn} started.");
    }

    private void OnPlayerFirstMove(Vector2 inputDirection, Vector3 targetPosition)
    {
        if (!waitingForFirstMove)
        {
            return;
        }

        waitingForFirstMove = false;
        float firstMoveTime = recordingStartedAtTurnStart ? Time.time - turnRecordingStartTime : 0f;
        pendingFirstMoveFrame = new MovementFrame(firstMoveTime, inputDirection, targetPosition);
        hasPendingFirstMoveFrame = true;

        if (recorder != null && !recordingStartedAtTurnStart)
        {
            recorder.StartRecording();
        }

        if (turnTimer != null && !turnTimer.IsRunning)
        {
            turnTimer.ResumeTimer();
        }
    }

    private bool HasActiveClones()
    {
        for (int i = 0; i < activeClones.Count; i++)
        {
            if (activeClones[i] != null)
            {
                return true;
            }
        }

        return false;
    }

    private void StartActiveCloneReplays()
    {
        for (int i = 0; i < activeClones.Count; i++)
        {
            if (activeClones[i] != null)
            {
                activeClones[i].StartReplay();
            }
        }
    }

    private void EnsureFirstMoveFrameRecorded(List<MovementFrame> frames)
    {
        if (!hasPendingFirstMoveFrame)
        {
            return;
        }

        if (frames.Count == 0 || !IsSameMoveFrame(frames[0], pendingFirstMoveFrame))
        {
            frames.Insert(0, pendingFirstMoveFrame);
        }

        hasPendingFirstMoveFrame = false;
    }

    private static bool IsSameMoveFrame(MovementFrame a, MovementFrame b)
    {
        const float positionTolerance = 0.001f;
        return a.inputDirection == b.inputDirection &&
               Vector3.SqrMagnitude(a.worldPosition - b.worldPosition) <= positionTolerance * positionTolerance;
    }

    private Material GetCloneBodyRuntimeMaterial(int index, Material source)
    {
        if (source == null)
        {
            return null;
        }

        while (cloneBodyRuntimeMaterials.Count <= index)
        {
            cloneBodyRuntimeMaterials.Add(null);
        }

        Material runtimeMaterial = cloneBodyRuntimeMaterials[index];
        if (runtimeMaterial == null)
        {
            // The step flash animates emission, so the clone needs its own copy instead of editing the asset.
            runtimeMaterial = new Material(source) { name = source.name + " (Runtime)" };
            runtimeMaterial.EnableKeyword("_EMISSION");
            runtimeMaterial.SetColor("_EmissionColor", Color.black);
            cloneBodyRuntimeMaterials[index] = runtimeMaterial;
        }

        return runtimeMaterial;
    }

    private void SpawnClone(int index, List<MovementFrame> frames)
    {
        if (clonePrefab == null)
        {
            Debug.LogWarning("[LevelResetManager] Clone prefab is not assigned.");
            return;
        }

        GameObject cloneGameObject = Instantiate(clonePrefab, playerStart, Quaternion.identity);
        cloneGameObject.name = $"Clone_{index + 1}";

        CloneController controller = cloneGameObject.GetComponent<CloneController>();
        if (controller == null)
        {
            Debug.LogWarning("[LevelResetManager] Clone prefab is missing CloneController.");
            return;
        }

        // Clone 3 mixes the two existing palettes (clone 1 body, clone 2 glow) instead of adding a colour;
        // its status ring is a cyan square, so each clone differs from the others in at least one cue.
        Material bodyMaterial = index == 1 ? cloneMaterial2Body : cloneMaterial1Body;
        Material rimMaterial = index == 0 ? cloneMaterial1Rim : cloneMaterial2Rim;

        if (bodyMaterial == null)
        {
            bodyMaterial = cloneMaterial1Body;
        }

        if (rimMaterial == null)
        {
            rimMaterial = cloneMaterial1Rim;
        }

        Material sourceBodyMaterial = bodyMaterial;
        bodyMaterial = GetCloneBodyRuntimeMaterial(index, bodyMaterial);

        controller.Initialize(
            actorId: $"Clone_{index + 1}",
            frames: frames,
            bodyMat: bodyMaterial,
            rimMat: rimMaterial,
            moveSpeed: 8f);

        activeClones.Add(controller);

        if (VFXManager.Instance != null)
        {
            if (bodyMaterial != null)
            {
                VFXManager.Instance.PlayCloneSpawn(playerStart, sourceBodyMaterial.color);
            }
            else
            {
                VFXManager.Instance.PlayCloneSpawn(playerStart);
            }
        }
    }

    private void TryAutoBindEndTurnButton()
    {
        if (endTurnButton == null)
        {
            return;
        }

        endTurnControl = endTurnButton.GetComponent<Button>();
        if (endTurnControl == null)
        {
            return;
        }

        endTurnControl.onClick.AddListener(EndTurn);
        UpdateEndTurnInteractivity();
    }

    private void UpdateEndTurnInteractivity()
    {
        if (endTurnControl != null)
        {
            endTurnControl.interactable = CanEndTurn();
        }
    }

    private void UpdateCloneUI()
    {
        if (cloneCounterUI == null)
        {
            if (!hasWarnedMissingCloneCounterUI)
            {
                Debug.LogWarning("[LevelResetManager] cloneCounterUI is not assigned.");
                hasWarnedMissingCloneCounterUI = true;
            }

            return;
        }

        int maxTurnsForUi = levelConfig != null ? levelConfig.maxTurns : 0;
        cloneCounterUI.UpdateCloneDisplay(currentTurn, maxTurnsForUi);
    }

    private void SyncTileReferences()
    {
        allTiles.RemoveAll(tile => tile == null);

        CollapsingTile[] sceneTiles = FindObjectsByType<CollapsingTile>(FindObjectsSortMode.None);
        for (int i = 0; i < sceneTiles.Length; i++)
        {
            if (!allTiles.Contains(sceneTiles[i]))
            {
                allTiles.Add(sceneTiles[i]);
            }
        }
    }

    private void SyncBoxReferences()
    {
        allBoxes.RemoveAll(box => box == null);

        PushableBox[] sceneBoxes = FindObjectsByType<PushableBox>(FindObjectsSortMode.None);
        for (int i = 0; i < sceneBoxes.Length; i++)
        {
            if (!allBoxes.Contains(sceneBoxes[i]))
            {
                allBoxes.Add(sceneBoxes[i]);
            }
        }
    }
}

