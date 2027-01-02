using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Level environments. Tools/Blender/build_backdrops.py bakes the props of each theme and the ground of each level, with
/// its slabs and blocks set into it, into Assets/Editor/BackdropData; this builder turns that data into meshes, materials
/// and prefabs and places them. After moving tiles or walls: Export Level Layouts, run the script, Build, Place.
/// Levels 1-10 and the tutorial use the lab, 11-20 the city, 21-30 the rainforest, 31-40 the volcano. Safe to re-run.
/// </summary>
public static class BackdropBuilder
{
    public const string RootName = "Backdrop3D";
    private const string OldRootName = "Background";
    private const string DataFolder = "Assets/Editor/BackdropData";
    private const string MeshFolder = "Assets/Models/Environment/Backdrops";
    private const string MaterialFolder = "Assets/Materials/Environment";
    private const string PrefabFolder = "Assets/Prefabs/Environment";
    private static readonly string[] Themes = { "Lab", "City", "Rainforest", "Volcano" };

    // Colour around and below the backdrop, only seen on extreme aspect ratios.
    private static readonly Color[] ClearColors =
    {
        new Color(0.05f, 0.075f, 0.12f), new Color(0.055f, 0.045f, 0.13f), new Color(0.03f, 0.09f, 0.085f),
        new Color(0.10f, 0.04f, 0.045f)
    };

    // The baked sun direction in build_backdrops.py: shadows fall sideways, where the player can see them.
    private static readonly Vector3 KeyLightAngles = new Vector3(50f, 51.3f, 0f);
    private static readonly float[] GroundGrain = { 0.10f, 0.22f, 0.36f, 0.40f };
    private const string GroundFolder = "Assets/Models/Environment/Grounds";
    private const string GroundName = "LevelGround";
    private const string DetailPath = "Assets/Textures/Environment/Ground_Detail.png";

    // Collapsing tiles and ramps are moving prefabs, so they get lit materials in the theme's slab and block colour.
    private static readonly Color[] SlabColors =
    {
        new Color(0.74f, 0.79f, 0.86f), new Color(0.72f, 0.70f, 0.80f), new Color(0.78f, 0.77f, 0.66f),
        new Color(0.76f, 0.72f, 0.71f)
    };

    private static readonly Color[] RampColors =
    {
        new Color(0.62f, 0.68f, 0.78f), new Color(0.60f, 0.58f, 0.74f), new Color(0.66f, 0.68f, 0.60f),
        new Color(0.58f, 0.52f, 0.56f)
    };

    [MenuItem("Temporal Echo/Art/Build Backdrop Assets")]
    public static void BuildAssets()
    {
        if (!AssetDatabase.IsValidFolder(MeshFolder))
        {
            AssetDatabase.CreateFolder("Assets/Models/Environment", "Backdrops");
        }

        Shader shader = Shader.Find("TimeClone/Backdrop");
        Texture2D detail = BuildDetailTexture();
        Material solid = GetMaterial(shader, "Mat_Backdrop");
        solid.SetTexture("_DetailMap", detail);
        solid.SetFloat("_DetailStrength", 0.16f);
        EditorUtility.SetDirty(solid);
        for (int i = 0; i < Themes.Length; i++)
        {
            Material ground = GetMaterial(Shader.Find("TimeClone/BakedGround"), "Mat_LevelGround_" + Themes[i]);
            ground.SetTexture("_DetailMap", detail);
            ground.SetFloat("_DetailStrength", GroundGrain[i]);
            EditorUtility.SetDirty(ground);
            BuildVariant("Assets/Materials/Mechanics/Mat_CollapsePlate.mat", SlabColors[i], Themes[i]);
            BuildVariant("Assets/Materials/Mechanics/Mat_CollapsePlateCracked.mat", SlabColors[i] * 0.68f, Themes[i]);
            BuildVariant("Assets/Materials/Environment/Mat_Ramp.mat", RampColors[i], Themes[i]);
        }

        Material fx = GetMaterial(shader, "Mat_BackdropFX");
        fx.SetFloat("_SrcBlend", (float)BlendMode.One);
        fx.SetFloat("_DstBlend", (float)BlendMode.One);
        fx.SetFloat("_ZWrite", 0f);
        fx.SetFloat("_Cull", (float)CullMode.Off);
        fx.renderQueue = (int)RenderQueue.Transparent;
        fx.SetOverrideTag("RenderType", "Transparent");
        fx.SetShaderPassEnabled("DepthOnly", false);
        EditorUtility.SetDirty(fx);

        foreach (string theme in Themes)
        {
            Mesh mesh = SaveMesh(ReadMesh(theme), MeshFolder + "/Backdrop_" + theme + ".asset");
            string prefabPath = PrefabPath(theme);
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
            GameObject go = exists ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject("Backdrop_" + theme);
            var filter = go.GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = go.AddComponent<MeshFilter>();
            }

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                renderer = go.AddComponent<MeshRenderer>();
            }

            filter.sharedMesh = mesh;
            renderer.sharedMaterials = new[] { solid, fx };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            if (exists)
            {
                PrefabUtility.UnloadPrefabContents(go);
            }
            else
            {
                Object.DestroyImmediate(go);
            }
        }

        if (!AssetDatabase.IsValidFolder(GroundFolder))
        {
            AssetDatabase.CreateFolder("Assets/Models/Environment", "Grounds");
        }

        foreach (string file in Directory.GetFiles(DataFolder, "Ground_*.bytes"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            SaveMesh(ReadGround(file, name), GroundFolder + "/" + name + ".asset");
        }

        AssetDatabase.SaveAssets();
    }

    private static Material BuildVariant(string sourcePath, Color color, string theme)
    {
        string path = sourcePath.Replace(".mat", "_" + theme + ".mat");
        var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(source);
            AssetDatabase.CreateAsset(material, path);
        }

        material.CopyPropertiesFromMaterial(source);
        color.a = 1f;
        material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>Tileable grey grain (0.5 = neutral) that gives the vertex-coloured surfaces a material feel.</summary>
    private static Texture2D BuildDetailTexture()
    {
        const int size = 256;
        var random = new System.Random(7);
        var values = new float[size * size];
        float amplitude = 0.5f;
        foreach (int cells in new[] { 8, 16, 32, 64, 128 })
        {
            var lattice = new float[cells * cells];
            for (int i = 0; i < lattice.Length; i++)
            {
                lattice[i] = (float)random.NextDouble() - 0.5f;
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float fx = (float)x * cells / size;
                    float fy = (float)y * cells / size;
                    int x0 = (int)fx;
                    int y0 = (int)fy;
                    float tx = Mathf.SmoothStep(0f, 1f, fx - x0);
                    float ty = Mathf.SmoothStep(0f, 1f, fy - y0);
                    int x1 = (x0 + 1) % cells;
                    int y1 = (y0 + 1) % cells;
                    float low = Mathf.Lerp(lattice[y0 * cells + x0], lattice[y0 * cells + x1], tx);
                    float high = Mathf.Lerp(lattice[y1 * cells + x0], lattice[y1 * cells + x1], tx);
                    values[y * size + x] += Mathf.Lerp(low, high, ty) * amplitude;
                }
            }

            amplitude *= 0.8f;
        }

        var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
        var pixels = new Color[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float v = Mathf.Clamp01(0.5f + values[i] * 0.75f);
            pixels[i] = new Color(v, v, v);
        }

        texture.SetPixels(pixels);
        File.WriteAllBytes(DetailPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(DetailPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(DetailPath);
        if (importer.sRGBTexture)
        {
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(DetailPath);
    }

    [MenuItem("Temporal Echo/Art/Place Backdrop (Active Scene)")]
    public static void PlaceInActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !Place(scene))
        {
            Debug.LogError("Place Backdrop: open a level scene outside Play mode first.");
            return;
        }

        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Refuses (no dialog) when the open scene is dirty.</summary>
    [MenuItem("Temporal Echo/Art/Place Backdrops (All Levels)")]
    public static void PlaceInAllLevels()
    {
        Scene active = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || active.isDirty)
        {
            Debug.LogError("Place Backdrops: leave Play mode and save the open scene first.");
            return;
        }

        string activePath = active.path;
        var paths = new List<string> { "Assets/Scenes/_LevelTemplate.unity" };
        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
        {
            if (Path.GetFileNameWithoutExtension(buildScene.path).StartsWith("Level_"))
            {
                paths.Add(buildScene.path);
            }
        }

        foreach (string path in paths)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Place(scene);
            EditorSceneManager.SaveScene(scene);
        }

        if (!string.IsNullOrEmpty(activePath))
        {
            EditorSceneManager.OpenScene(activePath, OpenSceneMode.Single);
        }
    }

    private const string LayoutPath = "Tools/Blender/level_layouts.json";

    /// <summary>Writes every level's static pieces for build_backdrops.py, which sets them into the ground.</summary>
    [MenuItem("Temporal Echo/Art/Export Level Layouts")]
    public static void ExportLayouts()
    {
        if (SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("Export Level Layouts: save the open scene first.");
            return;
        }

        var levels = new List<string>();
        foreach (string path in LevelScenePaths())
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            levels.Add(DescribeLevel(scene));
        }

        File.WriteAllText(LayoutPath, "[\n" + string.Join(",\n", levels.ToArray()) + "\n]\n");
    }

    public static List<string> LevelScenePaths()
    {
        var paths = new List<string>();
        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
        {
            if (Path.GetFileNameWithoutExtension(buildScene.path).StartsWith("Level_"))
            {
                paths.Add(buildScene.path);
            }
        }

        return paths;
    }

    private static string DescribeLevel(Scene scene)
    {
        var groups = new SortedDictionary<string, List<string>>();
        foreach (string key in new[] { "tiles", "walls", "uppers", "collapse", "objects", "ramps" })
        {
            groups[key] = new List<string>();
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
            {
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (source == null || !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                {
                    continue;
                }

                string kind;
                switch (source.name)
                {
                    case "Tile_Gray":
                    case "Tile_Dark":
                        kind = "tiles";
                        break;
                    case "Wall":
                        kind = "walls";
                        break;
                    case "UpperFloorTile":
                        kind = "uppers";
                        break;
                    case "CollapsingTile":
                        kind = "collapse";
                        break;
                    case "InvisibleWall":
                    case "AmbientMotes":
                    case "LevelResetManager":
                    case "PlayerStartPosition":
                        continue;
                    default:
                        if (source.name.StartsWith("Backdrop_"))
                        {
                            continue;
                        }

                        kind = source.name.StartsWith("Ramp_") ? "ramps" : "objects";
                        break;
                }

                Vector3 p = t.position;
                if (kind == "ramps")
                {
                    // Ramps climb along their forward axis, so the ground needs their heading too.
                    groups[kind].Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0:0.###},{1:0.###},{2:0.###},{3:0}]",
                        p.x, p.y, p.z, Mathf.Repeat(Mathf.Round(t.eulerAngles.y), 360f)));
                    continue;
                }

                groups[kind].Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0:0.###},{1:0.###},{2:0.###}]", p.x, p.y, p.z));
            }
        }

        Vector3 center = ViewCenter(scene);
        string text = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{{\"name\":\"{0}\",\"theme\":\"{1}\",\"center\":[{2:0.####},{3:0.####}]", scene.name, Themes[ThemeIndex(scene.name)], center.x, center.z);
        foreach (KeyValuePair<string, List<string>> group in groups)
        {
            text += ",\"" + group.Key + "\":[" + string.Join(",", group.Value.ToArray()) + "]";
        }

        return text + "}";
    }

    private static Vector3 ViewCenter(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.CompareTag("MainCamera"))
            {
                Transform view = root.transform;
                Vector3 center = view.position - view.forward * (view.position.y / view.forward.y);
                return new Vector3(center.x, 0f, center.z);
            }
        }

        return Vector3.zero;
    }

    public static Color ClearColor(int theme)
    {
        return ClearColors[theme];
    }

    public static int ThemeIndex(string sceneName)
    {
        int level;
        return int.TryParse(sceneName.Replace("Level_", ""), out level) ? Mathf.Clamp((level - 1) / 10, 0, Themes.Length - 1) : 0;
    }

    /// <summary>Replaces the flat background (or an earlier backdrop) with the level's 3D backdrop.</summary>
    public static bool Place(Scene scene)
    {
        Camera camera = null;
        GameObject current = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.CompareTag("MainCamera"))
            {
                camera = root.GetComponent<Camera>();
            }
            else if (root.name == RootName)
            {
                current = root;
            }
        }

        if (camera == null)
        {
            return false;
        }

        int theme = ThemeIndex(scene.name);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(Themes[theme]));
        if (current != null && PrefabUtility.GetCorrespondingObjectFromSource(current) != prefab)
        {
            Object.DestroyImmediate(current);
            current = null;
        }

        if (current == null)
        {
            current = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            current.name = RootName;
        }

        foreach (string leftover in new[] { OldRootName, "DioramaBase" })
        {
            GameObject found = FindRoot(scene, leftover);
            if (found != null)
            {
                Object.DestroyImmediate(found);
            }
        }

        // The meshes are authored around the ground point in the middle of the screen.
        Vector3 center = ViewCenter(scene);
        current.transform.position = center;
        PlaceGround(scene, center);
        ApplyThemeMaterials(scene, Themes[theme]);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var light = root.GetComponent<Light>();
            if (light != null && light.type == LightType.Directional && light.shadows != LightShadows.None)
            {
                light.transform.rotation = Quaternion.Euler(KeyLightAngles);
                EditorUtility.SetDirty(light.transform);
            }
        }

        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = ClearColors[theme];
        EditorUtility.SetDirty(camera);
        EditorSceneManager.MarkSceneDirty(scene);
        return true;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name)
            {
                return root;
            }
        }

        return null;
    }

    /// <summary>
    /// Puts the level's baked ground in place of the plain tiles and walls. Those keep their colliders and stay as
    /// shadow casters, so gameplay and real-time shadows are unchanged.
    /// </summary>
    private static void PlaceGround(Scene scene, Vector3 center)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(GroundFolder + "/Ground_" + scene.name + ".asset");
        if (mesh == null)
        {
            Debug.LogWarning("No baked ground for " + scene.name + ": export the layouts and run build_backdrops.py.");
            return;
        }

        GameObject ground = FindRoot(scene, GroundName);
        if (ground == null)
        {
            ground = new GameObject(GroundName, typeof(MeshFilter), typeof(MeshRenderer));
            SceneManager.MoveGameObjectToScene(ground, scene);
        }

        ground.transform.position = center;
        ground.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = ground.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_LevelGround_" + Themes[ThemeIndex(scene.name)] + ".mat");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // The ground contains the solid ramps as well; the prefab's own model only casts their shadow.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (RampTile ramp in root.GetComponentsInChildren<RampTile>(true))
            {
                foreach (MeshRenderer piece in ramp.transform.parent.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (piece.name == "Ramp_Visual")
                    {
                        piece.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                    else
                    {
                        piece.enabled = false;
                    }
                }
            }
        }

        GameObject combined = FindRoot(scene, "StaticFloor_Combined");
        if (combined != null)
        {
            foreach (MeshRenderer piece in combined.GetComponentsInChildren<MeshRenderer>(true))
            {
                piece.enabled = piece.shadowCastingMode != ShadowCastingMode.Off;
                if (piece.enabled)
                {
                    piece.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
        }
    }

    private static void ApplyThemeMaterials(Scene scene, string theme)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material themed = renderer.sharedMaterials.Length == 1 ? ThemeVariant(renderer.sharedMaterial, theme) : null;
                if (themed != null)
                {
                    renderer.sharedMaterial = themed;
                }
            }

            foreach (CollapsingTileVisual visual in root.GetComponentsInChildren<CollapsingTileVisual>(true))
            {
                var data = new SerializedObject(visual);
                foreach (string field in new[] { "intactMaterial", "crackedMaterial" })
                {
                    SerializedProperty property = data.FindProperty(field);
                    Material themed = ThemeVariant(property.objectReferenceValue as Material, theme);
                    if (themed != null)
                    {
                        property.objectReferenceValue = themed;
                    }
                }

                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    /// <summary>The theme's version of a slab, cracked slab or ramp material (from any theme), or null.</summary>
    private static Material ThemeVariant(Material material, string theme)
    {
        string path = material != null ? AssetDatabase.GetAssetPath(material) : "";
        foreach (string source in new[] { "Mechanics/Mat_CollapsePlate", "Mechanics/Mat_CollapsePlateCracked", "Environment/Mat_Ramp" })
        {
            string prefix = "Assets/Materials/" + source;
            if (path == prefix + ".mat" || Array.Exists(Themes, t => path == prefix + "_" + t + ".mat"))
            {
                return AssetDatabase.LoadAssetAtPath<Material>(prefix + "_" + theme + ".mat");
            }
        }

        return null;
    }

    private static string PrefabPath(string theme)
    {
        return PrefabFolder + "/Backdrop_" + theme + ".prefab";
    }

    private static Material GetMaterial(Shader shader, string name)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static Mesh ReadGround(string file, string name)
    {
        using (var reader = new BinaryReader(File.OpenRead(file)))
        {
            if (new string(reader.ReadChars(4)) != "TEG1")
            {
                throw new InvalidDataException("Unknown ground data: " + file);
            }

            int vertexCount = reader.ReadInt32();
            var indices = new int[reader.ReadInt32()];
            reader.ReadInt32();
            var vertices = new Vector3[vertexCount];
            var colors = new Color32[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            }

            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = reader.ReadInt32();
            }

            var mesh = new Mesh { name = name };
            mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    private static Mesh ReadMesh(string theme)
    {
        using (var reader = new BinaryReader(File.OpenRead(DataFolder + "/Backdrop_" + theme + ".bytes")))
        {
            if (new string(reader.ReadChars(4)) != "TEB1")
            {
                throw new InvalidDataException("Unknown backdrop data: " + theme);
            }

            int vertexCount = reader.ReadInt32();
            var indexCounts = new[] { reader.ReadInt32(), reader.ReadInt32() };
            var vertices = new Vector3[vertexCount];
            var colors = new Color32[vertexCount];
            var anim = new Vector4[vertexCount];
            var extra = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                anim[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                extra[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }

            var mesh = new Mesh { name = "Backdrop_" + theme };
            mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.SetUVs(0, anim);
            mesh.SetUVs(1, extra);
            mesh.subMeshCount = 2;
            for (int s = 0; s < 2; s++)
            {
                var indices = new int[indexCounts[s]];
                for (int i = 0; i < indices.Length; i++)
                {
                    indices[i] = reader.ReadInt32();
                }

                mesh.SetTriangles(indices, s, false);
            }

            // Moving parts leave their authored place, so give the renderer room instead of letting it be culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 80f);
            mesh.UploadMeshData(false);
            return mesh;
        }
    }

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        EditorUtility.CopySerialized(mesh, existing);

        // Setting the data again marks it changed; the open editor keeps drawing the old geometry otherwise.
        existing.vertices = existing.vertices;
        for (int i = 0; i < existing.subMeshCount; i++)
        {
            existing.SetTriangles(existing.GetTriangles(i), i);
        }

        existing.UploadMeshData(false);
        EditorUtility.SetDirty(existing);
        return existing;
    }
}
