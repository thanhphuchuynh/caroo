using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.OSXStandalone;
using UnityEngine;

/// <summary>Called by build.sh and apk.sh. The settings live here, so nothing has to be clicked in the editor.</summary>
public static class Build
{
    public static void Mac()
    {
        PlayerSettings.productName = "Caro 5D";
        PlayerSettings.companyName = "Caro5D";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.caro5d.playtest");
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 800;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.SplashScreen.show = false;
        UserBuildSettings.architecture = OSArchitecture.x64ARM64;
        AssetDatabase.SaveAssets();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Main.unity" },
            locationPathName = "out/Caro 5D.app",
            target = BuildTarget.StandaloneOSX,
        });
        Debug.Log($"BUILD {report.summary.result}");
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    /// <summary>
    /// A file to install by hand, for phones and tablets of the last years: 64 bit, Android 8 or newer. It is signed with the
    /// key that every developer has, which is enough for that and not for a shop.
    /// </summary>
    public static void Android()
    {
        PlayerSettings.productName = "Caro 5D";
        PlayerSettings.companyName = "Caro5D";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.caro5d.playtest");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        // Unity sees no request of its own, and would leave the permission out.
        PlayerSettings.Android.forceInternetPermission = true;
        // Every build can be installed over the one before.
        PlayerSettings.Android.bundleVersionCode = (int)(System.DateTime.UtcNow - new System.DateTime(2026, 1, 1)).TotalMinutes;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        // Nothing is drawn where the camera of the phone is.
        PlayerSettings.Android.renderOutsideSafeArea = false;
        PlayerSettings.SplashScreen.show = false;
        EditorUserBuildSettings.buildAppBundle = false;

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Main.unity" },
            locationPathName = "out/Caro5D.apk",
            target = BuildTarget.Android,
        });
        // The number is only for the file, and would be a change in the repository after every build.
        PlayerSettings.Android.bundleVersionCode = 1;
        Debug.Log($"BUILD {report.summary.result}");
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
