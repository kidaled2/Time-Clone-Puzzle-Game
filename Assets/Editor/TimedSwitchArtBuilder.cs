using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the timed-switch art: a bevelled square base, a lathed round button, a tapered needle engraving, one
/// annular ring-segment mesh (rotated eight times), the notched lintel strip for the paired door, the shared
/// per-variant materials (cyan/magenta/amber segment lit/dim and button) and the prefab wiring. The prefab carries
/// the cyan materials so it reads correctly in edit mode; TimedSwitchVisual picks the variant at runtime.
/// Safe to re-run; it overwrites its own generated assets and keeps existing GUIDs and child objects.
/// </summary>
public static class TimedSwitchArtBuilder
{
    private const string MeshFolder = "Assets/Models/Mechanics";
    private const string RingMeshFolder = "Assets/Models/Mechanics/TimedSwitchRing";
    private const string MaterialFolder = "Assets/Materials/Mechanics";
    private const string PrefabPath = "Assets/Prefabs/Mechanics/TimedSwitch.prefab";
    private const string DarkFrameMaterialPath = "Assets/Materials/Mechanics/Mechanic_DarkFrame.mat";
    private const string LitShader = "Universal Render Pipeline/Lit";
    private const string UnlitShader = "Universal Render Pipeline/Unlit";

    // Switch layout (metres, local to the switch root; floor tiles top out at y = 0.05).
    private const float BaseSize = 0.88f;
    private const float BaseHeight = 0.06f;
    private const float RingInner = 0.335f;
    private const float RingOuter = 0.455f;
    private const float RingHeight = 0.04f;
    private const float SegmentArc = 36f;
    private const int SegmentCount = 8;
    private const float DrainedHeight = 0.35f;
    private const float ButtonRadius = 0.28f;
    private const float ButtonHeight = 0.1f;
    private const float ButtonBevel = 0.025f;
    private const float ButtonRestY = 0.06f;
    private const float PressDepth = 0.07f;
    private const float NeedleLength = 0.22f;

    // Lintel strip (door local space; the lintel top is at y = 0.5, the door spans x -1.1..1.1, depth 0.24).
    private const float StripLength = 1.6f;
    private const int StripNotches = 8;

    private static readonly Color NeedleColor = new Color(0.92f, 0.96f, 1f, 1f);
    private static readonly string[] VariantNames = { "Cyan", "Magenta", "Amber" };

    [MenuItem("Temporal Echo/Art/Build Timed Switch Art")]
    public static void Build()
    {
        EnsureFolder(MeshFolder);
        EnsureFolder(MaterialFolder);

        Mesh baseMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("TimedSwitchBase", new Vector3(BaseSize, BaseHeight, BaseSize), 0.02f, Vector3.one),
            MeshFolder + "/TimedSwitchBase.asset");
        EnsureFolder(RingMeshFolder);
        var ringLit = new Mesh[SegmentCount + 1];
        var ringDrained = new Mesh[SegmentCount + 1];
        for (int k = 1; k <= SegmentCount; k++)
        {
            ringLit[k] = SaveMesh(BuildRing("TimedRingLit_" + k, SegmentCount - k, SegmentCount - 1, 1f), RingMeshFolder + "/TimedRingLit_" + k + ".asset");
        }

        for (int k = 0; k < SegmentCount; k++)
        {
            ringDrained[k] = SaveMesh(BuildRing("TimedRingDrained_" + k, 0, SegmentCount - 1 - k, DrainedHeight), RingMeshFolder + "/TimedRingDrained_" + k + ".asset");
        }

        Mesh ringIdle = SaveMesh(BuildRing("TimedRingIdle", 0, SegmentCount - 1, 1f), RingMeshFolder + "/TimedRingIdle.asset");
        Mesh buttonMesh = SaveMesh(BuildButton("TimedSwitchButton"), MeshFolder + "/TimedSwitchButton.asset");
        Mesh needleMesh = SaveMesh(BuildNeedle("TimedSwitchNeedle"), MeshFolder + "/TimedSwitchNeedle.asset");
        Mesh housingMesh = SaveMesh(BuildStripHousing("TimedStripHousing"), MeshFolder + "/TimedStripHousing.asset");
        Mesh fillMesh = SaveMesh(BuildStripFill("TimedStripFill"), MeshFolder + "/TimedStripFill.asset");

        var lit = new Material[3];
        var dim = new Material[3];
        var buttons = new Material[3];
        for (int v = 0; v < 3; v++)
        {
            var variant = (MechanicColorVariant)v;
            lit[v] = CreateOrLoad(MaterialFolder + "/Mat_TimedSwitch_SegmentLit_" + VariantNames[v] + ".mat", UnlitShader);
            lit[v].SetColor("_BaseColor", TimedSwitchVisual.GetSegmentLitColor(variant));
            EditorUtility.SetDirty(lit[v]);

            dim[v] = CreateOrLoad(MaterialFolder + "/Mat_TimedSwitch_SegmentDim_" + VariantNames[v] + ".mat", LitShader);
            dim[v].SetColor("_BaseColor", TimedSwitchVisual.GetSegmentDimColor(variant));
            dim[v].SetFloat("_Smoothness", 0.55f);
            dim[v].SetFloat("_Metallic", 0.1f);
            EditorUtility.SetDirty(dim[v]);

            buttons[v] = CreateOrLoad(MaterialFolder + "/Mat_TimedSwitch_Button_" + VariantNames[v] + ".mat", LitShader);
            buttons[v].SetColor("_BaseColor", TimedSwitchVisual.GetButtonColor(variant));
            buttons[v].SetColor("_EmissionColor", TimedSwitchVisual.GetButtonEmission(variant));
            buttons[v].EnableKeyword("_EMISSION");
            buttons[v].globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            buttons[v].SetFloat("_Smoothness", 0.6f);
            EditorUtility.SetDirty(buttons[v]);
        }

        Material needle = CreateOrLoad(MaterialFolder + "/Mat_TimedSwitch_Needle.mat", UnlitShader);
        needle.SetColor("_BaseColor", NeedleColor);
        EditorUtility.SetDirty(needle);

        Material frame = AssetDatabase.LoadAssetAtPath<Material>(DarkFrameMaterialPath);

        WirePrefab(baseMesh, ringLit, ringDrained, ringIdle, buttonMesh, needleMesh, housingMesh, fillMesh, lit, dim, buttons, needle, frame);
        AssetDatabase.SaveAssets();
    }

    private static void WirePrefab(Mesh baseMesh, Mesh[] ringLit, Mesh[] ringDrained, Mesh ringIdle, Mesh buttonMesh, Mesh needleMesh, Mesh housingMesh, Mesh fillMesh,
        Material[] lit, Material[] dim, Material[] buttons, Material needleMaterial, Material frame)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform baseTransform = Child(root.transform, "Switch_Base");
            Transform dial = Child(root.transform, "Dial");
            Transform ring = Child(dial, "Ring");
            Transform button = Child(dial, "Button");
            Transform cap = Child(button, "Button_Cap");
            Transform needle = Child(button, "Needle");
            Transform needleMeshTransform = Child(needle, "Needle_Mesh");

            Renderer baseRenderer = Setup(baseTransform, new Vector3(0f, BaseHeight * 0.5f, 0f), baseMesh, frame, false);
            dial.localPosition = Vector3.zero;
            dial.localRotation = Quaternion.identity;
            dial.localScale = Vector3.one;

            ring.localPosition = new Vector3(0f, BaseHeight, 0f);
            ring.localRotation = Quaternion.identity;
            ring.localScale = Vector3.one;
            // The placeholder used one renderer per segment; two mesh-swapped renderers cost far fewer batches.
            for (int i = ring.childCount - 1; i >= 0; i--)
            {
                Transform old = ring.GetChild(i);
                if (old.name.StartsWith("Ring_Segment_"))
                {
                    Object.DestroyImmediate(old.gameObject);
                }
            }

            Renderer ringDim = Setup(Child(ring, "Ring_Dim"), Vector3.zero, ringIdle, dim[0], false);
            Renderer ringLitRenderer = Setup(Child(ring, "Ring_Lit"), Vector3.zero, ringLit[SegmentCount], lit[0], false);
            ringLitRenderer.enabled = false;

            button.localPosition = new Vector3(0f, ButtonRestY, 0f);
            button.localRotation = Quaternion.identity;
            button.localScale = Vector3.one;
            Renderer buttonRenderer = Setup(cap, Vector3.zero, buttonMesh, buttons[0], false);

            needle.localPosition = new Vector3(0f, ButtonHeight + 0.002f, 0f);
            needle.localRotation = Quaternion.identity;
            needle.localScale = Vector3.one;
            Setup(needleMeshTransform, Vector3.zero, needleMesh, needleMaterial, false);

            var visual = root.GetComponent<TimedSwitchVisual>();
            var serialized = new SerializedObject(visual);
            serialized.FindProperty("button").objectReferenceValue = button;
            serialized.FindProperty("needle").objectReferenceValue = needle;
            serialized.FindProperty("ring").objectReferenceValue = ring;
            serialized.FindProperty("ringLitRenderer").objectReferenceValue = ringLitRenderer;
            serialized.FindProperty("ringDimRenderer").objectReferenceValue = ringDim;
            SetArray(serialized.FindProperty("ringLitMeshes"), ringLit);
            SetArray(serialized.FindProperty("ringDrainedMeshes"), ringDrained);
            serialized.FindProperty("ringIdleMesh").objectReferenceValue = ringIdle;
            serialized.FindProperty("buttonRenderer").objectReferenceValue = buttonRenderer;
            serialized.FindProperty("baseRenderer").objectReferenceValue = baseRenderer;
            SetArray(serialized.FindProperty("segmentLitMaterials"), lit);
            SetArray(serialized.FindProperty("segmentDimMaterials"), dim);
            SetArray(serialized.FindProperty("buttonMaterials"), buttons);
            serialized.FindProperty("stripHousingMesh").objectReferenceValue = housingMesh;
            serialized.FindProperty("stripFillMesh").objectReferenceValue = fillMesh;
            serialized.FindProperty("stripHousingMaterial").objectReferenceValue = frame;
            serialized.FindProperty("stripLocalPosition").vector3Value = new Vector3(0f, 0.5f, 0f);
            serialized.FindProperty("stripFillStartX").floatValue = -StripLength * 0.5f;
            serialized.FindProperty("pressDepth").floatValue = PressDepth;
            serialized.ApplyModifiedPropertiesWithoutUndo();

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

    private static Renderer Setup(Transform target, Vector3 position, Mesh mesh, Material material, bool shadows)
    {
        target.localPosition = position;
        target.localRotation = Quaternion.identity;
        target.localScale = Vector3.one;
        target.gameObject.layer = 0;

        Collider collider = target.GetComponent<Collider>();
        if (collider != null)
        {
            Object.DestroyImmediate(collider, true);
        }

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
        meshRenderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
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

    // ---------- Meshes ----------

    /// <summary>
    /// Ring segments <paramref name="first"/>..<paramref name="last"/> (clockwise from twelve) merged into one mesh,
    /// at <paramref name="heightScale"/> of the full segment height. Null when the range is empty.
    /// </summary>
    private static Mesh BuildRing(string name, int first, int last, float heightScale)
    {
        var builder = new MeshBuilder();
        for (int i = first; i <= last; i++)
        {
            AddSegment(builder, i * 360f / SegmentCount, RingHeight * heightScale);
        }

        return builder.ToMesh(name);
    }

    /// <summary>
    /// One ring segment: an extruded annular sector centred on <paramref name="centreAngle"/> (0 = twelve o'clock,
    /// +z; positive is clockwise seen from above), base at y = 0. Hard-edged (separate vertices per face).
    /// </summary>
    private static void AddSegment(MeshBuilder builder, float centreAngle, float height)
    {
        const int steps = 8;
        float half = SegmentArc * 0.5f;
        var inner = new Vector3[steps + 1];
        var outer = new Vector3[steps + 1];
        for (int s = 0; s <= steps; s++)
        {
            float a = (centreAngle + Mathf.Lerp(-half, half, s / (float)steps)) * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            inner[s] = direction * RingInner;
            outer[s] = direction * RingOuter;
        }

        Vector3 up = Vector3.up * height;
        for (int s = 0; s < steps; s++)
        {
            // Top.
            builder.Quad(inner[s] + up, outer[s] + up, outer[s + 1] + up, inner[s + 1] + up, Vector3.up);

            // Outer wall (faces outward).
            builder.Quad(outer[s], outer[s + 1], outer[s + 1] + up, outer[s] + up, outer[s] + outer[s + 1]);

            // Inner wall (faces the button).
            builder.Quad(inner[s + 1], inner[s], inner[s] + up, inner[s + 1] + up, -(inner[s] + inner[s + 1]));
        }

        // End caps.
        builder.Quad(inner[0], outer[0], outer[0] + up, inner[0] + up, inner[0] - inner[1]);
        builder.Quad(outer[steps], inner[steps], inner[steps] + up, outer[steps] + up, inner[steps] - inner[steps - 1]);
    }

    /// <summary>Lathed round button with a chamfered top edge, base at y = 0.</summary>
    private static Mesh BuildButton(string name)
    {
        var builder = new MeshBuilder();
        const int sides = 40;
        float topRadius = ButtonRadius - ButtonBevel;
        float sideTop = ButtonHeight - ButtonBevel;
        for (int s = 0; s < sides; s++)
        {
            float a0 = s / (float)sides * Mathf.PI * 2f;
            float a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
            var d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
            var d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));

            // Top cap (fan triangle), chamfer band, side wall.
            builder.Triangle(new Vector3(0f, ButtonHeight, 0f), d0 * topRadius + Vector3.up * ButtonHeight, d1 * topRadius + Vector3.up * ButtonHeight, Vector3.up);
            builder.Quad(d0 * ButtonRadius + Vector3.up * sideTop, d1 * ButtonRadius + Vector3.up * sideTop,
                d1 * topRadius + Vector3.up * ButtonHeight, d0 * topRadius + Vector3.up * ButtonHeight, d0 + d1 + Vector3.up * 2f);
            builder.Quad(d0 * ButtonRadius, d1 * ButtonRadius, d1 * ButtonRadius + Vector3.up * sideTop, d0 * ButtonRadius + Vector3.up * sideTop, d0 + d1);
        }

        return builder.ToMesh(name);
    }

    /// <summary>Flat tapered needle pointing to +z (twelve) with a round hub, a thin slab on top of the button.</summary>
    private static Mesh BuildNeedle(string name)
    {
        var builder = new MeshBuilder();
        const float thickness = 0.012f;
        Vector3 t = Vector3.up * thickness;
        var outline = new[]
        {
            new Vector3(-0.032f, 0f, 0f),
            new Vector3(-0.014f, 0f, NeedleLength - 0.04f),
            new Vector3(0f, 0f, NeedleLength),
            new Vector3(0.014f, 0f, NeedleLength - 0.04f),
            new Vector3(0.032f, 0f, 0f)
        };

        // Blade top (fan from the base centre) and side walls.
        var centre = new Vector3(0f, 0f, 0f);
        for (int i = 0; i < outline.Length - 1; i++)
        {
            builder.Triangle(centre + t, outline[i] + t, outline[i + 1] + t, Vector3.up);
            builder.Quad(outline[i + 1], outline[i], outline[i] + t, outline[i + 1] + t, OutwardEdge(outline[i], outline[i + 1]));
        }

        // Hub disc.
        const int sides = 16;
        const float hub = 0.05f;
        for (int s = 0; s < sides; s++)
        {
            float a0 = s / (float)sides * Mathf.PI * 2f;
            float a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
            var p0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * hub;
            var p1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1)) * hub;
            builder.Triangle(t * 1.05f, p0 + t * 1.05f, p1 + t * 1.05f, Vector3.up);
            builder.Quad(p0, p1, p1 + t * 1.05f, p0 + t * 1.05f, p0 + p1);
        }

        return builder.ToMesh(name);
    }

    /// <summary>
    /// Lintel strip housing: a low dark tray with raised end caps and seven divider ticks, so the strip reads as
    /// eight notches even when empty (this shape marks a timed door). Origin on the lintel top centre.
    /// </summary>
    private static Mesh BuildStripHousing(string name)
    {
        var parts = new List<CombineInstance>();
        AddBox(parts, new Vector3(0f, 0.015f, 0f), new Vector3(StripLength + 0.12f, 0.03f, 0.2f), 0.01f);
        float notch = StripLength / StripNotches;
        for (int k = 0; k <= StripNotches; k++)
        {
            bool end = k == 0 || k == StripNotches;
            float x = -StripLength * 0.5f + k * notch;
            var size = end ? new Vector3(0.05f, 0.05f, 0.2f) : new Vector3(0.03f, 0.04f, 0.17f);
            AddBox(parts, new Vector3(x, 0.03f + size.y * 0.5f, 0f), size, 0.006f);
        }

        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        foreach (CombineInstance part in parts)
        {
            Object.DestroyImmediate(part.mesh);
        }

        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Fill bar spanning x 0..StripLength (pivot at its start), sitting in the tray under the divider tops.</summary>
    private static Mesh BuildStripFill(string name)
    {
        var parts = new List<CombineInstance>();
        AddBox(parts, new Vector3(StripLength * 0.5f, 0.03f + 0.0125f, 0f), new Vector3(StripLength, 0.025f, 0.13f), 0.006f);
        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        Object.DestroyImmediate(parts[0].mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Outward side of an outline edge of the needle (the blade is convex around (0, 0, 0.08)).</summary>
    private static Vector3 OutwardEdge(Vector3 a, Vector3 b)
    {
        return (a + b) * 0.5f - new Vector3(0f, 0f, 0.08f);
    }

    private static void AddBox(List<CombineInstance> parts, Vector3 centre, Vector3 size, float bevel)
    {
        Mesh box = EnvironmentArtBuilder.BuildBevelBox("Part", size, bevel, Vector3.one);
        parts.Add(new CombineInstance { mesh = box, transform = Matrix4x4.Translate(centre) });
    }

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        /// <summary>Planar quad a-b-c-d (in order around its edge), oriented to face <paramref name="outward"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, outward) < 0f)
            {
                Vector3 swap = b;
                b = d;
                d = swap;
                normal = -normal;
            }

            normal = normal.normalized;
            int index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int i = 0; i < 4; i++)
            {
                normals.Add(normal);
            }

            // Unity's front face is the one whose Cross(b - a, c - a) points at the viewer.
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
            triangles.Add(index);
            triangles.Add(index + 2);
            triangles.Add(index + 3);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, outward) < 0f)
            {
                Vector3 swap = b;
                b = c;
                c = swap;
                normal = -normal;
            }

            normal = normal.normalized;
            int index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (int i = 0; i < 3; i++)
            {
                normals.Add(normal);
            }

            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // ---------- Helpers ----------

    private static Material CreateOrLoad(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find(shaderName)) { name = Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        if (mesh == null)
        {
            return null;
        }

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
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
