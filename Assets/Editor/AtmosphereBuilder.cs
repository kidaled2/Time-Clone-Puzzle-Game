using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Level lighting and atmosphere: warm key light, cool rim light, tri-light ambient, the level colour grade
/// (LevelPostProcess) and floating ambient motes above each board. Safe to re-run.
/// </summary>
public static class AtmosphereBuilder
{
    private const string ProfilePath = "Assets/Settings/LevelPostProcess.asset";
    private const string MotesPrefabPath = "Assets/Prefabs/Environment/AmbientMotes.prefab";
    private const string MotesMaterialPath = "Assets/Materials/Environment/Mat_AmbientMotes.mat";
    private const string GlowTexturePath = "Assets/Textures/Mechanics/Glow_Radial.png";

    [MenuItem("Temporal Echo/Art/Build Atmosphere (All Levels)")]
    public static void BuildAll()
    {
        BuildProfile();
        GameObject motesPrefab = BuildMotesPrefab();

        foreach (string guid in AssetDatabase.FindAssets("t:Scene Level_", new[] { "Assets/Scenes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var scene = EditorSceneManager.OpenScene(path);
            ApplyLighting();
            PlaceMotes(scene, motesPrefab);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
    }

    public static void ApplyLighting()
    {
        Light key = null;
        Light rim = null;
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional)
            {
                continue;
            }

            if (light.name == "Rim Light")
            {
                rim = light;
            }
            else if (key == null)
            {
                key = light;
            }
        }

        if (key != null)
        {
            key.color = new Color(1f, 0.94f, 0.86f, 1f);
            key.intensity = 1.15f;
            key.shadowStrength = 0.75f;
            EditorUtility.SetDirty(key);
        }

        if (rim == null)
        {
            rim = new GameObject("Rim Light").AddComponent<Light>();
            rim.type = LightType.Directional;
        }

        // Opposite the camera (camera yaw is -45°), so actors and mechanics get a cool back edge.
        rim.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
        rim.color = new Color(0.42f, 0.62f, 1f, 1f);
        rim.intensity = 0.55f;
        rim.shadows = LightShadows.None;
        rim.renderMode = LightRenderMode.ForcePixel;
        EditorUtility.SetDirty(rim);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.30f, 0.34f, 0.52f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.17f, 0.18f, 0.30f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.07f, 0.06f, 0.11f, 1f);
    }

    private static void PlaceMotes(UnityEngine.SceneManagement.Scene scene, GameObject prefab)
    {
        GameObject motes = null;
        Bounds bounds = new Bounds(Vector3.zero, new Vector3(7f, 1f, 7f));
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "AmbientMotes")
            {
                motes = root;
            }
            else if (root.name == "DioramaBase")
            {
                var renderer = root.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    bounds = renderer.bounds;
                }
            }
        }

        if (motes == null)
        {
            motes = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            motes.name = "AmbientMotes";
        }

        motes.transform.position = new Vector3(bounds.center.x, 1.2f, bounds.center.z);
        var shape = motes.GetComponent<ParticleSystem>().shape;
        shape.scale = new Vector3(bounds.size.x + 1f, 1.6f, bounds.size.z + 1f);
        EditorUtility.SetDirty(motes.GetComponent<ParticleSystem>());
    }

    private static GameObject BuildMotesPrefab()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MotesMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Mat_AmbientMotes" };
            AssetDatabase.CreateAsset(material, MotesMaterialPath);
        }

        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexturePath));
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(material);

        // Edit the existing prefab in place so scene instances keep their object IDs and overrides.
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(MotesPrefabPath) != null;
        GameObject go = exists ? PrefabUtility.LoadPrefabContents(MotesPrefabPath) : new GameObject("AmbientMotes");
        var system = go.GetComponent<ParticleSystem>();
        if (system == null)
        {
            system = go.AddComponent<ParticleSystem>();
        }

        var main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.duration = 6f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.85f, 1f, 0.8f), new Color(0.85f, 0.45f, 1f, 0.7f));
        main.maxParticles = 30;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;

        var emission = system.emission;
        emission.rateOverTime = 5f;

        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(8f, 1.6f, 8f);

        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, MotesPrefabPath);
        if (exists)
        {
            PrefabUtility.UnloadPrefabContents(go);
        }
        else
        {
            Object.DestroyImmediate(go);
        }

        return prefab;
    }

    /// <summary>Level colour grade. Overrides only what differs from the pipeline default profile.</summary>
    private static void BuildProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

        var tonemapping = GetOrAdd<Tonemapping>(profile);
        tonemapping.mode.Override(TonemappingMode.Neutral);

        var bloom = GetOrAdd<Bloom>(profile);
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(0.5f);
        bloom.scatter.Override(0.6f);
        bloom.highQualityFiltering.Override(false);
        bloom.downscale.Override(BloomDownscaleMode.Quarter);
        bloom.maxIterations.Override(5);

        var color = GetOrAdd<ColorAdjustments>(profile);
        color.postExposure.Override(0.25f);
        color.contrast.Override(14f);
        color.saturation.Override(12f);

        var smh = GetOrAdd<ShadowsMidtonesHighlights>(profile);
        smh.shadows.Override(new Vector4(0.94f, 0.97f, 1.08f, 0f));
        smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.97f, 0f));

        var vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.Override(0.24f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.01f, 0.015f, 0.06f, 1f));

        EditorUtility.SetDirty(profile);
    }

    private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T component))
        {
            return component;
        }

        component = profile.Add<T>(false);
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }
}
