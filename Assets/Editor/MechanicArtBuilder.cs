using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the release art for doors, pressure plates and the exit portal: meshes, glow textures,
/// materials and the prefab wiring. Safe to re-run; it overwrites its own generated assets.
/// </summary>
public static class MechanicArtBuilder
{
    private const string MeshFolder = "Assets/Models/Mechanics";
    private const string TextureFolder = "Assets/Textures/Mechanics";
    private const string MaterialFolder = "Assets/Materials/Mechanics";
    private const string DoorPrefab = "Assets/Prefabs/Mechanics/SlidingDoor.prefab";
    private const string PlatePrefab = "Assets/Prefabs/Mechanics/PressurePlate.prefab";
    private const string ExitPrefab = "Assets/Prefabs/Core/LevelExit.prefab";

    private static readonly Color ExitGreen = new Color(0f, 1f, 0.4f, 1f);

    [MenuItem("Temporal Echo/Art/Build Mechanic Art")]
    public static void BuildAll()
    {
        EnsureFolder(MeshFolder);
        EnsureFolder(TextureFolder);
        EnsureFolder(MaterialFolder);

        Texture2D doorPanel = WriteTexture("Door_Panel", 256, 256, DoorPanelPixel, true, TextureWrapMode.Repeat);
        Texture2D radial = WriteTexture("Glow_Radial", 128, 128, RadialPixel, false, TextureWrapMode.Clamp);
        Texture2D vertical = WriteTexture("Glow_Vertical", 32, 256, VerticalPixel, false, TextureWrapMode.Clamp);
        Texture2D square = WriteTexture("Glow_Square", 128, 128, SquarePixel, false, TextureWrapMode.Clamp);

        BuildDoor(doorPanel);
        BuildPlate(square);
        BuildExit(radial, vertical);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Rebuilds only the exit portal from the glow textures already on disk (doors and plates untouched).</summary>
    [MenuItem("Temporal Echo/Art/Build Exit Portal Art")]
    public static void BuildExitOnly()
    {
        var radial = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/Glow_Radial.png");
        var vertical = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/Glow_Vertical.png");
        if (radial == null || vertical == null)
        {
            Debug.LogError("Build Exit Portal Art: run Build Mechanic Art once to create the glow textures.");
            return;
        }

        BuildExit(radial, vertical);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Rebuilds only the door meshes and prefab from the panel texture already on disk.</summary>
    [MenuItem("Temporal Echo/Art/Build Door Art")]
    public static void BuildDoorOnly()
    {
        var panel = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/Door_Panel.png");
        if (panel == null)
        {
            Debug.LogError("Build Door Art: run Build Mechanic Art once to create the panel texture.");
            return;
        }

        BuildDoor(panel);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// One-cell door (local x and z within +-0.49). The base is at y = -0.5; the ground tiles top out 0.05 above it. Everything above the floor sits under "Barrier",
    /// whose pivot is on the floor: SlidingDoor sinks it to open. Only flush accent lines stay on the floor.
    /// </summary>
    private static void BuildDoor(Texture2D panelTexture)
    {
        // Barrier parts, y measured from the floor.
        Mesh posts = CombineBevelBoxes("DoorFrameBevel", new List<(Vector3 position, Vector3 size)>
        {
            (new Vector3(-0.435f, 0.41f, 0f), new Vector3(0.1f, 0.82f, 0.24f)),
            (new Vector3(0.435f, 0.41f, 0f), new Vector3(0.1f, 0.82f, 0.24f)),
            (new Vector3(0f, 0.05f, 0f), new Vector3(0.78f, 0.1f, 0.2f)),
            (new Vector3(0f, 0.785f, 0f), new Vector3(0.78f, 0.07f, 0.2f))
        }, 0.02f);
        Mesh panel = CombineBevelBoxes("DoorPanelBevel", new List<(Vector3 position, Vector3 size)>
        {
            (new Vector3(-0.194f, 0.425f, 0f), new Vector3(0.376f, 0.65f, 0.12f)),
            (new Vector3(0.194f, 0.425f, 0f), new Vector3(0.376f, 0.65f, 0.12f))
        }, 0.02f);
        Mesh trim = CombineBevelBoxes("SlidingDoorAccent", new List<(Vector3 position, Vector3 size)>
        {
            (new Vector3(0f, 0.84f, 0f), new Vector3(0.96f, 0.04f, 0.1f)),
            (new Vector3(-0.435f, 0.435f, 0f), new Vector3(0.05f, 0.71f, 0.26f)),
            (new Vector3(0.435f, 0.435f, 0f), new Vector3(0.05f, 0.71f, 0.26f)),
            (new Vector3(0f, 0.77f, 0f), new Vector3(0.82f, 0.045f, 0.22f)),
            (new Vector3(0f, 0.1f, 0f), new Vector3(0.82f, 0.045f, 0.22f))
        }, 0.008f);
        Mesh threshold = CombineBevelBoxes("DoorThreshold", new List<(Vector3 position, Vector3 size)>
        {
            (new Vector3(0f, 0.042f, -0.17f), new Vector3(0.94f, 0.084f, 0.035f)),
            (new Vector3(0f, 0.042f, 0.17f), new Vector3(0.94f, 0.084f, 0.035f))
        }, 0.004f);
        posts = SaveMesh(posts, MeshFolder + "/DoorFrameBevel.asset");
        panel = SaveMesh(panel, MeshFolder + "/DoorPanelBevel.asset");
        trim = SaveMesh(trim, MeshFolder + "/SlidingDoorAccent.asset");
        threshold = SaveMesh(threshold, MeshFolder + "/DoorThreshold.asset");

        Material panelMaterial = CreateOrLoad(MaterialFolder + "/Mechanic_DoorPanel.mat", AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mechanic_Panel.mat"));
        panelMaterial.SetTexture("_BaseMap", panelTexture);
        panelMaterial.SetTexture("_EmissionMap", panelTexture);
        panelMaterial.SetColor("_EmissionColor", Color.black);
        panelMaterial.EnableKeyword("_EMISSION");
        panelMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        panelMaterial.SetFloat("_Smoothness", 0.55f);
        EditorUtility.SetDirty(panelMaterial);

        EnableEmission(AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mechanic_Accent.mat"));

        GameObject root = PrefabUtility.LoadPrefabContents(DoorPrefab);
        Material frameMaterial = FindPartMaterial(root, "Frame_Merged", "Frame_Posts");
        Material accentMaterial = FindPartMaterial(root, "Accent_Merged", "Accent_Trim");
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        }

        Transform barrier = new GameObject("Barrier").transform;
        barrier.SetParent(root.transform, false);
        barrier.localPosition = new Vector3(0f, -0.5f, 0f);
        MeshRenderer panelRenderer = CreateDoorPart(barrier, "Door_Panel", panel, panelMaterial, true);
        MeshRenderer frameRenderer = CreateDoorPart(barrier, "Frame_Posts", posts, frameMaterial, true);
        MeshRenderer trimRenderer = CreateDoorPart(barrier, "Accent_Trim", trim, accentMaterial, false);
        MeshRenderer thresholdRenderer = CreateDoorPart(root.transform, "Accent_Threshold", threshold, accentMaterial, false);
        thresholdRenderer.transform.localPosition = new Vector3(0f, -0.5f, 0f);

        var serialized = new SerializedObject(root.GetComponent<SlidingDoor>());
        serialized.FindProperty("barrier").objectReferenceValue = barrier;
        serialized.FindProperty("barrierHeight").floatValue = 0.86f;
        serialized.FindProperty("openHeightScale").floatValue = 0.1f;
        SetRenderers(serialized.FindProperty("panelRenderers"), panelRenderer);
        SetRenderers(serialized.FindProperty("accentRenderers"), trimRenderer, thresholdRenderer);
        SetRenderers(serialized.FindProperty("frameRenderers"), frameRenderer);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, DoorPrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static Material FindPartMaterial(GameObject root, params string[] names)
    {
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (System.Array.IndexOf(names, renderer.name) >= 0)
            {
                return renderer.sharedMaterial;
            }
        }

        throw new System.InvalidOperationException("Door prefab has no part named " + string.Join(" or ", names));
    }

    private static MeshRenderer CreateDoorPart(Transform parent, string name, Mesh mesh, Material material, bool castShadows)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return renderer;
    }

    private static void SetRenderers(SerializedProperty array, params MeshRenderer[] renderers)
    {
        array.arraySize = renderers.Length;
        for (int i = 0; i < renderers.Length; i++)
        {
            array.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }
    }

    private static void BuildPlate(Texture2D glowTexture)
    {
        Mesh baseMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("PlateBaseBevel", new Vector3(0.9f, 0.1f, 0.9f), 0.03f, new Vector3(0.9f, 0.1f, 0.9f)), MeshFolder + "/PlateBaseBevel.asset");
        Mesh surfaceMesh = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("PlateSurfaceBevel", new Vector3(0.648f, 0.018f, 0.648f), 0.008f, new Vector3(0.648f, 0.018f, 0.648f)), MeshFolder + "/PlateSurfaceBevel.asset");
        Mesh quad = SaveMesh(BuildHorizontalQuad("GlowQuad"), MeshFolder + "/GlowQuad.asset");
        EnableEmission(AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mechanic_Panel.mat"));
        Material glow = CreateAdditive(MaterialFolder + "/Mechanic_PlateGlow.mat", glowTexture, Color.white);

        GameObject root = PrefabUtility.LoadPrefabContents(PlatePrefab);
        root.GetComponent<MeshFilter>().sharedMesh = baseMesh;
        root.transform.Find("Plate_Surface").GetComponent<MeshFilter>().sharedMesh = surfaceMesh;

        Transform glowTransform = root.transform.Find("Plate_Glow");
        if (glowTransform == null)
        {
            glowTransform = new GameObject("Plate_Glow").transform;
            glowTransform.SetParent(root.transform, false);
            glowTransform.gameObject.AddComponent<MeshFilter>();
            glowTransform.gameObject.AddComponent<MeshRenderer>();
        }

        // Root is scaled (0.9, 0.1, 0.9): this places a 1.3-unit glow just above the plate surface.
        glowTransform.localPosition = new Vector3(0f, 0.8f, 0f);
        glowTransform.localScale = new Vector3(1.45f, 1f, 1.45f);
        glowTransform.GetComponent<MeshFilter>().sharedMesh = quad;
        var glowRenderer = glowTransform.GetComponent<MeshRenderer>();
        glowRenderer.sharedMaterial = glow;
        glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        glowRenderer.receiveShadows = false;
        glowRenderer.enabled = false;

        PrefabUtility.SaveAsPrefabAsset(root, PlatePrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void BuildExit(Texture2D radial, Texture2D vertical)
    {
        Mesh pad = SaveMesh(EnvironmentArtBuilder.BuildBevelBox("ExitPadBevel", new Vector3(0.9f, 0.12f, 0.9f), 0.03f, new Vector3(0.9f, 0.12f, 0.9f)), MeshFolder + "/ExitPadBevel.asset");
        Mesh ring = SaveMesh(BuildRing("PortalRing", 0.3f, 0.38f, 0.035f, 48), MeshFolder + "/PortalRing.asset");
        Mesh halo = SaveMesh(BuildRing("PortalHalo", 0.24f, 0.27f, 0.02f, 48), MeshFolder + "/PortalHalo.asset");
        Mesh beam = SaveMesh(BuildTube("PortalBeam", 0.5f, 1f, 24), MeshFolder + "/PortalBeam.asset");
        Mesh quad = SaveMesh(BuildHorizontalQuad("GlowQuad"), MeshFolder + "/GlowQuad.asset");

        Material padMaterial = CreateOrLoad(MaterialFolder + "/Exit_Pad.mat", AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mechanic_DarkFrame.mat"));
        padMaterial.SetColor("_BaseColor", new Color(0.04f, 0.07f, 0.07f, 1f));
        padMaterial.SetColor("_Color", new Color(0.04f, 0.07f, 0.07f, 1f));
        EditorUtility.SetDirty(padMaterial);

        Material ringMaterial = CreateOrLoad(MaterialFolder + "/Exit_Ring.mat", null, "Universal Render Pipeline/Unlit");
        ringMaterial.SetColor("_BaseColor", ExitGreen * 2.2f);
        EditorUtility.SetDirty(ringMaterial);
        Material coreMaterial = CreateAdditive(MaterialFolder + "/Exit_Core.mat", radial, new Color(0f, 1f, 0.45f, 0.9f));
        Material beamMaterial = CreateAdditive(MaterialFolder + "/Exit_Beam.mat", vertical, new Color(0f, 1f, 0.45f, 0.3f));
        Material moteMaterial = CreateAdditive(MaterialFolder + "/Exit_Motes.mat", radial, Color.white);

        GameObject root = PrefabUtility.LoadPrefabContents(ExitPrefab);
        Transform tile = root.transform.Find("ExitTile");
        tile.GetComponent<MeshFilter>().sharedMesh = pad;
        tile.GetComponent<MeshRenderer>().sharedMaterial = padMaterial;

        Transform label = root.transform.Find("ExitLabel");
        if (label != null)
        {
            Object.DestroyImmediate(label.gameObject);
        }

        Transform column = root.transform.Find("LightColumn");
        column.localPosition = new Vector3(0f, 0.06f, 0f);
        column.localScale = new Vector3(0.62f, 2.6f, 0.62f);
        column.GetComponent<MeshFilter>().sharedMesh = beam;
        var columnRenderer = column.GetComponent<MeshRenderer>();
        columnRenderer.sharedMaterial = beamMaterial;
        columnRenderer.shadowCastingMode = ShadowCastingMode.Off;
        columnRenderer.receiveShadows = false;

        ConfigureChild(root.transform, "PortalRing", new Vector3(0f, 0.065f, 0f), Vector3.one, ring, ringMaterial);
        ConfigureChild(root.transform, "PortalCore", new Vector3(0f, 0.07f, 0f), new Vector3(0.95f, 1f, 0.95f), quad, coreMaterial);
        Transform haloTransform = ConfigureChild(root.transform, "PortalHalo", new Vector3(0f, 0.45f, 0f), Vector3.one, halo, ringMaterial);

        // Ring and halo share Exit_Ring: one renderer draws both; the halo keeps its transform for ExitPortalAnimator.
        Transform ringHost = root.transform.Find("PortalRings_Merged");
        if (ringHost == null)
        {
            ringHost = new GameObject("PortalRings_Merged").transform;
            ringHost.SetParent(root.transform, false);
        }

        ringHost.localPosition = Vector3.zero;
        ringHost.localRotation = Quaternion.identity;
        ringHost.localScale = Vector3.one;
        MergedPartsBuild.ConfigureMerged(ringHost, new[] { root.transform.Find("PortalRing"), haloTransform }, ringMaterial,
            MeshFolder + "/PortalRingsMerged.asset", ShadowCastingMode.Off, false);

        Transform motes = root.transform.Find("PortalMotes");
        if (motes == null)
        {
            motes = new GameObject("PortalMotes").transform;
            motes.SetParent(root.transform, false);
            motes.gameObject.AddComponent<ParticleSystem>();
        }

        motes.localPosition = new Vector3(0f, 0.08f, 0f);
        motes.localRotation = Quaternion.identity;
        ConfigureMotes(motes.GetComponent<ParticleSystem>(), moteMaterial);

        // Completion burst (LevelExit.completionVFX) had no material and rendered as magenta squares.
        Transform burst = root.transform.Find("ExitParticles");
        if (burst != null)
        {
            var burstRenderer = burst.GetComponent<ParticleSystemRenderer>();
            if (burstRenderer != null)
            {
                burstRenderer.sharedMaterial = moteMaterial;
            }
        }

        var animator = root.GetComponent<ExitPortalAnimator>();
        if (animator == null)
        {
            animator = root.AddComponent<ExitPortalAnimator>();
        }

        var serialized = new SerializedObject(animator);
        serialized.FindProperty("halo").objectReferenceValue = haloTransform;
        serialized.FindProperty("beamRenderer").objectReferenceValue = columnRenderer;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, ExitPrefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void ConfigureMotes(ParticleSystem system, Material material)
    {
        var main = system.main;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.startColor = new Color(0.4f, 1f, 0.65f, 1f);
        main.maxParticles = 16;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.playOnAwake = true;

        var emission = system.emission;
        emission.rateOverTime = 7f;

        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        shape.radiusThickness = 0.3f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Transform ConfigureChild(Transform parent, string name, Vector3 position, Vector3 scale, Mesh mesh, Material material)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.gameObject.AddComponent<MeshFilter>();
            child.gameObject.AddComponent<MeshRenderer>();
        }

        child.localPosition = position;
        child.localRotation = Quaternion.identity;
        child.localScale = scale;
        child.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = child.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            renderer = child.gameObject.AddComponent<MeshRenderer>();
        }

        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return child;
    }

    // ---------- Meshes ----------

    private static Mesh CombineBevelBoxes(string name, List<(Vector3 position, Vector3 size)> parts, float bevel)
    {
        var combine = new CombineInstance[parts.Count];
        var temporary = new List<Mesh>();
        for (int i = 0; i < parts.Count; i++)
        {
            Mesh part = EnvironmentArtBuilder.BuildBevelBox(name + "_" + i, parts[i].size, bevel, Vector3.one);
            temporary.Add(part);
            combine[i].mesh = part;
            combine[i].transform = Matrix4x4.Translate(parts[i].position);
        }

        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(combine, true, true);
        mesh.RecalculateBounds();
        foreach (Mesh part in temporary)
        {
            Object.DestroyImmediate(part);
        }

        return mesh;
    }

    private static Mesh BuildRing(string name, float innerRadius, float outerRadius, float height, int segments)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        void AddBand(float r0, float y0, float r1, float y1, System.Func<float, Vector3> normalAt, bool flip)
        {
            int start = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(dir * r0 + Vector3.up * y0);
                vertices.Add(dir * r1 + Vector3.up * y1);
                normals.Add(normalAt(angle));
                normals.Add(normalAt(angle));
                uvs.Add(new Vector2(i / (float)segments, 0f));
                uvs.Add(new Vector2(i / (float)segments, 1f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2;
                if (flip)
                {
                    triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
                else
                {
                    triangles.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                }
            }
        }

        AddBand(innerRadius, height, outerRadius, height, a => Vector3.up, false);
        AddBand(outerRadius, height, outerRadius, 0f, a => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), false);
        AddBand(innerRadius, 0f, innerRadius, height, a => -new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), false);
        AddBand(outerRadius, 0f, innerRadius, 0f, a => Vector3.down, false);
        return FinishMesh(name, vertices, normals, uvs, triangles);
    }

    /// <summary>Open cylinder (no caps), V runs 0 at the base to 1 at the top.</summary>
    private static Mesh BuildTube(string name, float radius, float height, int segments)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float angle = i / (float)segments * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            vertices.Add(dir * radius);
            vertices.Add(dir * radius + Vector3.up * height);
            normals.Add(dir);
            normals.Add(dir);
            uvs.Add(new Vector2(i / (float)segments, 0f));
            uvs.Add(new Vector2(i / (float)segments, 1f));
        }

        for (int i = 0; i < segments; i++)
        {
            int a = i * 2;
            triangles.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
        }

        return FinishMesh(name, vertices, normals, uvs, triangles);
    }

    private static Mesh BuildHorizontalQuad(string name)
    {
        var vertices = new List<Vector3> { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
        var normals = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        var uvs = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        var triangles = new List<int> { 0, 1, 2, 0, 2, 3 };
        return FinishMesh(name, vertices, normals, uvs, triangles);
    }

    /// <summary>Fixes winding so every triangle faces along its vertex normal (Unity: clockwise front faces).</summary>
    private static Mesh FinishMesh(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles)
    {
        for (int i = 0; i < triangles.Count; i += 3)
        {
            Vector3 a = vertices[triangles[i]];
            Vector3 cross = Vector3.Cross(vertices[triangles[i + 1]] - a, vertices[triangles[i + 2]] - a);
            Vector3 normal = normals[triangles[i]] + normals[triangles[i + 1]] + normals[triangles[i + 2]];
            if (Vector3.Dot(cross, normal) < 0f)
            {
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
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

    // ---------- Textures ----------

    private static Color DoorPanelPixel(float u, float v)
    {
        float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        float value = 0.18f;
        if (edge > 0.07f && edge < 0.1f)
        {
            value = 0.85f;
        }

        float stripe = Mathf.Repeat(v * 9f, 1f);
        if (edge > 0.14f && stripe < 0.16f)
        {
            value = Mathf.Max(value, 0.55f);
        }

        float center = Mathf.Abs(u - 0.5f);
        if (edge > 0.14f && center < 0.012f)
        {
            value = Mathf.Max(value, 0.7f);
        }

        return new Color(value, value, value, 1f);
    }

    private static Color RadialPixel(float u, float v)
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        float a = Mathf.Clamp01(1f - d);
        a = a * a * (3f - 2f * a);
        return new Color(1f, 1f, 1f, a);
    }

    private static Color VerticalPixel(float u, float v)
    {
        float a = Mathf.Pow(1f - v, 1.6f) * (0.75f + 0.25f * Mathf.Sin(u * Mathf.PI * 8f) * 0.5f + 0.125f);
        return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
    }

    private static Color SquarePixel(float u, float v)
    {
        float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        float a = Mathf.Clamp01(edge / 0.5f);
        a = Mathf.SmoothStep(0f, 1f, a) * 0.85f;
        return new Color(1f, 1f, 1f, a);
    }

    private static Texture2D WriteTexture(string name, int width, int height, System.Func<float, float, Color> pixel, bool srgb, TextureWrapMode wrap)
    {
        string path = TextureFolder + "/" + name + ".png";
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                texture.SetPixel(x, y, pixel((x + 0.5f) / width, (y + 0.5f) / height));
            }
        }

        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = srgb;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = wrap;
        importer.maxTextureSize = Mathf.Max(width, height);
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = Mathf.Max(width, height);
        android.format = TextureImporterFormat.ASTC_6x6;
        importer.SetPlatformTextureSettings(android);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- Materials ----------

    private static Material CreateOrLoad(string path, Material template, string shaderName = "Universal Render Pipeline/Lit")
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

    /// <summary>URP Particles/Unlit, additive, no depth write: soft glows that pick up bloom.</summary>
    private static Material CreateAdditive(string path, Texture2D texture, Color color)
    {
        Material material = CreateOrLoad(path, null, "Universal Render Pipeline/Particles/Unlit");
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnableEmission(Material material)
    {
        if (material == null)
        {
            return;
        }

        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(material);
    }

    private static Mesh SaveMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            existing.UploadMeshData(false); // otherwise the open editor keeps drawing the old geometry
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
