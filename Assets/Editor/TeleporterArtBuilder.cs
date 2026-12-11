using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the teleporter pad art: a sunken round base with a violet glow disc, a raised circle ring or square
/// frame (the pair's shape), three iris blades, a cargo ring for a box resting on the pad, a light column for the
/// teleport flash and five motes. Shared materials only (one violet for every pad); TeleporterPadVisual drives
/// state with a MaterialPropertyBlock. Sized close to a full tile with thick (>= 0.12 unit) frames (dark base
/// colour, strong violet emission) over a deep violet well, so the pad and its circle/square pairing stay readable
/// at 1080x2340 portrait. The three blades are drawn by one renderer on Iris and the five motes by one on Motes
/// (MergedPartsMesh), so an idle pad costs 5 renderers instead of 11. Creates the prefab when missing, otherwise rewires it and keeps its GUID.
/// Safe to re-run.
/// </summary>
public static class TeleporterArtBuilder
{
    private const string MeshFolder = "Assets/Models/Mechanics/Teleporter";
    private const string MaterialFolder = "Assets/Materials/Mechanics";
    private const string PrefabPath = "Assets/Prefabs/Mechanics/TeleporterPad.prefab";
    private const string DarkFrameMaterialPath = "Assets/Materials/Mechanics/Mechanic_DarkFrame.mat";
    private const string BeamTemplatePath = "Assets/Materials/Mechanics/Exit_Beam.mat";
    private const string LitShader = "Universal Render Pipeline/Lit";
    private const string UnlitShader = "Universal Render Pipeline/Unlit";

    private const float BaseRadius = 0.47f;
    private const float BaseHeight = 0.05f;
    private const float GlowRadius = 0.41f;
    private const float FrameHeight = 0.1f;
    private const float RingInner = 0.31f;
    private const float RingOuter = 0.44f;
    private const float SquareOuter = 0.86f;
    private const float SquareBar = 0.12f;
    private const float BladeLength = 0.34f;
    private const float BladeWidth = 0.085f;
    private const float BladeHeight = 0.04f;
    private const float CargoInner = 0.45f;
    private const float CargoOuter = 0.5f;
    private const float IrisOpenRadius = 0.2f;
    private const float ColumnRadius = 0.38f;
    private const int MoteCount = 5;

    private static readonly Color GlowColor = new Color(0.34f, 0.17f, 0.78f, 1f);
    private static readonly Color FrameColor = new Color(0.66f, 0.42f, 1f, 1f);
    private static readonly Color IrisColor = new Color(0.9f, 0.86f, 1f, 1f);
    private static readonly Color ColumnColor = new Color(0.72f, 0.5f, 1f, 0.55f);

    [MenuItem("Temporal Echo/Art/Build Teleporter Art")]
    public static void Build()
    {
        EnsureFolder(MeshFolder);
        EnsureFolder(MaterialFolder);

        Mesh baseMesh = SaveMesh(BuildCylinder("TeleporterBase", BaseRadius, BaseHeight, 48), MeshFolder + "/TeleporterBase.asset");
        Mesh glowMesh = SaveMesh(BuildCylinder("TeleporterGlow", GlowRadius, 0.012f, 48), MeshFolder + "/TeleporterGlow.asset");
        Mesh ringMesh = SaveMesh(BuildAnnulus("TeleporterRing", RingInner, RingOuter, FrameHeight, 48), MeshFolder + "/TeleporterRing.asset");
        Mesh squareMesh = SaveMesh(BuildSquareFrame("TeleporterSquare"), MeshFolder + "/TeleporterSquare.asset");
        Mesh bladeMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("TeleporterBlade", new Vector3(BladeLength, BladeHeight, BladeWidth), 0.012f, Vector3.one),
            MeshFolder + "/TeleporterBlade.asset");
        Mesh cargoMesh = SaveMesh(BuildAnnulus("TeleporterCargoRing", CargoInner, CargoOuter, 0.02f, 48), MeshFolder + "/TeleporterCargoRing.asset");
        Mesh columnMesh = SaveMesh(BuildCylinder("TeleporterColumn", ColumnRadius, 1f, 24), MeshFolder + "/TeleporterColumn.asset");
        Mesh moteMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("TeleporterMote", new Vector3(0.045f, 0.045f, 0.045f), 0.01f, Vector3.one),
            MeshFolder + "/TeleporterMote.asset");

        Material glow = CreateOrLoad(MaterialFolder + "/Mat_Teleporter_Glow.mat", UnlitShader, null);
        glow.SetColor("_BaseColor", GlowColor);
        EditorUtility.SetDirty(glow);

        Material frame = CreateOrLoad(MaterialFolder + "/Mat_Teleporter_Frame.mat", LitShader, null);
        frame.SetColor("_BaseColor", FrameColor * 0.6f);
        frame.SetColor("_EmissionColor", FrameColor * 3.2f);
        frame.EnableKeyword("_EMISSION");
        frame.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        frame.SetFloat("_Smoothness", 0.3f);
        EditorUtility.SetDirty(frame);

        Material iris = CreateOrLoad(MaterialFolder + "/Mat_Teleporter_Iris.mat", LitShader, null);
        iris.SetColor("_BaseColor", IrisColor);
        iris.SetColor("_EmissionColor", IrisColor * 0.8f);
        iris.EnableKeyword("_EMISSION");
        iris.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        iris.SetFloat("_Smoothness", 0.5f);
        EditorUtility.SetDirty(iris);

        Material column = CreateOrLoad(MaterialFolder + "/Mat_Teleporter_Column.mat", UnlitShader,
            AssetDatabase.LoadAssetAtPath<Material>(BeamTemplatePath));
        column.SetColor("_BaseColor", ColumnColor);
        EditorUtility.SetDirty(column);

        Material darkFrame = AssetDatabase.LoadAssetAtPath<Material>(DarkFrameMaterialPath);

        WirePrefab(baseMesh, glowMesh, ringMesh, squareMesh, bladeMesh, cargoMesh, columnMesh, moteMesh,
            darkFrame, glow, frame, iris, column);
        AssetDatabase.SaveAssets();
    }

    private static void WirePrefab(Mesh baseMesh, Mesh glowMesh, Mesh ringMesh, Mesh squareMesh, Mesh bladeMesh, Mesh cargoMesh,
        Mesh columnMesh, Mesh moteMesh, Material darkFrame, Material glow, Material frame, Material iris, Material column)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            var seed = new GameObject("TeleporterPad");
            seed.AddComponent<TeleporterPad>();
            seed.AddComponent<TeleporterPadVisual>();
            PrefabUtility.SaveAsPrefabAsset(seed, PrefabPath);
            Object.DestroyImmediate(seed);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root.GetComponent<TeleporterPad>() == null)
            {
                root.AddComponent<TeleporterPad>();
            }

            var visual = root.GetComponent<TeleporterPadVisual>();
            if (visual == null)
            {
                visual = root.AddComponent<TeleporterPadVisual>();
            }

            Transform visualRoot = Child(root.transform, "Visual");
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
            visualRoot.localScale = Vector3.one;

            Setup(Child(visualRoot, "Pad_Base"), new Vector3(0f, 0f, 0f), baseMesh, darkFrame);
            Renderer glowRenderer = Setup(Child(visualRoot, "Pad_Glow"), new Vector3(0f, BaseHeight, 0f), glowMesh, glow);
            Renderer circleRenderer = Setup(Child(visualRoot, "Frame_Circle"), new Vector3(0f, BaseHeight, 0f), ringMesh, frame);
            Renderer squareRenderer = Setup(Child(visualRoot, "Frame_Square"), new Vector3(0f, BaseHeight, 0f), squareMesh, frame);

            Transform irisRoot = Child(visualRoot, "Iris");
            irisRoot.localPosition = new Vector3(0f, BaseHeight + 0.012f, 0f);
            irisRoot.localRotation = Quaternion.identity;
            irisRoot.localScale = Vector3.one;
            var blades = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                blades[i] = Child(irisRoot, "Blade_" + i);
                Setup(blades[i], new Vector3(0f, BladeHeight * 0.5f, 0f), bladeMesh, iris);
            }

            Renderer cargoRenderer = Setup(Child(visualRoot, "CargoRing"), new Vector3(0f, BaseHeight + 0.005f, 0f), cargoMesh, frame);

            Transform columnTransform = Child(visualRoot, "Column");
            Renderer columnRenderer = Setup(columnTransform, new Vector3(0f, BaseHeight, 0f), columnMesh, column);

            Transform motesRoot = Child(visualRoot, "Motes");
            motesRoot.localPosition = Vector3.zero;
            motesRoot.localRotation = Quaternion.identity;
            motesRoot.localScale = Vector3.one;
            var motes = new Transform[MoteCount];
            for (int i = 0; i < MoteCount; i++)
            {
                motes[i] = Child(motesRoot, "Mote_" + i);
                Setup(motes[i], new Vector3(0f, 0.1f + i * 0.1f, 0f), moteMesh, frame);
            }

            var serialized = new SerializedObject(visual);
            serialized.FindProperty("visualRoot").objectReferenceValue = visualRoot;
            serialized.FindProperty("glowRenderer").objectReferenceValue = glowRenderer;
            serialized.FindProperty("circleFrameRenderer").objectReferenceValue = circleRenderer;
            serialized.FindProperty("squareFrameRenderer").objectReferenceValue = squareRenderer;
            serialized.FindProperty("iris").objectReferenceValue = irisRoot;
            SetArray(serialized.FindProperty("irisBlades"), blades);
            serialized.FindProperty("cargoRingRenderer").objectReferenceValue = cargoRenderer;
            serialized.FindProperty("column").objectReferenceValue = columnTransform;
            serialized.FindProperty("columnRenderer").objectReferenceValue = columnRenderer;
            SetArray(serialized.FindProperty("motes"), motes);
            serialized.FindProperty("irisOpenRadius").floatValue = IrisOpenRadius;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Edit-mode look: Ready iris (open), circle frame (pads default to Circle), no cargo ring, no column.
            squareRenderer.enabled = false;
            cargoRenderer.enabled = false;
            columnTransform.gameObject.SetActive(false);
            for (int i = 0; i < 3; i++)
            {
                float rad = i * 120f * Mathf.Deg2Rad;
                blades[i].localPosition = new Vector3(Mathf.Sin(rad) * IrisOpenRadius, BladeHeight * 0.5f, Mathf.Cos(rad) * IrisOpenRadius);
                blades[i].localRotation = Quaternion.Euler(0f, i * 120f, 0f);
            }

            // One renderer per animated group; the blades and motes keep their transforms for TeleporterPadVisual.
            MergedPartsBuild.ConfigureMerged(irisRoot, blades, iris, MeshFolder + "/TeleporterIrisMerged.asset");
            MergedPartsBuild.ConfigureMerged(motesRoot, motes, frame, MeshFolder + "/TeleporterMotesMerged.asset");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform Child(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
        }

        return child;
    }

    private static Renderer Setup(Transform target, Vector3 position, Mesh mesh, Material material)
    {
        target.localPosition = position;
        target.localRotation = Quaternion.identity;
        target.localScale = Vector3.one;
        target.gameObject.layer = 0;

        var filter = target.GetComponent<MeshFilter>();
        if (filter == null)
        {
            filter = target.gameObject.AddComponent<MeshFilter>();
        }

        filter.sharedMesh = mesh;
        var meshRenderer = target.GetComponent<MeshRenderer>();
        if (meshRenderer == null)
        {
            meshRenderer = target.gameObject.AddComponent<MeshRenderer>();
        }

        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = true;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return meshRenderer;
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    // ---------- Meshes (base at y = 0) ----------

    private static Mesh BuildCylinder(string name, float radius, float height, int sides)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();

        int top = vertices.Count;
        vertices.Add(new Vector3(0f, height, 0f));
        normals.Add(Vector3.up);
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            vertices.Add(new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius));
            normals.Add(Vector3.up);
        }

        for (int i = 0; i < sides; i++)
        {
            triangles.Add(top);
            triangles.Add(top + 1 + i);
            triangles.Add(top + 2 + i);
        }

        AddWall(vertices, normals, triangles, radius, 0f, height, sides, true);

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildAnnulus(string name, float inner, float outer, float height, int sides)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();

        int start = vertices.Count;
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            vertices.Add(new Vector3(Mathf.Sin(a) * inner, height, Mathf.Cos(a) * inner));
            vertices.Add(new Vector3(Mathf.Sin(a) * outer, height, Mathf.Cos(a) * outer));
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
        }

        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            triangles.Add(k);
            triangles.Add(k + 1);
            triangles.Add(k + 3);
            triangles.Add(k);
            triangles.Add(k + 3);
            triangles.Add(k + 2);
        }

        AddWall(vertices, normals, triangles, outer, 0f, height, sides, true);
        AddWall(vertices, normals, triangles, inner, 0f, height, sides, false);

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddWall(List<Vector3> vertices, List<Vector3> normals, List<int> triangles,
        float radius, float bottom, float top, int sides, bool outward)
    {
        int start = vertices.Count;
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            Vector3 n = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            vertices.Add(n * radius + Vector3.up * bottom);
            vertices.Add(n * radius + Vector3.up * top);
            Vector3 normal = outward ? n : -n;
            normals.Add(normal);
            normals.Add(normal);
        }

        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            if (!outward)
            {
                triangles.Add(k);
                triangles.Add(k + 1);
                triangles.Add(k + 3);
                triangles.Add(k);
                triangles.Add(k + 3);
                triangles.Add(k + 2);
            }
            else
            {
                triangles.Add(k);
                triangles.Add(k + 3);
                triangles.Add(k + 1);
                triangles.Add(k);
                triangles.Add(k + 2);
                triangles.Add(k + 3);
            }
        }
    }

    private static Mesh BuildSquareFrame(string name)
    {
        float half = SquareOuter * 0.5f;
        float barCentre = half - SquareBar * 0.5f;
        var parts = new List<CombineInstance>();
        AddBar(parts, new Vector3(0f, FrameHeight * 0.5f, barCentre), new Vector3(SquareOuter, FrameHeight, SquareBar));
        AddBar(parts, new Vector3(0f, FrameHeight * 0.5f, -barCentre), new Vector3(SquareOuter, FrameHeight, SquareBar));
        AddBar(parts, new Vector3(barCentre, FrameHeight * 0.5f, 0f), new Vector3(SquareBar, FrameHeight, SquareOuter - SquareBar * 2f));
        AddBar(parts, new Vector3(-barCentre, FrameHeight * 0.5f, 0f), new Vector3(SquareBar, FrameHeight, SquareOuter - SquareBar * 2f));

        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        for (int i = 0; i < parts.Count; i++)
        {
            Object.DestroyImmediate(parts[i].mesh);
        }

        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddBar(List<CombineInstance> parts, Vector3 centre, Vector3 size)
    {
        Mesh box = EnvironmentArtBuilder.BuildBevelBox("Bar", size, 0.012f, Vector3.one);
        parts.Add(new CombineInstance { mesh = box, transform = Matrix4x4.Translate(centre) });
    }

    // ---------- Helpers ----------

    private static Material CreateOrLoad(string path, string shaderName, Material template)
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
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            // Clear() keeps the old vertex layout, so unset channels would hold uninitialised data: set them too.
            if (mesh.uv.Length == mesh.vertexCount)
            {
                existing.SetUVs(0, mesh.uv);
            }

            if (mesh.tangents.Length == mesh.vertexCount)
            {
                existing.SetTangents(mesh.tangents);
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
