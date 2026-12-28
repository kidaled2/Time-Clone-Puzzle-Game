using System.Collections.Generic;
using System.IO;
using TimeClone.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the living main menu: the three level environments, the small board with the robot, its echoes, plates, doors and exit,
/// the level lighting and camera, and the title. Needs the "Menu_*" grounds from build_backdrops.py (then Build Backdrop
/// Assets) and the title from build_title.py. Safe to re-run; it replaces its own "Menu3D" root.
/// </summary>
public static class MenuSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string RootName = "Menu3D";
    private const string TitlePath = "Assets/Images/Title_TemporalEcho.png";
    private const string ShadePath = "Assets/Textures/UI/Menu_Shade.png";
    private const string MarkMeshPath = "Assets/Models/Environment/Menu_StepMark.asset";
    private const float CameraSize = 4.9f;
    private const float MinimumWidth = 9.6f;
    private const int MarkCount = 9; // steps in the first two tracks of MenuBackdropShow

    // Board cells as in menu_layout (build_backdrops.py). The screen centre is on ViewCell, every actor starts on StartCell.
    private static readonly Vector2Int ViewCell = new Vector2Int(4, 2);
    private static readonly Vector2Int StartCell = new Vector2Int(4, 0);
    private static readonly string[] Themes = { "Lab", "City", "Rainforest" };
    private static readonly Color Navy = new Color(0.02f, 0.025f, 0.07f, 1f);

    [MenuItem("Temporal Echo/Art/Build Main Menu")]
    public static void Build()
    {
        Scene active = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || active.isDirty)
        {
            Debug.LogError("Build Main Menu: leave Play mode and save the open scene first.");
            return;
        }

        Sprite title = ImportSprite(TitlePath);
        Sprite shade = BuildShade();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject old = GameObject.Find(RootName);
        if (old != null)
        {
            Object.DestroyImmediate(old);
        }

        var root = new GameObject(RootName);
        Camera camera = SetUpCamera();
        SetUpLight(root.transform);
        Image fade = SetUpCanvas(title, shade);
        SetUpLayout(camera);

        var themes = new GameObject[Themes.Length];
        var clearColors = new Color[Themes.Length];
        for (int i = 0; i < Themes.Length; i++)
        {
            themes[i] = BuildTheme(root.transform, Themes[i]);
            themes[i].SetActive(i == 0);
            clearColors[i] = BackdropBuilder.ClearColor(i);
        }

        camera.backgroundColor = clearColors[0];
        var show = new GameObject("Show").transform;
        show.SetParent(root.transform, false);
        show.localPosition = CellPosition(StartCell, 0f);
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Core/Player.prefab");
        var clone = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Clone.prefab");
        Transform robot = BuildActor(show, player, "Robot", null);
        var echoes = new[]
        {
            BuildActor(show, clone, "Echo_1", "Assets/Materials/Clones/CloneMaterial_1.mat"),
            BuildActor(show, clone, "Echo_2", "Assets/Materials/Clones/CloneMaterial_2.mat")
        };
        var echoColors = new[]
        {
            MechanicColorPalette.GetAccent(MechanicColorVariant.Cyan), MechanicColorPalette.GetAccent(MechanicColorVariant.Magenta)
        };

        var doors = new[]
        {
            BuildDoor(root.transform, new Vector2Int(7, 1), MechanicColorVariant.Cyan),
            BuildDoor(root.transform, new Vector2Int(4, 4), MechanicColorVariant.Magenta)
        };
        var plates = new[]
        {
            BuildPlate(root.transform, new Vector2Int(1, 0), "Plate_1", doors[0]),
            BuildPlate(root.transform, new Vector2Int(7, 3), "Plate_2", doors[1])
        };
        BuildExit(root.transform, new Vector2Int(4, 7));
        BuildVfx(root.transform);

        var motes = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/AmbientMotes.prefab"), root.transform);
        motes.transform.localPosition = new Vector3(0f, 1.2f, 0f);

        var data = new SerializedObject(show.gameObject.AddComponent<MenuBackdropShow>());
        data.FindProperty("menuCamera").objectReferenceValue = camera;
        data.FindProperty("fade").objectReferenceValue = fade;
        data.FindProperty("robot").objectReferenceValue = robot;
        SetArray(data.FindProperty("themes"), themes);
        SetArray(data.FindProperty("echoes"), echoes);
        SetArray(data.FindProperty("marks"), BuildMarks(show, echoColors));
        SetArray(data.FindProperty("plates"), plates);
        SetArray(data.FindProperty("doors"), doors);
        SetColors(data.FindProperty("clearColors"), clearColors);
        SetColors(data.FindProperty("echoColors"), echoColors);
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static Camera SetUpCamera()
    {
        var camera = Camera.main;
        camera.orthographic = true;
        camera.orthographicSize = CameraSize;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.transform.rotation = Quaternion.Euler(45f, -45f, 0f);
        camera.transform.position = -camera.transform.forward * 20f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var framing = camera.GetComponent<OrthographicBoardFraming>();
        if (framing == null)
        {
            framing = camera.gameObject.AddComponent<OrthographicBoardFraming>();
        }

        var data = new SerializedObject(framing);
        data.FindProperty("minimumWidth").floatValue = MinimumWidth;
        data.ApplyModifiedPropertiesWithoutUndo();

        // Same grading as the levels, so the environments look alike in both places.
        var volume = GameObject.Find("GlobalPostProcessVolume").GetComponent<Volume>();
        string[] profiles = AssetDatabase.FindAssets("LevelPostProcess t:VolumeProfile");
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AssetDatabase.GUIDToAssetPath(profiles[0]));
        EditorUtility.SetDirty(volume);
        return camera;
    }

    private static void SetUpLayout(Camera camera)
    {
        Transform canvas = GameObject.Find("GameCanvas").transform;
        var layout = camera.GetComponent<MenuLayout>();
        if (layout == null)
        {
            layout = camera.gameObject.AddComponent<MenuLayout>();
        }

        var data = new SerializedObject(layout);
        data.FindProperty("canvasRect").objectReferenceValue = canvas;
        data.FindProperty("boardHalfWidth").floatValue = 4.7f;
        data.FindProperty("boardHalfHeight").floatValue = 3.2f;
        data.FindProperty("tallBoardRise").floatValue = 0.6f;
        data.FindProperty("menuPanel").objectReferenceValue = canvas.Find("MainMenuPanel");
        data.FindProperty("audioPanel").objectReferenceValue = canvas.Find("AudioSettingsPanel");
        data.FindProperty("logo").objectReferenceValue = canvas.Find("MainMenuPanel/Logo");
        data.FindProperty("shade").objectReferenceValue = canvas.Find("BackgroundDimOverlay");
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Key, rim and ambient light of the levels.</summary>
    private static void SetUpLight(Transform root)
    {
        Light key = AddLight(root, "Key Light", new Vector3(50f, 51.3f, 0f), new Color(1f, 0.94f, 0.86f), 1.15f);
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.75f;
        AddLight(root, "Rim Light", new Vector3(28f, 150f, 0f), new Color(0.42f, 0.62f, 1f), 0.55f);
        RenderSettings.sun = key;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.30f, 0.34f, 0.52f);
        RenderSettings.ambientEquatorColor = new Color(0.17f, 0.18f, 0.30f);
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.06f, 0.11f);
    }

    private static Light AddLight(Transform root, string name, Vector3 angles, Color color, float intensity)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.rotation = Quaternion.Euler(angles);
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        return light;
    }

    private static GameObject BuildTheme(Transform root, string theme)
    {
        var holder = new GameObject("Theme_" + theme);
        holder.transform.SetParent(root, false);
        PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/Backdrop_" + theme + ".prefab"), holder.transform);

        var ground = new GameObject("Ground");
        ground.transform.SetParent(holder.transform, false);
        ground.AddComponent<MeshFilter>().sharedMesh =
            AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/Environment/Grounds/Ground_Menu_" + theme + ".asset");
        var renderer = ground.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/Mat_LevelGround_" + theme + ".mat");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return holder;
    }

    private static Vector3 CellPosition(Vector2Int cell, float y)
    {
        return new Vector3(cell.x - ViewCell.x, y, cell.y - ViewCell.y);
    }

    /// <summary>The look, step squash and trail of an actor, without input, recording or replay.</summary>
    private static Transform BuildActor(Transform show, GameObject prefab, string name, string bodyMaterial)
    {
        var actor = new GameObject(name) { layer = prefab.layer };
        actor.transform.SetParent(show, false);
        actor.transform.localPosition = Vector3.up * 0.5f;
        Transform visual = Object.Instantiate(prefab.transform.Find("Character_Root"), actor.transform);
        visual.name = "Character_Root";
        foreach (MeshRenderer renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.name.StartsWith("EyeHappy"))
            {
                renderer.enabled = false;
            }

            if (bodyMaterial != null)
            {
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(bodyMaterial);
            }
        }

        actor.AddComponent<ActorSquashStretch>();
        actor.AddComponent<PlayerMovementTrailController>();

        // Enough to press the real plates.
        actor.AddComponent<MenuActor>();
        actor.AddComponent<Rigidbody>().isKinematic = true;
        var capsule = actor.AddComponent<CapsuleCollider>();
        capsule.radius = 0.3f;
        capsule.height = 1f;
        actor.SetActive(bodyMaterial == null);
        return actor.transform;
    }

    private static SlidingDoor BuildDoor(Transform root, Vector2Int cell, MechanicColorVariant variant)
    {
        var door = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Mechanics/SlidingDoor.prefab"), root);
        door.name = "Door_" + variant;
        door.transform.localPosition = CellPosition(cell, 0.5f);
        door.transform.localRotation = Quaternion.identity;
        var sliding = door.GetComponent<SlidingDoor>();
        var data = new SerializedObject(sliding);
        data.FindProperty("colorVariant").enumValueIndex = (int)variant;
        data.ApplyModifiedPropertiesWithoutUndo();
        var audio = door.GetComponent<AudioSource>();
        if (audio != null)
        {
            audio.mute = true; // the menu show runs on its own, so it stays silent
        }

        return sliding;
    }

    private static PressurePlate BuildPlate(Transform root, Vector2Int cell, string id, SlidingDoor door)
    {
        var plate = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Mechanics/PressurePlate.prefab"), root);
        plate.name = id;
        plate.transform.localPosition = CellPosition(cell, 0.05f);
        var pressure = plate.GetComponent<PressurePlate>();
        var data = new SerializedObject(pressure);
        data.FindProperty("plateId").stringValue = id;
        data.FindProperty("pairedDoor").objectReferenceValue = door;
        data.ApplyModifiedPropertiesWithoutUndo();
        return pressure;
    }

    /// <summary>The exit portal as decoration: no trigger, no completion logic.</summary>
    private static void BuildExit(Transform root, Vector2Int cell)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Core/LevelExit.prefab");
        var exit = Object.Instantiate(prefab, root);
        exit.name = "Exit";
        exit.transform.localPosition = CellPosition(cell, 0.03f);
        Object.DestroyImmediate(exit.GetComponent<LevelExit>());
        foreach (Collider collider in exit.GetComponentsInChildren<Collider>(true))
        {
            Object.DestroyImmediate(collider);
        }
    }

    private static void BuildVfx(Transform root)
    {
        var manager = new GameObject("VFXManager");
        manager.transform.SetParent(root, false);
        var data = new SerializedObject(manager.AddComponent<VFXManager>());
        foreach (string effect in new[] { "PressurePlateActivate", "DoorOpen", "CloneSpawn", "BoxPush", "LevelComplete" })
        {
            data.FindProperty("vfx" + effect).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/VFX_" + effect + ".prefab");
        }

        data.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Flat chevrons for the recorded steps; the show places them from its tracks.</summary>
    private static Transform[] BuildMarks(Transform show, Color[] colors)
    {
        Mesh mesh = SaveMarkMesh();
        var marks = new Transform[MarkCount];
        for (int i = 0; i < MarkCount; i++)
        {
            int track = i < 3 ? 0 : 1;
            string path = "Assets/Materials/Environment/Mat_MenuStep_" + (track + 1) + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colors[track]);
            var mark = new GameObject("StepMark_" + (i + 1));
            mark.transform.SetParent(show, false);
            mark.transform.localScale = Vector3.zero;
            mark.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = mark.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            marks[i] = mark.transform;
        }

        return marks;
    }

    private static Mesh SaveMarkMesh()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MarkMeshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Menu_StepMark" };
            AssetDatabase.CreateAsset(mesh, MarkMeshPath);
        }

        mesh.Clear();
        mesh.vertices = new[]
        {
            new Vector3(-0.27f, 0f, -0.17f), new Vector3(-0.27f, 0f, 0f), new Vector3(0f, 0f, 0.05f),
            new Vector3(0f, 0f, 0.22f), new Vector3(0.27f, 0f, -0.17f), new Vector3(0.27f, 0f, 0f)
        };
        mesh.triangles = new[] { 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Image SetUpCanvas(Sprite title, Sprite shade)
    {
        Transform canvas = GameObject.Find("GameCanvas").transform;
        Transform flat = canvas.Find("BackgroundPreview");
        if (flat != null)
        {
            Object.DestroyImmediate(flat.gameObject);
        }

        // Darkens the title and button column on wide screens; MenuLayout sizes it.
        Transform dim = canvas.Find("BackgroundDimOverlay");
        dim.gameObject.SetActive(true);
        dim.SetSiblingIndex(0);
        var dimImage = dim.GetComponent<Image>();
        dimImage.sprite = shade;
        dimImage.type = Image.Type.Simple;
        dimImage.color = Color.white;
        dimImage.raycastTarget = false;

        Transform fade = canvas.Find("ThemeFade");
        if (fade == null)
        {
            fade = new GameObject("ThemeFade", typeof(RectTransform), typeof(Image)).transform;
            fade.gameObject.layer = canvas.gameObject.layer;
            fade.SetParent(canvas, false);
        }

        fade.SetSiblingIndex(0);
        var rect = (RectTransform)fade;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        var fadeImage = fade.GetComponent<Image>();
        fadeImage.color = new Color(Navy.r, Navy.g, Navy.b, 0f);
        fadeImage.raycastTarget = false;
        fadeImage.enabled = false;

        // Nearly solid buttons: props behind them must not show through the labels.
        foreach (Button button in canvas.Find("MainMenuPanel").GetComponentsInChildren<Button>(true))
        {
            button.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.94f);
        }

        Transform logo = canvas.Find("MainMenuPanel/Logo");
        logo.gameObject.SetActive(true);
        var logoImage = logo.GetComponent<Image>();
        logoImage.sprite = title;
        logoImage.type = Image.Type.Simple;
        logoImage.color = Color.white;
        logoImage.preserveAspect = true;
        logoImage.raycastTarget = false;
        var logoRect = (RectTransform)logo;
        logoRect.sizeDelta = new Vector2(760f, 760f * title.rect.height / title.rect.width);
        logoRect.anchoredPosition = new Vector2(0f, 288f);
        logoRect.localScale = Vector3.one;
        return fadeImage;
    }

    private static Sprite BuildShade()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float alpha = 0.62f * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.55f));
                texture.SetPixel(x, y, new Color(Navy.r, Navy.g, Navy.b, alpha));
            }
        }

        File.WriteAllBytes(ShadePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        return ImportSprite(ShadePath);
    }

    private static Sprite ImportSprite(string path)
    {
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void SetColors(SerializedProperty array, Color[] colors)
    {
        array.arraySize = colors.Length;
        for (int i = 0; i < colors.Length; i++)
        {
            array.GetArrayElementAtIndex(i).colorValue = colors[i];
        }
    }

    private static void SetArray<T>(SerializedProperty array, IList<T> items) where T : Object
    {
        array.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
