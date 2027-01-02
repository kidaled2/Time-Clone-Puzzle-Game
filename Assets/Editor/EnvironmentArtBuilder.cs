using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the release art for the board: bevelled tile/wall/floor meshes, the tile detail texture
/// and the glowing diorama base under every level. Re-run after adding a level so its base matches its tiles.
/// </summary>
public static class EnvironmentArtBuilder
{
    private const string MeshFolder = "Assets/Models/Environment";
    private const string BaseMeshFolder = "Assets/Models/Environment/DioramaBases";
    private const string TextureFolder = "Assets/Textures/Environment";
    private const string MaterialFolder = "Assets/Materials/Environment";
    private const string TileDetailPath = TextureFolder + "/Tile_Detail.png";
    private const string RampStepsPath = TextureFolder + "/Ramp_Steps.png";
    private const string BaseObjectName = "DioramaBase";

    public const float BaseTopY = -0.05f;
    public const float BaseBottomY = -1.1f;
    private const float TrimTopY = -0.075f;
    private const float TrimBottomY = -0.115f;
    private const float FootTrimTopY = -1.0f;
    private const float FootTrimBottomY = -1.02f;

    [MenuItem("Temporal Echo/Art/Build Environment Meshes")]
    public static void BuildEnvironmentMeshes()
    {
        EnsureFolder(MeshFolder);
        EnsureFolder(TextureFolder);

        SaveMesh(BuildBevelBox("TileBevel", new Vector3(1f, 0.1f, 1f), 0.03f, new Vector3(1f, 0.1f, 1f)), MeshFolder + "/TileBevel.asset");
        SaveMesh(BuildBevelBox("WallBevel", Vector3.one, 0.045f, Vector3.one), MeshFolder + "/WallBevel.asset");
        SaveMesh(BuildBevelBox("UpperFloorCenterBevel", new Vector3(0.82f, 0.12f, 0.82f), 0.025f, new Vector3(0.82f, 0.12f, 0.82f)), MeshFolder + "/UpperFloorCenterBevel.asset");
        SaveMesh(BuildRamp(), MeshFolder + "/RampSolid.asset");
        WriteTileDetailTexture();
        WriteRampStepsTexture();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [MenuItem("Temporal Echo/Art/Build Diorama Bases (All Levels)")]
    public static void BuildAllDioramaBases()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string activePath = SceneManager.GetActiveScene().path;
        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
        {
            if (!Path.GetFileNameWithoutExtension(buildScene.path).StartsWith("Level_"))
            {
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
            BuildDioramaBase(scene);
            EditorSceneManager.SaveScene(scene);
        }

        if (!string.IsNullOrEmpty(activePath))
        {
            EditorSceneManager.OpenScene(activePath, OpenSceneMode.Single);
        }
    }

    private const string CombinedFloorFolder = MeshFolder + "/CombinedFloors";
    private const string CombinedFloorRootName = "StaticFloor_Combined";
    private static readonly string[] CombinablePrefabs = { "Tile_Gray", "Tile_Dark", "UpperFloorTile", "Wall" };

    /// <summary>
    /// Mobile batching: draws the scene's static floor tiles, upper tiles and walls with one renderer per
    /// (material, shadow mode) instead of one per tile. The tile objects and their colliders stay where they are
    /// (only their MeshRenderers are disabled), so the grid, raycasts and the DioramaBase builder are unchanged.
    /// Anything with behaviour (collapsing tiles, plates, pads, ramps, doors, exit) is a different prefab and is
    /// never combined. Re-run after editing a level's tiles; it rebuilds the combined meshes in place.
    /// </summary>
    [MenuItem("Temporal Echo/Art/Combine Static Floor (Active Scene)")]
    public static void CombineStaticFloorActiveScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Combine Static Floor: leave Play mode first.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        CombineStaticFloor(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Runs the combine on every Level_* scene in the build list. Refuses (no dialog) when the open scene is dirty.</summary>
    [MenuItem("Temporal Echo/Art/Combine Static Floor (All Levels)")]
    public static void CombineStaticFloorAllLevels()
    {
        Scene active = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || active.isDirty)
        {
            Debug.LogError("Combine Static Floor: leave Play mode and save the open scene first.");
            return;
        }

        string activePath = active.path;
        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
        {
            if (!Path.GetFileNameWithoutExtension(buildScene.path).StartsWith("Level_"))
            {
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
            CombineStaticFloor(scene);
            EditorSceneManager.SaveScene(scene);
        }

        if (!string.IsNullOrEmpty(activePath))
        {
            EditorSceneManager.OpenScene(activePath, OpenSceneMode.Single);
        }
    }

    public static GameObject CombineStaticFloor(Scene scene)
    {
        GameObject combinedRoot = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == CombinedFloorRootName)
            {
                combinedRoot = root;
                break;
            }
        }

        var groups = new Dictionary<string, List<MeshRenderer>>();
        var groupOrder = new List<string>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == combinedRoot)
            {
                continue;
            }

            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!IsCombinableFloorPiece(renderer))
                {
                    continue;
                }

                string key = renderer.sharedMaterial.name + "|" + renderer.shadowCastingMode + "|" + renderer.receiveShadows + "|" + renderer.gameObject.layer;
                if (!groups.TryGetValue(key, out List<MeshRenderer> list))
                {
                    list = new List<MeshRenderer>();
                    groups[key] = list;
                    groupOrder.Add(key);
                }

                list.Add(renderer);
            }
        }

        if (combinedRoot != null)
        {
            Object.DestroyImmediate(combinedRoot);
            combinedRoot = null;
        }

        if (groups.Count == 0)
        {
            return null;
        }

        combinedRoot = new GameObject(CombinedFloorRootName);
        SceneManager.MoveGameObjectToScene(combinedRoot, scene);
        combinedRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        groupOrder.Sort(System.StringComparer.Ordinal);
        foreach (string key in groupOrder)
        {
            List<MeshRenderer> renderers = groups[key];
            MeshRenderer first = renderers[0];
            bool casts = first.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;
            string partName = first.sharedMaterial.name + (casts ? "_Shadow" : "");
            var piece = new GameObject(partName);
            piece.transform.SetParent(combinedRoot.transform, false);
            piece.layer = first.gameObject.layer;

            var filters = new List<MeshFilter>();
            foreach (MeshRenderer renderer in renderers)
            {
                filters.Add(renderer.GetComponent<MeshFilter>());
            }

            Mesh mesh = MergedPartsBuild.BakeStatic(piece.transform, filters,
                CombinedFloorFolder + "/" + scene.name + "_" + partName + ".asset");
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var combined = piece.AddComponent<MeshRenderer>();
            combined.sharedMaterial = first.sharedMaterial;
            combined.shadowCastingMode = first.shadowCastingMode;
            combined.receiveShadows = first.receiveShadows;
            combined.lightProbeUsage = first.lightProbeUsage;
            combined.reflectionProbeUsage = first.reflectionProbeUsage;

            foreach (MeshRenderer renderer in renderers)
            {
                renderer.enabled = false;
                EditorUtility.SetDirty(renderer);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        return combinedRoot;
    }

    /// <summary>
    /// A renderer inside an active Tile_Gray / Tile_Dark / UpperFloorTile / Wall prefab instance whose whole
    /// instance holds only transforms, mesh filters, renderers and colliders (no behaviour), one material.
    /// </summary>
    private static bool IsCombinableFloorPiece(MeshRenderer renderer)
    {
        GameObject go = renderer.gameObject;
        if (!go.activeInHierarchy || renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null)
        {
            return false;
        }

        var filter = go.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
        {
            return false;
        }

        GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
        if (instanceRoot == null)
        {
            return false;
        }

        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(instanceRoot);
        if (source == null || System.Array.IndexOf(CombinablePrefabs, source.name) < 0)
        {
            return false;
        }

        foreach (Component component in instanceRoot.GetComponentsInChildren<Component>(true))
        {
            if (!(component is Transform || component is MeshFilter || component is MeshRenderer || component is Collider))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Creates or refreshes the base mesh under the scene's floor tiles and walls.</summary>
    public static GameObject BuildDioramaBase(Scene scene)
    {
        var cells = new HashSet<Vector2Int>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (source == null || !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                {
                    continue;
                }

                bool groundPiece = source.name.StartsWith("Tile_") || (source.name == "Wall" && t.position.y < 0.9f);
                if (groundPiece)
                {
                    cells.Add(new Vector2Int(Mathf.RoundToInt(t.position.x), Mathf.RoundToInt(t.position.z)));
                }
            }
        }

        GameObject baseObject = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == BaseObjectName)
            {
                baseObject = root;
                break;
            }
        }

        if (cells.Count == 0)
        {
            return baseObject;
        }

        EnsureFolder(BaseMeshFolder);
        string meshPath = BaseMeshFolder + "/DioramaBase_" + scene.name + ".asset";
        Mesh mesh = BuildBaseMesh(cells, "DioramaBase_" + scene.name);
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            mesh = existing;
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, meshPath);
        }

        if (baseObject == null)
        {
            baseObject = new GameObject(BaseObjectName);
            SceneManager.MoveGameObjectToScene(baseObject, scene);
        }

        baseObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        baseObject.transform.localScale = Vector3.one;
        // Unity's fake-null components break '??', so check explicitly.
        var filter = baseObject.GetComponent<MeshFilter>();
        if (filter == null)
        {
            filter = baseObject.AddComponent<MeshFilter>();
        }

        var renderer = baseObject.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            renderer = baseObject.AddComponent<MeshRenderer>();
        }
        filter.sharedMesh = mesh;
        renderer.sharedMaterials = new[]
        {
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_DioramaBody.mat"),
            AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_DioramaTrim.mat")
        };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        GameObjectUtility.SetStaticEditorFlags(baseObject, StaticEditorFlags.BatchingStatic);
        EditorSceneManager.MarkSceneDirty(scene);
        return baseObject;
    }

    private static Mesh BuildBaseMesh(HashSet<Vector2Int> cells, string name)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var body = new List<int>();
        var trim = new List<int>();
        Vector2Int[] directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        foreach (Vector2Int cell in cells)
        {
            foreach (Vector2Int dir in directions)
            {
                if (cells.Contains(cell + dir))
                {
                    continue;
                }

                var normal = new Vector3(dir.x, 0f, dir.y);
                Vector3 center = new Vector3(cell.x, 0f, cell.y) + normal * 0.5f;
                Vector3 along = new Vector3(-dir.y, 0f, dir.x) * 0.5f;
                float u0 = dir.x != 0 ? cell.y : cell.x;

                AddQuad(vertices, normals, uvs, body, center, along, normal, BaseTopY, BaseBottomY, u0, 0f);
                AddQuad(vertices, normals, uvs, trim, center + normal * 0.004f, along, normal, TrimTopY, TrimBottomY, u0, 0f);
                AddQuad(vertices, normals, uvs, trim, center + normal * 0.004f, along, normal, FootTrimTopY, FootTrimBottomY, u0, 0f);
            }
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(body, 0);
        mesh.SetTriangles(trim, 1);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static void AddQuad(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles,
        Vector3 center, Vector3 along, Vector3 normal, float topY, float bottomY, float u0, float v0)
    {
        int start = vertices.Count;
        Vector3 a = center - along;
        Vector3 b = center + along;
        vertices.Add(new Vector3(a.x, topY, a.z));
        vertices.Add(new Vector3(b.x, topY, b.z));
        vertices.Add(new Vector3(b.x, bottomY, b.z));
        vertices.Add(new Vector3(a.x, bottomY, a.z));
        for (int i = 0; i < 4; i++)
        {
            normals.Add(normal);
        }

        uvs.Add(new Vector2(u0, topY));
        uvs.Add(new Vector2(u0 + 1f, topY));
        uvs.Add(new Vector2(u0 + 1f, bottomY));
        uvs.Add(new Vector2(u0, bottomY));
        AddOutwardTriangle(vertices, triangles, start, start + 1, start + 2, normal);
        AddOutwardTriangle(vertices, triangles, start, start + 2, start + 3, normal);
    }

    /// <summary>A solid one-cell ramp climbing along +Z, with the same outline as put_ramp in build_backdrops.py.</summary>
    private static Mesh BuildRamp()
    {
        const float half = 0.495f;
        const float back = -0.49f;
        const float low = 0.025f;
        const float high = 1.01f;
        Vector3 a = new Vector3(-half, 0f, back);
        Vector3 b = new Vector3(half, 0f, back);
        Vector3 c = new Vector3(half, 0f, half);
        Vector3 d = new Vector3(-half, 0f, half);
        Vector3 e = a + (Vector3.up * low);
        Vector3 f = b + (Vector3.up * low);
        Vector3 g = c + (Vector3.up * high);
        Vector3 h = d + (Vector3.up * high);
        var corners = new[] { e, h, g, f, a, e, f, b, b, f, g, c, c, g, h, d, d, h, e, a };
        var uvs = new Vector2[corners.Length];
        var triangles = new List<int>();
        for (int i = 0; i < corners.Length; i += 4)
        {
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            uvs[i + 1] = Vector2.up;
            uvs[i + 2] = Vector2.one;
            uvs[i + 3] = Vector2.right;
        }

        var mesh = new Mesh { name = "RampSolid", vertices = corners, uv = uvs, triangles = triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Chamfered box authored at <paramref name="size"/> and stored in the local space of a transform
    /// scaled by <paramref name="localScale"/>, so prefabs keep their existing scale and colliders.
    /// </summary>
    public static Mesh BuildBevelBox(string name, Vector3 size, float bevel, Vector3 localScale)
    {
        Vector3 h = size * 0.5f;
        bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        // Faces
        for (int axis = 0; axis < 3; axis++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int a1 = (axis + 1) % 3;
                int a2 = (axis + 2) % 3;
                Vector3 n = Vector3.zero;
                n[axis] = sign;
                var quad = new Vector3[4];
                int k = 0;
                foreach (int s1 in new[] { -1, 1 })
                {
                    foreach (int s2 in new[] { -1, 1 })
                    {
                        Vector3 p = Vector3.zero;
                        p[axis] = sign * h[axis];
                        p[a1] = s1 * (h[a1] - bevel);
                        p[a2] = s2 * (h[a2] - bevel);
                        quad[k++] = p;
                    }
                }

                AddPolygon(vertices, normals, uvs, triangles, new[] { quad[0], quad[1], quad[3], quad[2] }, n, h);
            }
        }

        // Edge chamfers
        for (int a = 0; a < 3; a++)
        {
            for (int c = a + 1; c < 3; c++)
            {
                int d = 3 - a - c;
                foreach (int sa in new[] { -1, 1 })
                {
                    foreach (int sc in new[] { -1, 1 })
                    {
                        Vector3 n = Vector3.zero;
                        n[a] = sa;
                        n[c] = sc;
                        var quad = new Vector3[4];
                        int k = 0;
                        foreach (int sd in new[] { -1, 1 })
                        {
                            Vector3 onA = Vector3.zero;
                            onA[a] = sa * h[a];
                            onA[c] = sc * (h[c] - bevel);
                            onA[d] = sd * (h[d] - bevel);
                            Vector3 onC = Vector3.zero;
                            onC[a] = sa * (h[a] - bevel);
                            onC[c] = sc * h[c];
                            onC[d] = sd * (h[d] - bevel);
                            quad[k++] = onA;
                            quad[k++] = onC;
                        }

                        AddPolygon(vertices, normals, uvs, triangles, new[] { quad[0], quad[1], quad[3], quad[2] }, n.normalized, h);
                    }
                }
            }
        }

        // Corners
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (int sy in new[] { -1, 1 })
            {
                foreach (int sz in new[] { -1, 1 })
                {
                    var tri = new[]
                    {
                        new Vector3(sx * h.x, sy * (h.y - bevel), sz * (h.z - bevel)),
                        new Vector3(sx * (h.x - bevel), sy * h.y, sz * (h.z - bevel)),
                        new Vector3(sx * (h.x - bevel), sy * (h.y - bevel), sz * h.z)
                    };
                    AddPolygon(vertices, normals, uvs, triangles, tri, new Vector3(sx, sy, sz).normalized, h);
                }
            }
        }

        // Convert to the prefab's scaled local space (normals use the inverse-transpose rule).
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 v = vertices[i];
            vertices[i] = new Vector3(v.x / localScale.x, v.y / localScale.y, v.z / localScale.z);
            Vector3 n = normals[i];
            normals[i] = new Vector3(n.x * localScale.x, n.y * localScale.y, n.z * localScale.z).normalized;
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static void AddPolygon(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles,
        Vector3[] points, Vector3 normal, Vector3 halfExtents)
    {
        int start = vertices.Count;
        foreach (Vector3 p in points)
        {
            vertices.Add(p);
            normals.Add(normal);
            uvs.Add(ProjectUv(p, normal, halfExtents));
        }

        for (int i = 1; i + 1 < points.Length; i++)
        {
            AddOutwardTriangle(vertices, triangles, start, start + i, start + i + 1, normal);
        }
    }

    /// <summary>Planar UVs along the dominant normal axis so each side shows the full texture like a cube.</summary>
    private static Vector2 ProjectUv(Vector3 p, Vector3 n, Vector3 h)
    {
        Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
        float u;
        float v;
        if (an.y >= an.x && an.y >= an.z)
        {
            u = p.x / (2f * h.x) + 0.5f;
            v = p.z / (2f * h.z) + 0.5f;
        }
        else if (an.x >= an.z)
        {
            u = (n.x > 0f ? p.z : -p.z) / (2f * h.z) + 0.5f;
            v = p.y / (2f * h.y) + 0.5f;
        }
        else
        {
            u = (n.z > 0f ? -p.x : p.x) / (2f * h.x) + 0.5f;
            v = p.y / (2f * h.y) + 0.5f;
        }

        return new Vector2(u, v);
    }

    /// <summary>Unity front faces satisfy Cross(b - a, c - a) · outward normal &gt; 0.</summary>
    private static void AddOutwardTriangle(List<Vector3> vertices, List<int> triangles, int a, int b, int c, Vector3 normal)
    {
        Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
        if (Vector3.Dot(cross, normal) >= 0f)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
        else
        {
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(b);
        }
    }

    /// <summary>Greyscale detail multiplied over the tile colour: soft inset seam and a faint centre lift.</summary>
    private static void WriteTileDetailTexture()
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var random = new System.Random(7);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float seam = 1f - 0.22f * Mathf.Exp(-Mathf.Pow((edge - 0.085f) / 0.008f, 2f));
                float lift = 0.93f + 0.07f * Mathf.Clamp01((edge - 0.09f) / 0.25f);
                float corner = 1f;
                float du = Mathf.Abs(u - 0.5f);
                float dv = Mathf.Abs(v - 0.5f);
                if (du > 0.36f && du < 0.40f && dv > 0.36f && dv < 0.40f)
                {
                    corner = 0.86f;
                }

                float noise = 1f + ((float)random.NextDouble() - 0.5f) * 0.035f;
                float value = Mathf.Clamp01(seam * lift * corner * noise);
                texture.SetPixel(x, y, new Color(value, value, value, 1f));
            }
        }

        texture.Apply();
        File.WriteAllBytes(TileDetailPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }

    /// <summary>Ramp top: dark tread plates with lit ridges and soft side rails, read along the slope (V).</summary>
    private static void WriteRampStepsTexture()
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var plate = new Color(0.16f, 0.18f, 0.26f, 1f);
        var ridge = new Color(0.42f, 0.48f, 0.62f, 1f);
        var rail = new Color(0.45f, 0.7f, 1f, 1f);
        const int steps = 6;
        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            float stepPhase = v * steps - Mathf.Floor(v * steps);
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                Color color = plate;
                if (stepPhase > 0.84f)
                {
                    color = ridge;
                }
                else if (stepPhase > 0.78f)
                {
                    color = Color.Lerp(plate, ridge, 0.35f);
                }

                float side = Mathf.Min(u, 1f - u);
                if (side < 0.05f)
                {
                    color = plate * 0.7f;
                }
                else if (side < 0.075f)
                {
                    color = rail;
                }

                color.a = 1f;
                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        File.WriteAllBytes(RampStepsPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }

    private static void SaveMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, path);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
