using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the collapsing-tile art: four thick bevelled plates with an inset frame and rivets (so the tile reads as "different floor" without colour), one jagged crack mesh per plate that
/// radiates from the tile centre, the shared plate/crack materials, and the prefab wiring.
/// Safe to re-run; it overwrites its own generated assets and keeps existing GUIDs.
/// </summary>
public static class CollapsingTileArtBuilder
{
    private const string MeshFolder = "Assets/Models/Mechanics";
    private const string TextureFolder = "Assets/Textures/Mechanics";
    private const string MaterialFolder = "Assets/Materials/Mechanics";
    private const string PrefabPath = "Assets/Prefabs/Mechanics/CollapsingTile.prefab";
    private const string FloorMaterialPath = "Assets/Materials/TestScene/Mat_TileLight.mat";

    // Plate layout: four plates with 0.04 seams, top flush with the floor tiles (y = 0.05).
    private const float PlateSize = 0.46f;
    private const float PlateHeight = 0.2f;
    private const float PlateOffset = 0.25f;
    private const float FloorTop = 0.05f;
    private const float CrackLift = 0.012f;

    private static readonly Color CrackColor = new Color(0.86f, 0.9f, 1f, 1f);

    [MenuItem("Temporal Echo/Art/Build Collapsing Tile Art")]
    public static void Build()
    {
        EnsureFolder(MeshFolder);
        EnsureFolder(TextureFolder);
        EnsureFolder(MaterialFolder);

        // BuildBevelBox returns a unit box meant to be scaled by the transform; bake the size in so the
        // visual can scale the plates uniformly while they fall.
        var plateSize = new Vector3(PlateSize, PlateHeight, PlateSize);
        Mesh plateMesh = EnvironmentArtBuilder.BuildBevelBox("CollapsePlateBevel", plateSize, 0.022f, plateSize);
        Vector3[] plateVertices = plateMesh.vertices;
        for (int i = 0; i < plateVertices.Length; i++)
        {
            plateVertices[i] = Vector3.Scale(plateVertices[i], plateSize);
        }

        plateMesh.vertices = plateVertices;
        plateMesh.RecalculateBounds();
        Mesh plate = SaveMesh(plateMesh, MeshFolder + "/CollapsePlateBevel.asset");

        var crackMeshes = new Mesh[4];
        for (int i = 0; i < 4; i++)
        {
            crackMeshes[i] = SaveMesh(BuildCrackMesh("CollapseCrack_" + i, i), MeshFolder + "/CollapseCrack_" + i + ".asset");
        }

        Texture2D detail = WritePlateTexture(TextureFolder + "/CollapsePlate_Detail.png");

        Material floor = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
        Color floorColor = floor != null ? floor.GetColor("_BaseColor") : new Color(0.227f, 0.227f, 0.322f, 1f);

        Material intact = CreateOrLoad(MaterialFolder + "/Mat_CollapsePlate.mat", floor, "Universal Render Pipeline/Lit");
        intact.SetTexture("_BaseMap", detail);
        intact.SetColor("_BaseColor", floorColor);
        EditorUtility.SetDirty(intact);

        Material cracked = CreateOrLoad(MaterialFolder + "/Mat_CollapsePlateCracked.mat", floor, "Universal Render Pipeline/Lit");
        cracked.SetTexture("_BaseMap", detail);
        Color darker = floorColor * 0.62f;
        darker.a = 1f;
        cracked.SetColor("_BaseColor", darker);
        EditorUtility.SetDirty(cracked);

        Material crack = CreateOrLoad(MaterialFolder + "/Mat_CollapseCrack.mat", null, "Universal Render Pipeline/Unlit");
        crack.SetColor("_BaseColor", CrackColor);
        EditorUtility.SetDirty(crack);

        WirePrefab(plate, crackMeshes, intact, cracked, crack);
        AssetDatabase.SaveAssets();
    }

    private static void WirePrefab(Mesh plate, Mesh[] crackMeshes, Material intact, Material cracked, Material crackMaterial)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform visual = root.transform.Find("Visual");
            var visualComponent = visual.GetComponent<CollapsingTileVisual>();
            var pieces = new Renderer[4];
            var cracks = new GameObject[4];

            for (int i = 0; i < 4; i++)
            {
                Transform piece = visual.Find("Piece_" + i);
                float sx = (i & 1) == 0 ? -1f : 1f;
                float sz = i < 2 ? -1f : 1f;
                piece.localPosition = new Vector3(sx * PlateOffset, FloorTop - PlateHeight * 0.5f, sz * PlateOffset);
                piece.localRotation = Quaternion.identity;
                piece.localScale = Vector3.one;
                piece.GetComponent<MeshFilter>().sharedMesh = plate;
                var pieceRenderer = piece.GetComponent<MeshRenderer>();
                pieceRenderer.sharedMaterial = intact;
                pieces[i] = pieceRenderer;

                Transform crack = piece.Find("Crack");
                for (int c = crack.childCount - 1; c >= 0; c--)
                {
                    Object.DestroyImmediate(crack.GetChild(c).gameObject);
                }

                // Pivot at the tile centre so scaling the crack makes it spread outward from the middle.
                crack.localPosition = new Vector3(-sx * PlateOffset, PlateHeight * 0.5f + CrackLift, -sz * PlateOffset);
                crack.localRotation = Quaternion.identity;
                crack.localScale = Vector3.one;
                crack.gameObject.layer = 0;
                var filter = crack.GetComponent<MeshFilter>();
                if (filter == null)
                {
                    filter = crack.gameObject.AddComponent<MeshFilter>();
                }

                filter.sharedMesh = crackMeshes[i];
                var crackRenderer = crack.GetComponent<MeshRenderer>();
                if (crackRenderer == null)
                {
                    crackRenderer = crack.gameObject.AddComponent<MeshRenderer>();
                }

                crackRenderer.sharedMaterial = crackMaterial;
                crackRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                crackRenderer.receiveShadows = false;
                crackRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                crackRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                crack.gameObject.SetActive(false);
                cracks[i] = crack.gameObject;
            }

            var serialized = new SerializedObject(visualComponent);
            SetArray(serialized.FindProperty("pieces"), pieces);
            SetArray(serialized.FindProperty("cracks"), cracks);
            serialized.FindProperty("intactMaterial").objectReferenceValue = intact;
            serialized.FindProperty("crackedMaterial").objectReferenceValue = cracked;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    // ---------- Crack mesh ----------

    /// <summary>
    /// Jagged, tapering ribbons for one plate quadrant, in tile space (pivot = tile centre, y = 0).
    /// A main crack runs from the centre seam toward the outer corner with two branches; seeded per plate
    /// so the four plates do not form a symmetric pinwheel.
    /// </summary>
    private static Mesh BuildCrackMesh(string name, int quadrant)
    {
        float sx = (quadrant & 1) == 0 ? -1f : 1f;
        float sz = quadrant < 2 ? -1f : 1f;
        var random = new System.Random(31 + quadrant * 17);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        // Main crack: from the inner corner toward the outer corner with lateral jitter.
        float angle = 45f + Next(random, -16f, 16f);
        var main = new List<Vector2> { new Vector2(0.035f, 0.035f) };
        Vector2 point = main[0];
        for (int s = 0; s < 4; s++)
        {
            float a = (angle + Next(random, -24f, 24f)) * Mathf.Deg2Rad;
            point += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Next(random, 0.085f, 0.11f);
            point = Clamp(point);
            main.Add(point);
        }

        AddRibbon(vertices, triangles, main, 0.05f, 0.018f, sx, sz);

        // Two branches leaving the main crack toward the plate's sides.
        for (int b = 0; b < 2; b++)
        {
            int startIndex = 1 + b;
            Vector2 start = main[startIndex];
            float branchAngle = (b == 0 ? angle + 55f : angle - 55f) + Next(random, -10f, 10f);
            var branch = new List<Vector2> { start };
            Vector2 p = start;
            for (int s = 0; s < 2; s++)
            {
                float a = (branchAngle + Next(random, -20f, 20f)) * Mathf.Deg2Rad;
                p += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Next(random, 0.06f, 0.085f);
                p = Clamp(p);
                branch.Add(p);
            }

            AddRibbon(vertices, triangles, branch, 0.032f, 0.012f, sx, sz);
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        var normals = new Vector3[vertices.Count];
        for (int i = 0; i < normals.Length; i++)
        {
            normals[i] = Vector3.up;
        }

        mesh.normals = normals;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector2 Clamp(Vector2 p)
    {
        // Stay on the plate top, away from its chamfer (plate spans 0.02-0.48 from the centre).
        return new Vector2(Mathf.Clamp(p.x, 0.04f, 0.43f), Mathf.Clamp(p.y, 0.04f, 0.43f));
    }

    private static float Next(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private static void AddRibbon(List<Vector3> vertices, List<int> triangles, List<Vector2> points, float startWidth, float endWidth,
        float sx, float sz)
    {
        int baseIndex = vertices.Count;
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 previous = points[Mathf.Max(0, i - 1)];
            Vector2 next = points[Mathf.Min(points.Count - 1, i + 1)];
            Vector2 direction = (next - previous).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x);
            float t = points.Count > 1 ? i / (float)(points.Count - 1) : 0f;
            float half = Mathf.Lerp(startWidth, endWidth, t) * 0.5f;
            if (i == points.Count - 1)
            {
                half = 0.002f;
            }

            Vector2 left = points[i] + side * half;
            Vector2 right = points[i] - side * half;
            vertices.Add(new Vector3(left.x * sx, 0f, left.y * sz));
            vertices.Add(new Vector3(right.x * sx, 0f, right.y * sz));
        }

        bool flip = sx * sz > 0f;
        for (int i = 0; i < points.Count - 1; i++)
        {
            int a = baseIndex + i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;
            // Wind so the ribbon faces up whatever the quadrant mirror is.
            if (flip)
            {
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
            else
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }
    }

    // ---------- Plate texture ----------

    /// <summary>
    /// Greyscale detail multiplied over the floor colour: a darker outer frame with corner rivets around a
    /// deep inset groove around a slightly lifted panel. Distinct from the floor tile's soft seam.
    /// </summary>
    private static Texture2D WritePlateTexture(string path)
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var random = new System.Random(13);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float value;
                if (edge < 0.15f)
                {
                    value = 0.8f;
                    float du = Mathf.Min(u, 1f - u) - 0.075f;
                    float dv = Mathf.Min(v, 1f - v) - 0.075f;
                    if (du * du + dv * dv < 0.028f * 0.028f)
                    {
                        value = 1f;
                    }
                }
                else
                {
                    // Soft centre lift so the panel reads as a raised plate inside its frame.
                    value = 0.94f + 0.06f * Mathf.Clamp01((edge - 0.15f) / 0.2f);
                }

                // Deep groove between frame and panel, plus a thin highlight on the panel side.
                value *= 1f - 0.5f * Mathf.Exp(-Mathf.Pow((edge - 0.15f) / 0.012f, 2f));
                value *= 1f + 0.08f * Mathf.Exp(-Mathf.Pow((edge - 0.175f) / 0.01f, 2f));
                value *= 1f + ((float)random.NextDouble() - 0.5f) * 0.03f;
                value = Mathf.Clamp01(value);
                texture.SetPixel(x, y, new Color(value, value, value, 1f));
            }
        }

        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = size;
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = size;
        android.format = TextureImporterFormat.ASTC_6x6;
        importer.SetPlatformTextureSettings(android);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- Helpers ----------

    private static Material CreateOrLoad(string path, Material template, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = template != null ? new Material(template) : new Material(Shader.Find(shaderName));
        material.name = Path.GetFileNameWithoutExtension(path);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            // Copy through the Mesh API (not CopySerialized) so the GPU buffers are re-uploaded immediately.
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            if (mesh.uv.Length == mesh.vertexCount)
            {
                existing.SetUVs(0, mesh.uv);
            }

            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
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
