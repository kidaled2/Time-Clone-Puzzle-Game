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
    private const string CloneBodyMeshPath = "Assets/Models/Player/CloneBodyWithArms.asset";
    private const string CloneMeshPath = "Assets/Models/Player/CloneHologramMerged.asset";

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
        for (int slot = 1; slot <= 2; slot++)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Clones/CloneMaterial_{slot}.mat");
            var rim = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Clones/CloneRim_{slot}.mat");
            Color color = material.GetColor("_BaseColor");
            material.shader = hologram;
            material.shaderKeywords = new string[0];
            color.a = 0.4f;
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", Color.black);
            // Eyes and antenna tip are part of the merged clone mesh and glow in the slot's rim colour:
            // the old transparent Lit rim look, alpha * (lit base + emission).
            Color rimBase = rim.GetColor("_BaseColor");
            Color rimGlow = rim.GetColor("_EmissionColor") + rimBase * 0.8f;
            rimGlow.a = 1f;
            material.SetColor("_GlowColor", rimGlow);
            material.SetFloat("_GlowAlpha", rimBase.a);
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

    /// <summary>
    /// The clone is one merged mesh on Character_Root/Body (hologram shell, glowing eyes and antenna tip, the
    /// chest indicator and its halo), drawn by CloneHologram in two draws. Separate parts cost ~12 batches
    /// per clone; see Logs/VisualPass/T3.
    /// </summary>
    private static void BuildClone(Mesh roundedBox, Mesh eyeMesh, Mesh headMesh)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ClonePrefab);
        Transform characterRoot = root.transform.Find("Character_Root");

        foreach (string part in new[] { "Head", "Body_Rim", "Eye_Left", "Eye_Right", "FaceDirection", "IndicatorSocket", "IndicatorHalo" })
        {
            Transform child = characterRoot.Find(part);
            if (child != null)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        // The material here is a placeholder: CloneController.Initialize assigns the slot's body material.
        Material body = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Clones/CloneMaterial_1.mat");
        Transform bodyTransform = characterRoot.Find("Body");
        bodyTransform.localPosition = Vector3.zero;
        bodyTransform.localRotation = Quaternion.identity;
        bodyTransform.localScale = Vector3.one;
        bodyTransform.GetComponent<MeshFilter>().sharedMesh = BuildCloneMesh(roundedBox, eyeMesh, headMesh);
        var bodyRenderer = bodyTransform.GetComponent<MeshRenderer>();
        bodyRenderer.sharedMaterial = body;
        bodyRenderer.receiveShadows = false;
        bodyRenderer.lightProbeUsage = LightProbeUsage.Off;
        bodyRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        var controller = root.GetComponent<CloneController>();
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("visualRenderer").objectReferenceValue = bodyRenderer;
        SetArray(serialized.FindProperty("additionalBodyRenderers"), new Object[0]);
        SetArray(serialized.FindProperty("glowRenderers"), new Object[0]);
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

    private enum ClonePart { Hologram = 0, Glow = 1, Solid = 2, Halo = 3 }

    /// <summary>Bakes every clone part into Character_Root space with its CloneHologram shading mode.</summary>
    private static Mesh BuildCloneMesh(Mesh roundedBox, Mesh eyeMesh, Mesh headMesh)
    {
        Mesh bodyMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CloneBodyMeshPath);
        Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        Material arrow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Player/FaceDirectionEmissive.mat");
        Material socket = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Player/PlayerEyes.mat");
        Material halo = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Player/PlayerIndicatorHalo.mat");
        Color haloTint = halo.GetColor("_Tint");

        var builder = new CloneMeshBuilder();
        builder.Add(bodyMesh, new Vector3(0f, 0.15f, 0f), new Vector3(0.55f, 0.5f, 0.4f), ClonePart.Hologram);
        builder.Add(headMesh, HeadPosition, HeadScale, ClonePart.Hologram);
        builder.Add(roundedBox, new Vector3(0f, 0.575f, 0.178f), new Vector3(0.35f, 0.2f, 0.05f), ClonePart.Hologram);
        builder.Add(eyeMesh, new Vector3(-0.075f, 0.58f, 0.205f), new Vector3(0.085f, 0.06f, 0.02f), ClonePart.Glow);
        builder.Add(eyeMesh, new Vector3(0.075f, 0.58f, 0.205f), new Vector3(0.085f, 0.06f, 0.02f), ClonePart.Glow);
        builder.Add(eyeMesh, new Vector3(0f, 0.875f, 0f), new Vector3(0.065f, 0.065f, 0.065f), ClonePart.Glow);
        // Chest indicator, same layout and materials as the player's.
        builder.Add(roundedBox, new Vector3(0f, 0.15f, 0.232f), new Vector3(0.225f, 0.13f, 0.08f), ClonePart.Solid,
            socket.GetColor("_BaseColor").linear, Color.black);
        builder.Add(roundedBox, new Vector3(0f, 0.15f, 0.274f), new Vector3(0.17f, 0.075f, 0.045f), ClonePart.Solid,
            arrow.GetColor("_BaseColor").linear, arrow.GetColor("_EmissionColor").linear);
        builder.Add(quad, new Vector3(0f, 0.15f, 0.3f), new Vector3(0.37f, 0.25f, 1f), ClonePart.Halo,
            haloTint.linear, Color.black, haloTint.a, true);

        Mesh mesh = builder.ToMesh("CloneHologramMerged");
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(CloneMeshPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, CloneMeshPath);
        return mesh;
    }

    private sealed class CloneMeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Vector2> partData = new List<Vector2>();
        private readonly List<Vector3> emission = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        public void Add(Mesh source, Vector3 center, Vector3 size, ClonePart part)
        {
            Add(source, center, size, part, Color.white, Color.black, 1f, false);
        }

        public void Add(Mesh source, Vector3 center, Vector3 size, ClonePart part, Color albedo, Color emissive,
            float strength = 1f, bool doubleSided = false)
        {
            Matrix4x4 matrix = Matrix4x4.TRS(center, Quaternion.identity, size);
            Matrix4x4 normalMatrix = matrix.inverse.transpose;
            int offset = vertices.Count;
            Vector3[] sourceVertices = source.vertices;
            Vector3[] sourceNormals = source.normals;
            Vector2[] sourceUvs = source.uv;

            for (int i = 0; i < sourceVertices.Length; i++)
            {
                vertices.Add(matrix.MultiplyPoint3x4(sourceVertices[i]));
                normals.Add(normalMatrix.MultiplyVector(sourceNormals[i]).normalized);
                colors.Add(albedo);
                uvs.Add(sourceUvs.Length == sourceVertices.Length ? sourceUvs[i] : Vector2.zero);
                partData.Add(new Vector2((float)part, strength));
                emission.Add(new Vector3(emissive.r, emissive.g, emissive.b));
            }

            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] indices = source.GetTriangles(sub);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    triangles.Add(offset + indices[i]);
                    triangles.Add(offset + indices[i + 1]);
                    triangles.Add(offset + indices[i + 2]);
                    if (doubleSided)
                    {
                        triangles.Add(offset + indices[i]);
                        triangles.Add(offset + indices[i + 2]);
                        triangles.Add(offset + indices[i + 1]);
                    }
                }
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, partData);
            mesh.SetUVs(2, emission);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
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
