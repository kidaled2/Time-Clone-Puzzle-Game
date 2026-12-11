using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Player eye expressions: builds the "^" happy-eye arc mesh, adds hidden happy eyes next to the oval eyes
/// on the player's head and wires PlayerEyeExpressions. Safe to re-run.
/// </summary>
public static class PlayerFaceBuilder
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Core/Player.prefab";
    private const string ArcMeshPath = "Assets/Models/Player/PlayerEyeHappyArc.asset";

    [MenuItem("Temporal Echo/Art/Build Player Eye Expressions")]
    public static void Build()
    {
        Mesh arc = BuildArcMesh();
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        Transform head = root.transform.Find("Character_Root/Head");
        Transform leftEye = head.Find("Eye_Left");
        Transform rightEye = head.Find("Eye_Right");
        // The oval eyes are drawn by the merged Face_Glow renderer (ActorArtBuilder); fall back to the shared glow.
        var eyeRenderer = leftEye.GetComponent<MeshRenderer>();
        Material glow = eyeRenderer != null
            ? eyeRenderer.sharedMaterial
            : AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Player/PlayerEyeGlow.mat");

        Renderer leftHappy = EnsureHappyEye(head, "EyeHappy_Left", leftEye, arc, glow);
        Renderer rightHappy = EnsureHappyEye(head, "EyeHappy_Right", rightEye, arc, glow);

        var expressions = root.GetComponent<PlayerEyeExpressions>();
        if (expressions == null)
        {
            expressions = root.AddComponent<PlayerEyeExpressions>();
        }

        var serialized = new SerializedObject(expressions);
        serialized.FindProperty("leftEye").objectReferenceValue = leftEye;
        serialized.FindProperty("rightEye").objectReferenceValue = rightEye;
        serialized.FindProperty("leftHappyEye").objectReferenceValue = leftHappy;
        serialized.FindProperty("rightHappyEye").objectReferenceValue = rightHappy;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
    }

    private static Renderer EnsureHappyEye(Transform head, string name, Transform eye, Mesh arc, Material material)
    {
        Transform existing = head.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(head, false);

        // Centred on the oval eye, the same width, slightly lower so the arc's middle sits where the eye was.
        go.transform.localPosition = eye.localPosition + new Vector3(0f, -0.02f, 0.005f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(eye.localScale.x, eye.localScale.x, eye.localScale.z);
        go.GetComponent<MeshFilter>().sharedMesh = arc;

        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;
        return renderer;
    }

    /// <summary>
    /// A thick "^"-shaped arc about one unit wide, facing +Z. Every face is emitted with both windings so it
    /// renders from any side with the unlit eye material.
    /// </summary>
    private static Mesh BuildArcMesh()
    {
        const int segments = 12;
        const float outerRadius = 0.55f;
        const float innerRadius = 0.3f;
        const float startAngle = 25f;
        const float endAngle = 155f;
        const float centreY = -0.2f;
        const float halfDepth = 0.5f;

        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        // Ring of (outer, inner) at front and back for every step.
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Deg2Rad * Mathf.Lerp(startAngle, endAngle, i / (float)segments);
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 centre = new Vector3(0f, centreY, 0f);
            vertices.Add(centre + direction * outerRadius + Vector3.forward * halfDepth);
            vertices.Add(centre + direction * innerRadius + Vector3.forward * halfDepth);
            vertices.Add(centre + direction * outerRadius - Vector3.forward * halfDepth);
            vertices.Add(centre + direction * innerRadius - Vector3.forward * halfDepth);
        }

        for (int i = 0; i < segments; i++)
        {
            int a = i * 4;
            int b = (i + 1) * 4;
            AddQuad(triangles, a, b, b + 1, a + 1);         // front
            AddQuad(triangles, a + 2, b + 2, b + 3, a + 3); // back
            AddQuad(triangles, a, b, b + 2, a + 2);         // outer edge
            AddQuad(triangles, a + 1, b + 1, b + 3, a + 3); // inner edge
        }

        int last = segments * 4;
        AddQuad(triangles, 0, 1, 3, 2);
        AddQuad(triangles, last, last + 1, last + 3, last + 2);

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ArcMeshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = "PlayerEyeHappyArc" };
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ArcMeshPath));
            AssetDatabase.CreateAsset(mesh, ArcMeshPath);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });
    }
}
