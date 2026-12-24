using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.OSXStandalone;
using UnityEngine;

/// <summary>Called by build.sh. The settings live here, so nothing has to be clicked in the editor.</summary>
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
}
