using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Clone identity and replay-state ring (docs/CLONE_READABILITY.md): a flat 0.95 x 0.95 quad under the clone,
/// drawn by TimeClone/CloneStatusRing. Adds or refreshes the StatusRing child of the clone prefab. Safe to re-run.
/// </summary>
public static class CloneRingBuilder
{
    private const string ClonePrefab = "Assets/Prefabs/Clone.prefab";
    private const string QuadPath = "Assets/Models/Player/CloneStatusRingQuad.asset";
    private const string MaterialPath = "Assets/Materials/Clones/CloneStatusRing.mat";
    private const float QuadSize = 0.95f;

    [MenuItem("Temporal Echo/Art/Build Clone Status Ring")]
    public static void Build()
    {
        Mesh quad = BuildQuad();
        Material material = BuildMaterial();

        GameObject root = PrefabUtility.LoadPrefabContents(ClonePrefab);
        Transform ring = root.transform.Find("StatusRing");
        if (ring == null)
        {
            ring = new GameObject("StatusRing").transform;
            ring.SetParent(root.transform, false);
        }

        ring.gameObject.layer = root.layer;
        ring.localPosition = new Vector3(0f, -0.35f, 0f);
        ring.localRotation = Quaternion.identity;
        ring.localScale = Vector3.one;

        MeshFilter filter = GetOrAdd<MeshFilter>(ring.gameObject);
        filter.sharedMesh = quad;
        MeshRenderer renderer = GetOrAdd<MeshRenderer>(ring.gameObject);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        CloneStatusRing status = GetOrAdd<CloneStatusRing>(ring.gameObject);
        var serialized = new SerializedObject(status);
        serialized.FindProperty("clone").objectReferenceValue = root.GetComponent<CloneController>();
        serialized.FindProperty("ringRenderer").objectReferenceValue = renderer;
        serialized.FindProperty("heightOffset").floatValue = -0.35f;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, ClonePrefab);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T existing) ? existing : target.AddComponent<T>();
    }

    private static Mesh BuildQuad()
    {
        float h = QuadSize * 0.5f;
        var mesh = new Mesh { name = "CloneStatusRingQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h),
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(QuadPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, QuadPath);
        return mesh;
    }

    private static Material BuildMaterial()
    {
        Shader shader = Shader.Find("TimeClone/CloneStatusRing");
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        material.shader = shader;
        material.SetFloat("_Radius", 0.42f);
        material.SetFloat("_HalfSide", 0.30f);
        material.SetFloat("_Corner", 0.04f);
        material.SetFloat("_Thickness", 0.04f);
        // 0.4 rather than the note's 0.25: the magenta diamond track was too faint in greyscale captures.
        material.SetFloat("_TrackAlpha", 0.4f);
        material.SetFloat("_TipLength", 0.06f);
        material.SetFloat("_OutlineDarken", 0.6f);
        material.SetFloat("_OutlineWidth", 0.018f);
        material.SetFloat("_Intensity", 1.6f);
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }
}
