using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the laser gate art: low dark emitter and receiver posts (0.5 x 0.8) with a round lens at beam height,
/// a beam made of a unit core (>= 0.09 unit wide, ~9.7 px at 1080x2340 portrait) inside a soft halo, three dashes
/// that slide from emitter to receiver, a four-bit spark for the cut point, a four-tooth crown on the receiver, and
/// the bar/dot meshes of the door lintel "beam bar". Colours come from the existing cyan/magenta/amber family: lit and
/// dim parts reuse the shared timed-switch segment materials, the halo gets one shared transparent material per
/// variant. Renderer budget: the three dashes and the four spark bits are each drawn by one MergedPartsMesh, the
/// four crown teeth are one baked mesh and each lintel half (bar + dot) is one baked mesh, so an emitter costs 5
/// renderers, a receiver 3 and a beam door's lintel 2. Creates LaserEmitter.prefab and LaserReceiver.prefab when missing, otherwise rewires them and keeps
/// their GUIDs. Safe to re-run.
/// </summary>
public static class LaserGateArtBuilder
{
    private const string MeshFolder = "Assets/Models/Mechanics/LaserGate";
    private const string MaterialFolder = "Assets/Materials/Mechanics";
    public const string EmitterPrefabPath = "Assets/Prefabs/Mechanics/LaserEmitter.prefab";
    public const string ReceiverPrefabPath = "Assets/Prefabs/Mechanics/LaserReceiver.prefab";
    private const string DarkFrameMaterialPath = "Assets/Materials/Mechanics/Mechanic_DarkFrame.mat";
    private const string BeamTemplatePath = "Assets/Materials/Mechanics/Exit_Beam.mat";
    private const string DashMaterialPath = "Assets/Materials/Mechanics/Mat_TimedSwitch_Needle.mat";
    private const string UnlitShader = "Universal Render Pipeline/Unlit";

    private static readonly string[] VariantNames = { "Cyan", "Magenta", "Amber" };

    private const float PostWidth = 0.5f;
    private const float PostHeight = 0.8f;
    private const float FloorTop = 0.05f;
    private const float RootY = 0.5f;
    private const float BeamHeight = 0.35f;
    private const float LensOffset = 0.28f;

    // Beam bar on top of the paired one-cell door: both halves plus dots stay inside the cell even when split.
    private const float LintelHalfLength = 0.32f;
    private const float LintelSplitOffset = 0.1f;
    private const float LensRadius = 0.15f;
    private const float LensDepth = 0.06f;
    private const int DashCount = 3;
    private const int SparkCount = 4;

    [MenuItem("Temporal Echo/Art/Build Laser Gate Art")]
    public static void Build()
    {
        EnsureFolder(MeshFolder);
        EnsureFolder(MaterialFolder);

        Mesh postMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserPost", new Vector3(PostWidth, PostHeight, PostWidth), 0.04f, Vector3.one),
            MeshFolder + "/LaserPost.asset");
        Mesh lensMesh = SaveMesh(BuildDisc("LaserLens", LensRadius, LensDepth, 32), MeshFolder + "/LaserLens.asset");
        Mesh unitMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserBeamUnit", Vector3.one, 0.001f, Vector3.one),
            MeshFolder + "/LaserBeamUnit.asset");
        Mesh dashMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserDash", new Vector3(0.13f, 0.13f, 0.2f), 0.01f, Vector3.one),
            MeshFolder + "/LaserDash.asset");
        Mesh sparkMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserSparkBit", new Vector3(0.08f, 0.08f, 0.08f), 0.01f, Vector3.one),
            MeshFolder + "/LaserSparkBit.asset");
        Mesh toothMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserCrownTooth", new Vector3(0.13f, 0.16f, 0.13f), 0.015f, Vector3.one),
            MeshFolder + "/LaserCrownTooth.asset");
        Mesh barMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserLintelBar", new Vector3(LintelHalfLength, 0.08f, 0.08f), 0.01f, Vector3.one),
            MeshFolder + "/LaserLintelBar.asset");
        Mesh dotMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("LaserLintelDot", new Vector3(0.14f, 0.14f, 0.14f), 0.015f, Vector3.one),
            MeshFolder + "/LaserLintelDot.asset");
        Mesh halfMesh = BuildLintelHalf(barMesh, dotMesh);

        var lit = new Material[3];
        var dim = new Material[3];
        var halo = new Material[3];
        Material template = AssetDatabase.LoadAssetAtPath<Material>(BeamTemplatePath);
        for (int i = 0; i < 3; i++)
        {
            lit[i] = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_TimedSwitch_SegmentLit_" + VariantNames[i] + ".mat");
            dim[i] = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_TimedSwitch_SegmentDim_" + VariantNames[i] + ".mat");
            halo[i] = CreateOrLoad(MaterialFolder + "/Mat_Laser_Halo_" + VariantNames[i] + ".mat", template);
            Color color = MechanicColorPalette.GetAccent((MechanicColorVariant)i);
            color.a = 0.38f;
            halo[i].SetColor("_BaseColor", color);
            EditorUtility.SetDirty(halo[i]);
        }

        Material darkFrame = AssetDatabase.LoadAssetAtPath<Material>(DarkFrameMaterialPath);
        Material dash = AssetDatabase.LoadAssetAtPath<Material>(DashMaterialPath);

        WireEmitter(postMesh, lensMesh, unitMesh, dashMesh, sparkMesh, barMesh, dotMesh, halfMesh, darkFrame, dash, lit, dim, halo);
        WireReceiver(postMesh, lensMesh, toothMesh, darkFrame, lit[0], dim[0]);
        AssetDatabase.SaveAssets();
    }

    /// <summary>One lintel half: the bar centred on the half's origin and the dot at its outer (-x) end.</summary>
    private static Mesh BuildLintelHalf(Mesh barMesh, Mesh dotMesh)
    {
        var combine = new[]
        {
            new CombineInstance { mesh = barMesh, transform = Matrix4x4.identity },
            new CombineInstance { mesh = dotMesh, transform = Matrix4x4.Translate(new Vector3(-LintelHalfLength * 0.5f, 0f, 0f)) }
        };
        var mesh = new Mesh { name = "LaserLintelHalf" };
        mesh.CombineMeshes(combine, true, true);
        mesh.RecalculateBounds();
        return MergedPartsBuild.StoreMesh(mesh, MeshFolder + "/LaserLintelHalf.asset");
    }

    private static void WireEmitter(Mesh postMesh, Mesh lensMesh, Mesh unitMesh, Mesh dashMesh, Mesh sparkMesh, Mesh barMesh,
        Mesh dotMesh, Mesh halfMesh, Material darkFrame, Material dashMaterial, Material[] lit, Material[] dim, Material[] halo)
    {
        GameObject root = LoadOrSeed(EmitterPrefabPath, "LaserEmitter");
        try
        {
            ConfigureRoot(root);
            LaserGate gate = root.GetComponent<LaserGate>();
            if (gate == null)
            {
                gate = root.AddComponent<LaserGate>();
            }

            var visual = root.GetComponent<LaserGateVisual>();
            if (visual == null)
            {
                visual = root.AddComponent<LaserGateVisual>();
            }

            Transform visualRoot = Child(root.transform, "Visual");
            ResetLocal(visualRoot, Vector3.zero);
            Setup(Child(visualRoot, "Post"), new Vector3(0f, FloorTop - RootY + PostHeight * 0.5f, 0f), postMesh, darkFrame);
            float beamY = FloorTop + BeamHeight - RootY;
            Renderer lens = Setup(Child(visualRoot, "Emitter_Lens"), new Vector3(0f, beamY, PostWidth * 0.5f), lensMesh, lit[0]);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Transform beam = Child(visualRoot, "Beam");
            ResetLocal(beam, new Vector3(0f, beamY, LensOffset));
            Renderer haloRenderer = Setup(Child(beam, "Beam_Halo"), new Vector3(0f, 0f, 0.5f), unitMesh, halo[0]);
            Renderer coreRenderer = Setup(Child(beam, "Beam_Core"), new Vector3(0f, 0f, 0.5f), unitMesh, lit[0]);

            var dashes = new Transform[DashCount];
            for (int i = 0; i < DashCount; i++)
            {
                dashes[i] = Child(beam, "Dash_" + i);
                Setup(dashes[i], new Vector3(0f, 0f, 0.3f + i * 0.75f), dashMesh, dashMaterial);
            }

            Transform dashHost = Child(beam, "Dashes_Merged");
            ResetLocal(dashHost, Vector3.zero);
            MergedPartsBuild.ConfigureMerged(dashHost, dashes, dashMaterial, MeshFolder + "/LaserDashesMerged.asset",
                ShadowCastingMode.Off, false);

            Transform spark = Child(beam, "Spark");
            ResetLocal(spark, Vector3.zero);
            spark.gameObject.SetActive(true);
            var bits = new Transform[SparkCount];
            for (int i = 0; i < SparkCount; i++)
            {
                float angle = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Transform pivot = Child(spark, "Bit_" + i);
                Setup(pivot, new Vector3(Mathf.Cos(angle) * 0.13f, Mathf.Sin(angle) * 0.13f, -0.04f), sparkMesh, lit[0]);
                pivot.localRotation = Quaternion.Euler(0f, 0f, 45f);
                bits[i] = pivot;
            }

            var bitRenderers = new Renderer[]
            {
                MergedPartsBuild.ConfigureMerged(spark, bits, lit[0], MeshFolder + "/LaserSparkMerged.asset", ShadowCastingMode.Off, false)
            };

            var serialized = new SerializedObject(visual);
            serialized.FindProperty("gate").objectReferenceValue = gate;
            serialized.FindProperty("emitterVisual").objectReferenceValue = visualRoot;
            serialized.FindProperty("beamRoot").objectReferenceValue = beam;
            serialized.FindProperty("beamCore").objectReferenceValue = coreRenderer.transform;
            serialized.FindProperty("beamHalo").objectReferenceValue = haloRenderer.transform;
            serialized.FindProperty("beamCoreRenderer").objectReferenceValue = coreRenderer;
            serialized.FindProperty("beamHaloRenderer").objectReferenceValue = haloRenderer;
            serialized.FindProperty("emitterLensRenderer").objectReferenceValue = lens;
            SetArray(serialized.FindProperty("dashes"), dashes);
            serialized.FindProperty("spark").objectReferenceValue = spark;
            SetArray(serialized.FindProperty("sparkBits"), bits);
            SetArray(serialized.FindProperty("sparkRenderers"), bitRenderers);
            SetArray(serialized.FindProperty("litMaterials"), lit);
            SetArray(serialized.FindProperty("dimMaterials"), dim);
            SetArray(serialized.FindProperty("haloMaterials"), halo);
            serialized.FindProperty("lintelBarMesh").objectReferenceValue = barMesh;
            serialized.FindProperty("lintelDotMesh").objectReferenceValue = dotMesh;
            serialized.FindProperty("lintelHalfMesh").objectReferenceValue = halfMesh;
            serialized.FindProperty("lintelHalfLength").floatValue = LintelHalfLength;
            serialized.FindProperty("lintelSplitOffset").floatValue = LintelSplitOffset;
            serialized.FindProperty("lensOffset").floatValue = LensOffset;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Edit-mode look: a 2-unit cyan beam, no spark.
            haloRenderer.transform.localScale = new Vector3(0.26f, 0.26f, 1f);
            coreRenderer.transform.localScale = new Vector3(0.09f, 0.09f, 1f);
            spark.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root, EmitterPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void WireReceiver(Mesh postMesh, Mesh lensMesh, Mesh toothMesh, Material darkFrame, Material lensLit, Material toothDim)
    {
        GameObject root = LoadOrSeed(ReceiverPrefabPath, "LaserReceiver");
        try
        {
            ConfigureRoot(root);
            Transform visualRoot = Child(root.transform, "Visual");
            ResetLocal(visualRoot, Vector3.zero);
            float postTop = FloorTop - RootY + PostHeight;
            Setup(Child(visualRoot, "Post"), new Vector3(0f, FloorTop - RootY + PostHeight * 0.5f, 0f), postMesh, darkFrame);
            Renderer lens = Setup(Child(visualRoot, "Receiver_Lens"), new Vector3(0f, FloorTop + BeamHeight - RootY, PostWidth * 0.5f), lensMesh, lensLit);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Transform crown = Child(visualRoot, "Crown");
            ResetLocal(crown, new Vector3(0f, postTop, 0f));
            // The four teeth move and change material together: bake them into one mesh on Crown itself
            // (LaserGateVisual collects the crown's renderers with GetComponentsInChildren).
            var teeth = new List<MeshFilter>();
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? -0.15f : 0.15f;
                float z = (i & 2) == 0 ? -0.15f : 0.15f;
                Transform tooth = Child(crown, "Tooth_" + i);
                Setup(tooth, new Vector3(x, 0.08f, z), toothMesh, toothDim);
                teeth.Add(tooth.GetComponent<MeshFilter>());
            }

            Mesh crownMesh = MergedPartsBuild.BakeStatic(crown, teeth, MeshFolder + "/LaserCrownMerged.asset");
            foreach (MeshFilter tooth in teeth)
            {
                Object.DestroyImmediate(tooth.gameObject);
            }

            Renderer crownRenderer = Setup(crown, new Vector3(0f, postTop, 0f), crownMesh, toothDim);
            crownRenderer.transform.localPosition = new Vector3(0f, postTop, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, ReceiverPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static GameObject LoadOrSeed(string path, string name)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            var seed = new GameObject(name);
            PrefabUtility.SaveAsPrefabAsset(seed, path);
            Object.DestroyImmediate(seed);
        }

        return PrefabUtility.LoadPrefabContents(path);
    }

    /// <summary>Solid post: Wall layer with a box collider, like a wall block.</summary>
    private static void ConfigureRoot(GameObject root)
    {
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            root.layer = wallLayer;
        }

        var collider = root.GetComponent<BoxCollider>();
        if (collider == null)
        {
            collider = root.AddComponent<BoxCollider>();
        }

        collider.size = new Vector3(0.8f, 1f, 0.8f);
        collider.center = Vector3.zero;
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

    private static void ResetLocal(Transform target, Vector3 position)
    {
        target.localPosition = position;
        target.localRotation = Quaternion.identity;
        target.localScale = Vector3.one;
        target.gameObject.layer = 0;
    }

    private static Renderer Setup(Transform target, Vector3 position, Mesh mesh, Material material)
    {
        ResetLocal(target, position);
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
        meshRenderer.receiveShadows = false;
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

    /// <summary>Closed cylinder along +y (rotated to face along the beam by its transform).</summary>
    private static Mesh BuildDisc(string name, float radius, float height, int sides)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        float half = height * 0.5f;

        for (int cap = 0; cap < 2; cap++)
        {
            float y = cap == 0 ? half : -half;
            Vector3 normal = cap == 0 ? Vector3.up : Vector3.down;
            int centre = vertices.Count;
            vertices.Add(new Vector3(0f, y, 0f));
            normals.Add(normal);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius));
                normals.Add(normal);
            }

            for (int i = 0; i < sides; i++)
            {
                if (cap == 0)
                {
                    triangles.Add(centre);
                    triangles.Add(centre + 1 + i);
                    triangles.Add(centre + 2 + i);
                }
                else
                {
                    triangles.Add(centre);
                    triangles.Add(centre + 2 + i);
                    triangles.Add(centre + 1 + i);
                }
            }
        }

        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides;
            float a1 = (i + 1) * Mathf.PI * 2f / sides;
            var n0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
            var n1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
            int start = vertices.Count;
            vertices.Add(n0 * radius + Vector3.up * half);
            vertices.Add(n1 * radius + Vector3.up * half);
            vertices.Add(n1 * radius - Vector3.up * half);
            vertices.Add(n0 * radius - Vector3.up * half);
            normals.Add(n0);
            normals.Add(n1);
            normals.Add(n1);
            normals.Add(n0);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start);
            triangles.Add(start + 3);
            triangles.Add(start + 2);
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Material CreateOrLoad(string path, Material template)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = template != null ? new Material(template) : new Material(Shader.Find(UnlitShader));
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
