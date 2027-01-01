using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the volcano levels (31-40) from the text maps in VolcanoLevelMaps, so a layout change is one edited map and one
/// menu click. Each level starts as a copy of an older level (HUD, camera, lights, managers) and gets its own tiles,
/// edges and mechanics from the prefabs. Afterwards: Export Level Layouts, build_backdrops.py, Build Backdrop Assets, then
/// Place Volcano Backdrops. Safe to re-run: an existing scene keeps its GUID and its copied objects.
/// </summary>
public static class VolcanoLevelBuilder
{
    private const string SceneFolder = "Assets/Scenes/";
    private const string ConfigFolder = "Assets/Configs/Levels/";
    private const string PlainSource = "Level_26";
    private const string LockSource = "Level_30";
    private const float BannerClearance = 0.85f;
    private static readonly string[] ColorNames = { "Cyan", "Magenta", "Amber" };

    private static readonly HashSet<string> Replaced = new HashSet<string>
    {
        "Tile_Gray", "Tile_Dark", "InvisibleWall", "PressurePlate", "SlidingDoor", "LaserEmitter", "LaserReceiver",
        "TeleporterPad", "TimedSwitch", "Box", "CollapsingTile", "Wall", "UpperFloorTile"
    };

    [MenuItem("Temporal Echo/Levels/Build Volcano Levels")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("Build Volcano Levels: leave Play mode and save the open scene first.");
            return;
        }

        AddToBuildSettings();
        foreach (VolcanoLevelMap map in VolcanoLevelMaps.All)
        {
            BuildConfig(map);
            BuildScene(map);
        }

        LinkPreviousLevel();
        AssetDatabase.SaveAssets();
        Debug.Log("Build Volcano Levels: " + VolcanoLevelMaps.All.Length + " scenes.");
    }

    /// <summary>Places the baked environment in the volcano levels only, so older scenes are not rewritten.</summary>
    [MenuItem("Temporal Echo/Levels/Place Volcano Backdrops")]
    public static void PlaceBackdrops()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("Place Volcano Backdrops: leave Play mode and save the open scene first.");
            return;
        }

        foreach (VolcanoLevelMap map in VolcanoLevelMaps.All)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath(map.Level), OpenSceneMode.Single);
            BackdropBuilder.Place(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static string ScenePath(int level)
    {
        return SceneFolder + "Level_" + level + ".unity";
    }

    private static int BuildIndex(int level)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        return Array.FindIndex(scenes, s => s.path == ScenePath(level));
    }

    private static void AddToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (VolcanoLevelMap map in VolcanoLevelMaps.All)
        {
            string path = ScenePath(map.Level);
            if (!File.Exists(path))
            {
                AssetDatabase.CopyAsset(SceneFolder + (map.HasLock ? LockSource : PlainSource) + ".unity", path);
            }

            if (!scenes.Exists(s => s.path == path))
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void BuildConfig(VolcanoLevelMap map)
    {
        string path = ConfigFolder + "LevelConfig_" + map.Level + ".asset";
        var config = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<LevelConfig>();
            AssetDatabase.CreateAsset(config, path);
        }

        config.levelName = "Level_" + map.Level;
        config.levelIndex = map.Level;
        config.maxTurns = 3;
        config.nextSceneIndex = Mathf.Max(0, BuildIndex(map.Level + 1));
        config.nextSceneName = config.nextSceneIndex > 0 ? "Level_" + (map.Level + 1) : "MainMenu";
        EditorUtility.SetDirty(config);
    }

    /// <summary>Level 30 used to end the campaign; it now leads to the first volcano level.</summary>
    private static void LinkPreviousLevel()
    {
        int first = VolcanoLevelMaps.All[0].Level;
        var config = AssetDatabase.LoadAssetAtPath<LevelConfig>(ConfigFolder + "LevelConfig_" + (first - 1) + ".asset");
        config.nextSceneIndex = BuildIndex(first);
        config.nextSceneName = "Level_" + first;
        EditorUtility.SetDirty(config);

        Scene scene = EditorSceneManager.OpenScene(ScenePath(first - 1), OpenSceneMode.Single);
        SetExitTarget(Find<LevelExit>(scene), first);
        EditorSceneManager.SaveScene(scene);
    }

    private static void SetExitTarget(LevelExit exit, int nextLevel)
    {
        int index = Mathf.Max(0, BuildIndex(nextLevel));
        var data = new SerializedObject(exit);
        data.FindProperty("nextSceneIndex").intValue = index;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildScene(VolcanoLevelMap map)
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath(map.Level), OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            RemoveReplaced(root.transform);
        }

        Transform floor = Root(scene, "Floor");
        Transform edges = Root(scene, "FloorEdges");
        Transform collapsing = Root(scene, "CollapsingPath");
        var plates = new List<PressurePlate>();
        var doors = new Dictionary<char, SlidingDoor>();
        var boxes = new List<PushableBox>();
        var tiles = new List<CollapsingTile>();
        var rings = new List<PressurePlate>();
        var pads = new Dictionary<char, TeleporterPad>();

        foreach (Vector2Int cell in map.Cells())
        {
            char c = map[cell];
            if (char.IsUpper(c) && c != 'S' && c != 'E')
            {
                string label = c == 'R' ? "ResonanceGate" : ColorNames[map.ColorOf(c)] + "Door";
                GameObject door = Spawn("Mechanics/SlidingDoor", label, cell, 0.5f, null, scene);
                door.transform.rotation = Quaternion.Euler(0f, map.IsOpen(cell + Vector2Int.up) ? 0f : 90f, 0f);
                doors[c] = door.GetComponent<SlidingDoor>();
                Set(doors[c], "colorVariant", c == 'R' ? 1 : map.ColorOf(c));
            }
        }

        foreach (Vector2Int cell in map.Cells())
        {
            char c = map[cell];
            if (c == 'x')
            {
                GameObject tile = Spawn("Mechanics/CollapsingTile", "CollapsingTile_" + cell.x + "_" + cell.y, cell, 0f, collapsing, scene);
                tiles.Add(tile.GetComponent<CollapsingTile>());
                Set(tiles[tiles.Count - 1], "collapseDelay", map.CollapseDelay);
                continue;
            }

            Spawn((cell.x + cell.y) % 2 == 0 ? "Environment/Tile_Dark" : "Environment/Tile_Gray", "Floor_" + cell.x + "_" + cell.y, cell, 0f, floor, scene);
            switch (c)
            {
                case 'S':
                    Root(scene, "Player").position = At(cell, 0.5f);
                    Root(scene, "PlayerStartPosition").position = At(cell, 0.5f);
                    break;
                case 'E':
                    Root(scene, "LevelExit").position = At(cell, 0.03f);
                    break;
                case 'a':
                case 'b':
                case 'c':
                    int color = map.ColorOf(c);
                    var plate = Spawn("Mechanics/PressurePlate", ColorNames[color] + "Plate", cell, 0.05f, null, scene).GetComponent<PressurePlate>();
                    Set(plate, "plateId", "Plate_" + (color + 1));
                    Set(plate, "pairedDoor", doors[char.ToUpperInvariant(c)]);
                    plates.Add(plate);
                    break;
                case 't':
                case 'u':
                    int switchColor = map.ColorOf(c);
                    var timed = Spawn("Mechanics/TimedSwitch", ColorNames[switchColor] + "Switch", cell, 0.05f, null, scene).GetComponent<TimedSwitch>();
                    Set(timed, "switchId", "Switch_" + (switchColor + 1));
                    Set(timed, "openDuration", map.OpenDuration);
                    Set(timed, "pairedDoor", doors[char.ToUpperInvariant(c)]);
                    break;
                case 'r':
                    var ring = Spawn("Mechanics/PressurePlate", "Ring_" + (rings.Count + 1), cell, 0.05f, null, scene).GetComponent<PressurePlate>();
                    Set(ring, "plateId", ring.name);
                    Set(ring, "colorVariant", 1);
                    Set(ring, "deriveVariantFromId", false);
                    rings.Add(ring);
                    plates.Add(ring);
                    break;
                case 'k':
                    boxes.Add(Spawn("Mechanics/Box", boxes.Count == 0 ? "Box" : "Box_2", cell, 0.5f, null, scene).GetComponent<PushableBox>());
                    break;
                case '1':
                case '2':
                    bool second = pads.ContainsKey(c);
                    var pad = Spawn("Mechanics/TeleporterPad", (c == '1' ? "PadCircle_" : "PadSquare_") + (second ? "B" : "A"), cell, 0.05f, null, scene)
                        .GetComponent<TeleporterPad>();
                    Set(pad, "shape", c == '1' ? 0 : 1);
                    if (second)
                    {
                        Set(pad, "partner", pads[c]);
                        Set(pads[c], "partner", pad);
                    }

                    pads[c] = pad;
                    break;
            }
        }

        foreach (char beam in "lm")
        {
            Vector2Int from, to;
            if (!map.Beam(beam, out from, out to))
            {
                continue;
            }

            int color = map.ColorOf(beam);
            foreach (Vector2Int post in new[] { from, to })
            {
                Spawn((post.x + post.y) % 2 == 0 ? "Environment/Tile_Dark" : "Environment/Tile_Gray", "Floor_" + post.x + "_" + post.y, post, 0f, floor, scene);
            }

            GameObject receiver = Spawn("Mechanics/LaserReceiver", ColorNames[color] + "Receiver", to, 0.5f, null, scene);
            var gate = Spawn("Mechanics/LaserEmitter", ColorNames[color] + "Emitter", from, 0.5f, null, scene).GetComponent<LaserGate>();
            Set(gate, "gateId", "Gate_" + (color + 1));
            Set(gate, "receiver", receiver.transform);
            Set(gate, "pairedDoor", doors[char.ToUpperInvariant(beam)]);
        }

        foreach (Vector2Int cell in map.Edges())
        {
            Spawn("Core/InvisibleWall", "Edge_" + cell.x + "_" + cell.y, cell, 0.5f, edges, scene);
        }

        if (map.HasLock)
        {
            BuildLock(scene, rings, doors['R']);
        }

        var manager = new SerializedObject(Find<LevelResetManager>(scene));
        manager.FindProperty("levelConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LevelConfig>(ConfigFolder + "LevelConfig_" + map.Level + ".asset");
        SetList(manager.FindProperty("allPlates"), plates.ToArray());
        SetList(manager.FindProperty("allDoors"), new List<SlidingDoor>(doors.Values).ToArray());
        SetList(manager.FindProperty("allBoxes"), boxes.ToArray());
        SetList(manager.FindProperty("allTiles"), tiles.ToArray());
        manager.ApplyModifiedPropertiesWithoutUndo();

        SetExitTarget(Find<LevelExit>(scene), map.Level + 1);
        Set(Find<TurnTimer>(scene), "turnDuration", map.TimeLimit);
        FrameBoard(scene, map);
        EnvironmentArtBuilder.CombineStaticFloor(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void BuildLock(Scene scene, List<PressurePlate> rings, SlidingDoor gate)
    {
        Transform symbols = Root(scene, "PlateSymbols");
        for (int i = symbols.childCount - 1; i >= 0; i--)
        {
            Transform symbol = symbols.GetChild(i);
            if (i < rings.Count)
            {
                Vector3 p = rings[i].transform.position;
                symbol.position = new Vector3(p.x, symbol.position.y, p.z);
            }
            else
            {
                Object.DestroyImmediate(symbol.gameObject);
            }
        }

        var data = new SerializedObject(Find<ResonanceLock>(scene));
        SetList(data.FindProperty("sequence").GetArrayElementAtIndex(0).FindPropertyRelative("plates"), rings.ToArray());
        data.FindProperty("gate").objectReferenceValue = gate;
        data.ApplyModifiedPropertiesWithoutUndo();

        // The source level shows three clones; these levels use two, so the panel goes back to its normal width.
        foreach (RectTransform rect in Root(scene, "GameCanvas").GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.name == "CloneCounterPanel")
            {
                rect.sizeDelta = new Vector2(270f, rect.sizeDelta.y);
            }
        }
    }

    /// <summary>
    /// Centres the ambient particles on the board and looks slightly past it, so the far corner stays clear of the
    /// planning banner.
    /// </summary>
    private static void FrameBoard(Scene scene, VolcanoLevelMap map)
    {
        Rect bounds = map.Bounds();
        var centre = new Vector3(bounds.center.x, 0f, bounds.center.y);
        Transform view = Root(scene, "Main Camera");
        view.position = new Vector3(10f + centre.x - BannerClearance, 14f, -10f + centre.z + BannerClearance);
        view.GetComponent<Camera>().orthographicSize = 5.6f;
        Set(view.GetComponent<OrthographicBoardFraming>(), "minimumWidth", (bounds.width + bounds.height) / Mathf.Sqrt(2f) + 1f);

        Transform motes = Root(scene, "AmbientMotes");
        motes.position = new Vector3(centre.x, motes.position.y, centre.z);
    }

    private static void RemoveReplaced(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            RemoveReplaced(parent.GetChild(i));
        }

        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(parent.gameObject);
        if (source != null && Replaced.Contains(source.name) && PrefabUtility.IsOutermostPrefabInstanceRoot(parent.gameObject))
        {
            Object.DestroyImmediate(parent.gameObject);
        }
    }

    private static Vector3 At(Vector2Int cell, float y)
    {
        return new Vector3(cell.x, y, cell.y);
    }

    private static GameObject Spawn(string prefab, string name, Vector2Int cell, float y, Transform parent, Scene scene)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + prefab + ".prefab");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.position = At(cell, y);
        return instance;
    }

    private static Transform Root(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name)
            {
                return root.transform;
            }
        }

        var created = new GameObject(name);
        SceneManager.MoveGameObjectToScene(created, scene);
        return created.transform;
    }

    private static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }

        throw new InvalidOperationException(scene.name + " has no " + typeof(T).Name + ".");
    }

    private static void Set(Object target, string field, object value)
    {
        var data = new SerializedObject(target);
        SerializedProperty property = data.FindProperty(field);
        if (value is float) property.floatValue = (float)value;
        else if (value is bool) property.boolValue = (bool)value;
        else if (value is string) property.stringValue = (string)value;
        else if (value is int) property.intValue = (int)value;
        else property.objectReferenceValue = (Object)value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetList(SerializedProperty list, Object[] values)
    {
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
