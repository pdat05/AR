using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// Build Xcode project từ dòng lệnh:
// Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod BuildIOS.Run
// Biến môi trường: IOS_TEAM_ID, IOS_BUNDLE_ID, IOS_OUT
public static class BuildIOS
{
    public static void Run()
    {
        var team = Environment.GetEnvironmentVariable("IOS_TEAM_ID");
        var bundle = Environment.GetEnvironmentVariable("IOS_BUNDLE_ID");
        var outDir = Environment.GetEnvironmentVariable("IOS_OUT") ?? "Builds/iOS";

        // Ở batchmode Vuforia không tự lưu VuforiaConfiguration ra đĩa → key không vào bản build.
        var config = Vuforia.VuforiaConfiguration.Instance;
        if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(config)))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateAsset(config, "Assets/Resources/VuforiaConfiguration.asset");
        }
        MoleculeAR.EditorTools.ProjectSetup.ConfigureVuforia();
        AcceptVuforiaEula();
        AssetDatabase.SaveAssets();
        var saved = AssetDatabase.LoadAssetAtPath<Vuforia.VuforiaConfiguration>("Assets/Resources/VuforiaConfiguration.asset");
        Debug.Log($"[BuildIOS] VuforiaConfiguration: {AssetDatabase.GetAssetPath(config)}, key length {saved?.Vuforia.LicenseKey?.Length ?? -1}");

        PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.iOS.targetOSVersionString = "16.0";
        PlayerSettings.preserveFramebufferAlpha = true; // "Render Over Native UI", Vuforia yêu cầu trên iOS
        if (string.IsNullOrEmpty(PlayerSettings.iOS.cameraUsageDescription))
            PlayerSettings.iOS.cameraUsageDescription = "App dùng camera để nhận thẻ nguyên tử và hiển thị mô hình 3D.";
        if (!string.IsNullOrEmpty(bundle)) PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, bundle);
        if (!string.IsNullOrEmpty(team))
        {
            PlayerSettings.iOS.appleDeveloperTeamID = team;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        }

        var scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.GetFullPath(outDir),
            target = BuildTarget.iOS,
            options = BuildOptions.None,
        });
        Debug.Log($"[BuildIOS] {report.summary.result} → {outDir}, lỗi {report.summary.totalErrors}");
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // Plugin HandPose.mm (nhận diện bàn tay) cần Vision.framework.
    [PostProcessBuild(100)]
    public static void LinkFrameworks(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        var projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        proj.AddFrameworkToProject(proj.GetUnityFrameworkTargetGuid(), "Vision.framework", false);
        proj.WriteToFile(projPath);
        Debug.Log("[BuildIOS] Đã thêm Vision.framework");
    }

    public static void EulaOnly()
    {
        AcceptVuforiaEula();
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    // Tương đương Help ▸ Vuforia Engine ▸ Show Developer Agreement ▸ Accept (không có UI ở batchmode).
    static void AcceptVuforiaEula()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        Type t = null;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            t ??= asm.GetType("Vuforia.EditorClasses.EulaVersioningUtility");
        if (t == null) { Debug.LogError("[EULA] Không tìm thấy EulaVersioningUtility"); return; }
        var util = t.GetMethod("CreateDefaultEulEulaVersioningUtility", all).Invoke(null, null);
        t.GetMethod("AcceptCurrentVuforiaVersion", all).Invoke(util, null);
        var ok = t.GetMethod("HasUserAcceptedCurrentVersionEula", all).Invoke(util, null);
        EditorUtility.SetDirty(Vuforia.VuforiaConfiguration.Instance);
        Debug.Log("[EULA] Accepted: " + ok);
    }
}
