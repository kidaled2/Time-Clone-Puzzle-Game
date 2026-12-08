using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the player robot and hologram clone look: head with antenna, dark visor, glowing eyes and antenna
/// tip, the clone hologram materials and squash/stretch wiring. Safe to re-run.
/// </summary>
public static class ActorArtBuilder
{
    private const string PlayerPrefab = "Assets/Prefabs/Core/Player.prefab";
    private const string ClonePrefab = "Assets/Prefabs/Clone.prefab";
    private const string RoundedBoxPath = "Assets/Models/Player/PlayerRoundedBox.asset";
    private const string EyeMeshPath = "Assets/Models/Player/EyeLowPoly.asset";
    private const string HeadMeshPath = "Assets/Models/Player/PlayerHeadWithAntenna.asset";

    // Head transform under Character_Root (shared by player and clone); offsets below are in Character_Root units.
    private static readonly Vector3 HeadPosition = new Vector3(0f, 0.55f, 0f);
    private static readonly Vector3 HeadScale = new Vector3(0.42f, 0.38f, 0.38f);

    [MenuItem("Temporal Echo/Art/Build Actor Art")]
    public static void BuildAll()
    {
        Mesh roundedBox = AssetDatabase.LoadAssetAtPath<Mesh>(RoundedBoxPath);
        Mesh eyeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(EyeMeshPath);
        Mesh headMesh = BuildHeadWithAntenna(roundedBox);

        Material visor = CreateOrLoad("Assets/Materials/Player/PlayerVisor.mat", "Universal Render Pipeline/Lit");
        visor.SetColor("_BaseColor", new Color(0.025f, 0.04f, 0.075f, 1f));
        visor.SetFloat("_Smoothness", 0.92f);
        visor.SetFloat("_Metallic", 0.35f);
        EditorUtility.SetDirty(visor);

        Material eyeGlow = CreateOrLoad("Assets/Materials/Player/PlayerEyeGlow.mat", "Universal Render Pipeline/Unlit");
        eyeGlow.SetColor("_BaseColor", new Color(0.3f, 0.95f, 1f, 1f) * 1.5f);
        EditorUtility.SetDirty(eyeGlow);

        Shader hologram = Shader.Find("TimeClone/CloneHologram");
        foreach (string path in new[] { "Assets/Materials/Clones/CloneMaterial_1.mat", "Assets/Materials/Clones/CloneMaterial_2.mat" })
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Color color = material.GetColor("_BaseColor");
            material.shader = hologram;
            material.shaderKeywords = new string[0];
            color.a = 0.4f;
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", Color.black);
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);
        }

        BuildPlayer(roundedBox, eyeMesh, headMesh, visor, eyeGlow);
        BuildClone(roundedBox, eyeMesh, headMesh);
        AssetDatabase.SaveAssets();
    }

    private static void BuildPlayer(Mesh roundedBox, Mesh eyeMesh, Mesh headMesh, Material visor, Material eyeGlow)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        Transform head = root.transform.Find("Character_Root/Head");
        head.GetComponent<MeshFilter>().sharedMesh = headMesh;

        BuildFace(root.transform.Find("Character_Root"), head, roundedBox, eyeMesh, visor, eyeGlow, eyeGlow);
        EnsureSquash(root);
        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void BuildClone(Mesh roundedBox, Mesh eyeMesh, Mesh headMesh)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ClonePrefab);
        Transform characterRoot = root.transform.Find("Character_Root");
        Transform head = characterRoot.Find("Head");
        head.GetComponent<MeshFilter>().sharedMesh = headMesh;

        // Materials here are placeholders: CloneController.Initialize assigns the slot's body and rim materials.
        Material body = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Clones/CloneMaterial_1.mat");
        Material rim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Clones/CloneRim_1.mat");
        List<MeshRenderer> glow = BuildFace(characterRoot, head, roundedBox, eyeMesh, body, rim, rim);

        // The hologram shader's fresnel replaces the separate rim shell.
        Transform rimShell = characterRoot.Find("Body_Rim");
        if (rimShell != null)
        {
            Object.DestroyImmediate(rimShell.gameObject);
        }

        var controller = root.GetComponent<CloneController>();
        var serialized = new SerializedObject(controller);
        SetArray(serialized.FindProperty("additionalBodyRenderers"), new Object[]
        {
            head.GetComponent<MeshRenderer>(),
            head.Find("Visor").GetComponent<MeshRenderer>()
        });
        SetArray(serialized.FindProperty("glowRenderers"), glow.ToArray());
        serialized.FindProperty("rimRenderer").objectReferenceValue = null;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        EnsureSquash(root);
        PrefabUtility.SaveAsPrefabAsset(root, ClonePrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    /// <summary>Visor plate, two eyes on it and the antenna tip, all parented to the head so they bob with it.</summary>
    private static List<MeshRenderer> BuildFace(Transform characterRoot, Transform head, Mesh roundedBox, Mesh eyeMesh, Material visorMaterial, Material eyeMaterial, Material tipMaterial)
    {
        var glow = new List<MeshRenderer>();
        Place(GetOrCreate(head, "Visor", roundedBox, visorMaterial), new Vector3(0f, 0.575f, 0.178f), new Vector3(0.35f, 0.2f, 0.05f));

        foreach (string side in new[] { "Eye_Left", "Eye_Right" })
        {
            Transform eye = characterRoot.Find(side);
            if (eye == null)
            {
                eye = head.Find(side);
            }

            if (eye == null)
            {
                eye = GetOrCreate(head, side, eyeMesh, eyeMaterial);
            }

            eye.SetParent(head, false);
            eye.GetComponent<MeshFilter>().sharedMesh = eyeMesh;
            var renderer = eye.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = eyeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            float x = side == "Eye_Left" ? -0.075f : 0.075f;
            Place(eye, new Vector3(x, 0.58f, 0.205f), new Vector3(0.085f, 0.06f, 0.02f));
            glow.Add(renderer);
        }

        Transform tip = GetOrCreate(head, "Antenna_Tip", eyeMesh, tipMaterial);
        Place(tip, new Vector3(0f, 0.875f, 0f), new Vector3(0.065f, 0.065f, 0.065f));
        tip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        glow.Add(tip.GetComponent<MeshRenderer>());
        return glow;
    }

    /// <summary>Positions a head child from Character_Root-space centre and size, undoing the head's scale.</summary>
    private static void Place(Transform child, Vector3 center, Vector3 size)
    {
        child.localPosition = Divide(center - HeadPosition, HeadScale);
        child.localRotation = Quaternion.identity;
        child.localScale = Divide(size, HeadScale);
    }

    private static Transform GetOrCreate(Transform parent, string name, Mesh mesh, Material material)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.gameObject.AddComponent<MeshFilter>();
            child.gameObject.AddComponent<MeshRenderer>();
        }

        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        child.GetComponent<MeshRenderer>().sharedMaterial = material;
        return child;
    }

    /// <summary>Rounded head box plus a thin antenna stem, in the head's (scaled) local space.</summary>
    private static Mesh BuildHeadWithAntenna(Mesh roundedBox)
    {
        var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Mesh cylinderMesh = cylinder.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cylinder);

        // Stem from y 0.72 to 0.85 (Character_Root units), radius 0.014; Unity's cylinder is 2 tall, 1 wide.
        Matrix4x4 toHead = Matrix4x4.Scale(Divide(Vector3.one, HeadScale));
        Matrix4x4 stem = toHead
            * Matrix4x4.Translate(new Vector3(0f, 0.785f, 0f) - HeadPosition)
            * Matrix4x4.Scale(new Vector3(0.028f, 0.065f, 0.028f));

        var combine = new[]
        {
            new CombineInstance { mesh = roundedBox, transform = Matrix4x4.identity },
            new CombineInstance { mesh = cylinderMesh, transform = stem }
        };

        var mesh = new Mesh { name = "PlayerHeadWithAntenna" };
        mesh.CombineMeshes(combine, true, true);
        mesh.RecalculateBounds();

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(HeadMeshPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, HeadMeshPath);
        return mesh;
    }

    private static void EnsureSquash(GameObject root)
    {
        var squash = root.GetComponent<ActorSquashStretch>();
        if (squash == null)
        {
            squash = root.AddComponent<ActorSquashStretch>();
        }

        var serialized = new SerializedObject(squash);
        serialized.FindProperty("visualRoot").objectReferenceValue = root.transform.Find("Character_Root");
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static Material CreateOrLoad(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find(shaderName)) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static Vector3 Divide(Vector3 a, Vector3 b)
    {
        return new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
    }
}
