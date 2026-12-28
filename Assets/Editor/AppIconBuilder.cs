using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Renders the app icon from the game's own player and clone models: the player in front, two echoes behind it, all facing the viewer.
/// Writes a plain icon plus the two layers of Android's adaptive icon and assigns them in Player Settings.
/// </summary>
public static class AppIconBuilder
{
    private const string Folder = "Assets/Images/Icon/";
    private const int Size = 512;
    // Android may crop an adaptive layer to its middle two thirds, so its characters are drawn smaller.
    private const float PlainView = 0.98f;
    private const float AdaptiveView = 1.42f;
    private static readonly Color Edge = new Color(0.05f, 0.05f, 0.16f);
    private static readonly Color Middle = new Color(0.27f, 0.2f, 0.56f);
    private static readonly Color Ring = new Color(0.45f, 0.85f, 1f);

    [MenuItem("Temporal Echo/Art/Build App Icon")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);
        Color[] background = Background();
        Color[] plain = Characters(PlainView);
        for (int i = 0; i < plain.Length; i++)
        {
            plain[i] = Color.Lerp(background[i], new Color(plain[i].r, plain[i].g, plain[i].b), plain[i].a);
            plain[i].a = 1f;
        }

        Texture2D icon = Save("Icon.png", plain);
        Texture2D back = Save("Icon_Background.png", background);
        Texture2D front = Save("Icon_Foreground.png", Characters(AdaptiveView));

        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        Assign(AndroidPlatformIconKind.Adaptive, back, front);
        Assign(AndroidPlatformIconKind.Round, icon);
        Assign(AndroidPlatformIconKind.Legacy, icon);
        AssetDatabase.SaveAssets();
    }

    private static void Assign(PlatformIconKind kind, params Texture2D[] layers)
    {
        PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
        foreach (PlatformIcon icon in icons)
        {
            icon.SetTextures(layers);
        }

        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
    }

    /// <summary>A lit middle and thin rings spreading outwards, like the echo pads in the menu.</summary>
    private static Color[] Background()
    {
        var pixels = new Color[Size * Size];
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = new Vector2(i % Size + 0.5f, i / Size + 0.5f) / Size - Vector2.one * 0.5f;
            float distance = p.magnitude;
            Color color = Color.Lerp(Middle, Edge, Mathf.SmoothStep(0f, 1f, distance / 0.62f));
            for (int ring = 0; ring < 3; ring++)
            {
                float line = Mathf.Clamp01(1f - Mathf.Abs(distance - 0.25f - ring * 0.085f) * Size / 3.5f);
                color = Color.Lerp(color, Ring, line * (0.5f - ring * 0.13f));
            }

            color.a = 1f;
            pixels[i] = color;
        }

        return pixels;
    }

    private static Color[] Characters(float view)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var target = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
        try
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Core/Player.prefab");
            var clone = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Clone.prefab");
           
            AddCharacter(scene, player, null, new Vector3(0.24f, 0f, -0.24f));
            AddCharacter(scene, clone, "Assets/Materials/Clones/CloneMaterial_1.mat", new Vector3(-0.5f, 0f, -0.06f));
            AddCharacter(scene, clone, "Assets/Materials/Clones/CloneMaterial_2.mat", new Vector3(0.06f, 0f, 0.5f));

            AddLight(scene, new Vector3(50f, 20f, 0f), new Color(1f, 0.96f, 0.92f), 1.5f);
            AddLight(scene, new Vector3(20f, -120f, 0f), new Color(0.6f, 0.6f, 1f), 0.7f);
            var cameraObject = new GameObject("Camera");
            EditorSceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.AddComponent<Camera>();
            camera.scene = scene;
            camera.transform.rotation = Quaternion.Euler(45f, -45f, 0f);
            camera.transform.position = MiddleOf(scene) - camera.transform.forward * 10f - camera.transform.up * 0.2f;
            camera.orthographic = true;
            camera.orthographicSize = view;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.targetTexture = target;
            camera.Render();

            RenderTexture small = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(target, small);
            RenderTexture.active = small;
            var read = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(small);
            Color[] pixels = read.GetPixels();
            Object.DestroyImmediate(read);
            return pixels;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    private static Vector3 MiddleOf(UnityEngine.SceneManagement.Scene scene)
    {
        var bounds = new Bounds();
        bool first = true;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (first) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                first = false;
            }
        }

        return bounds.center;
    }

    private static void AddCharacter(UnityEngine.SceneManagement.Scene scene, GameObject prefab, string bodyMaterial, Vector3 position)
    {
        Transform visual = Object.Instantiate(prefab.transform.Find("Character_Root"));
        EditorSceneManager.MoveGameObjectToScene(visual.gameObject, scene);
        // Turned so the faces look at the camera.
        visual.SetPositionAndRotation(position, Quaternion.Euler(0f, 165f, 0f));
        foreach (MeshRenderer renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.enabled = !renderer.name.StartsWith("EyeHappy");
            if (bodyMaterial != null)
            {
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(bodyMaterial);
            }
        }
    }

    private static void AddLight(UnityEngine.SceneManagement.Scene scene, Vector3 angles, Color color, float intensity)
    {
        var lightObject = new GameObject("Light");
        EditorSceneManager.MoveGameObjectToScene(lightObject, scene);
        lightObject.transform.rotation = Quaternion.Euler(angles);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
    }

    private static Texture2D Save(string name, Color[] pixels)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        File.WriteAllBytes(Folder + name, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(Folder + name);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name);
    }
}
