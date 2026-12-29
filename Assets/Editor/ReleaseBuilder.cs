using System.IO;
using TimeClone.Ads;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the signed app bundle for Google Play. Test ads are for the closed test; live ads are for production only.
/// </summary>
public static class ReleaseBuilder
{
    private const string Folder = "Builds/GooglePlay";
    private const string AdSettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
    private const string AppIdField = "adMobAndroidAppId";

    [MenuItem("Temporal Echo/Release/Build App Bundle (test ads)")]
    private static void BuildWithTestAds()
    {
        Build(false);
    }

    [MenuItem("Temporal Echo/Release/Build App Bundle (live ads)")]
    private static void BuildWithLiveAds()
    {
        Build(true);
    }

    /// <summary>Returns the reason a release cannot be built, or null.</summary>
    public static string FindProblem(bool liveAds)
    {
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
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                extraScriptingDefines = liveAds ? new[] { "TEMPORAL_ECHO_LIVE_ADS" } : new string[0]
            });

            if (report.summary.result == BuildResult.Succeeded)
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

    private static void SetAppId(string appId)
    {
        var settings = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(AdSettingsPath));
        settings.FindProperty(AppIdField).stringValue = appId;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }
}
