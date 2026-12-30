using System.IO;
using TimeClone.Ads;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Two versions of one project. The test version is an APK for the developer's phone: every level is open, and its own
/// name and package let it sit beside the real game. The release is the signed app bundle for Google Play with locked
/// levels: test ads are for the closed test, live ads for production only.
/// </summary>
public static class ReleaseBuilder
{
    private const string Folder = "Builds/GooglePlay";
    private const string AdSettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
    private const string AppIdField = "adMobAndroidAppId";
    private const string PackageName = "com.kidaled.temporalecho";
    private const string TestVersionPath = "Builds/Test/TemporalEcho-test.apk";

    /// <summary>Signed with Unity's debug key, so it needs no password.</summary>
    [MenuItem("Temporal Echo/Release/Build Test Version (phone, all levels open)")]
    public static void BuildTestVersion()
    {
        string product = PlayerSettings.productName;
        string package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        bool wasSigned = PlayerSettings.Android.useCustomKeystore;
        bool wasBundle = EditorUserBuildSettings.buildAppBundle;
        Directory.CreateDirectory(Path.GetDirectoryName(TestVersionPath));
        try
        {
            PlayerSettings.productName = product + " TEST";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".test");
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            if (BuildPlayer(TestVersionPath, BuildOptions.CompressWithLz4, "TEMPORAL_ECHO_TEST_VERSION"))
            {
                Debug.Log("Test version built: " + Path.GetFullPath(TestVersionPath));
            }
        }
        finally
        {
            PlayerSettings.productName = product;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, package);
            PlayerSettings.Android.useCustomKeystore = wasSigned;
            EditorUserBuildSettings.buildAppBundle = wasBundle;
            AssetDatabase.SaveAssets();
        }
    }

    [MenuItem("Temporal Echo/Release/Build Release (closed test, test ads)")]
    private static void BuildWithTestAds()
    {
        Build(false);
    }

    [MenuItem("Temporal Echo/Release/Build Release (live ads)")]
    private static void BuildWithLiveAds()
    {
        Build(true);
    }

    /// <summary>Returns the reason a release cannot be built, or null.</summary>
    public static string FindProblem(bool liveAds)
    {
        if (PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) != PackageName)
        {
            return "Set the package name back to " + PackageName + " in Project Settings > Player.";
        }

        if (!PlayerSettings.Android.useCustomKeystore || !File.Exists(PlayerSettings.Android.keystoreName))
        {
            return "Choose the upload keystore in Project Settings > Player > Publishing Settings.";
        }

        if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
        {
            return "Enter the keystore passwords in Project Settings > Player > Publishing Settings. Unity forgets them when it closes.";
        }

        if (liveAds && (!AdIds.LiveApp.Contains("~") || !AdIds.LiveInterstitial.Contains("/")))
        {
            return "Fill in LiveApp and LiveInterstitial in Assets/Scripts/Ads/AdIds.cs.";
        }

        if (liveAds && string.IsNullOrEmpty(AdIds.PrivacyPolicyUrl))
        {
            return "Fill in PrivacyPolicyUrl in Assets/Scripts/Ads/AdIds.cs.";
        }

        return null;
    }

    private static void Build(bool liveAds)
    {
        string problem = FindProblem(liveAds);
        if (problem != null)
        {
            Debug.LogError("Release not built. " + problem);
            return;
        }

        int versionCode = PlayerSettings.Android.bundleVersionCode;
        string path = $"{Folder}/TemporalEcho-{PlayerSettings.bundleVersion}-{versionCode}-{(liveAds ? "live" : "test")}.aab";
        Directory.CreateDirectory(Folder);

        bool wasBundle = EditorUserBuildSettings.buildAppBundle;
        try
        {
            // Without this Unity writes an APK that is only named .aab.
            EditorUserBuildSettings.buildAppBundle = true;
            SetAppId(liveAds ? AdIds.LiveApp : AdIds.TestApp);
            if (BuildPlayer(path, BuildOptions.None, liveAds ? new[] { "TEMPORAL_ECHO_LIVE_ADS" } : new string[0]))
            {
                // Google Play refuses a version code it has seen before.
                PlayerSettings.Android.bundleVersionCode = versionCode + 1;
                Debug.Log("Release built: " + Path.GetFullPath(path));
            }
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = wasBundle;
            SetAppId(AdIds.TestApp);
            AssetDatabase.SaveAssets();
        }
    }

    private static bool BuildPlayer(string path, BuildOptions options, params string[] defines)
    {
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
            locationPathName = path,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = options,
            extraScriptingDefines = defines
        });
        return report.summary.result == BuildResult.Succeeded;
    }

    private static void SetAppId(string appId)
    {
        var settings = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(AdSettingsPath));
        settings.FindProperty(AppIdField).stringValue = appId;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }
}
