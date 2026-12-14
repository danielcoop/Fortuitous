using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the smoke test player with the settings docs/PLATFORMS.md asks for: IL2CPP, managed
/// stripping High, .NET Standard API profile. Run from Run-UnitySmoke.ps1, or from the
/// Fortuitous menu in the editor.
/// </summary>
/// <remarks>
/// Settings are applied in code on every build rather than committed as ProjectSettings, so the
/// build cannot quietly run with Mono or low stripping — the two settings that would hide exactly
/// the failures this exists to find.
/// </remarks>
public static class BuildSmoke
{
    private const string ScenePath = "Assets/Smoke/Smoke.unity";

    [MenuItem("Fortuitous/Build smoke test (Windows)")]
    public static void Windows() =>
        Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, NamedBuildTarget.Standalone,
            "Build/Windows/FortuitousSmoke.exe");

    [MenuItem("Fortuitous/Build smoke test (Android)")]
    public static void Android()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.fortuitous.smoke");
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        Build(BuildTarget.Android, BuildTargetGroup.Android, NamedBuildTarget.Android,
            "Build/Android/FortuitousSmoke.apk");
    }

    private static void Build(BuildTarget target, BuildTargetGroup group, NamedBuildTarget named, string path)
    {
        PlayerSettings.companyName = "Fortuitous";
        PlayerSettings.productName = "FortuitousSmoke";
        PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.High);
        PlayerSettings.SetApiCompatibilityLevel(named, ApiCompatibilityLevel.NET_Standard);

        if (!System.IO.File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            target = target,
            targetGroup = group,
            locationPathName = path,
            options = BuildOptions.None,
        });

        Debug.Log(
            $"[smoke-build] {report.summary.result}: {target}, " +
            $"backend {PlayerSettings.GetScriptingBackend(named)}, " +
            $"stripping {PlayerSettings.GetManagedStrippingLevel(named)}, " +
            $"api {PlayerSettings.GetApiCompatibilityLevel(named)}, " +
            $"{report.summary.totalErrors} error(s) -> {path}");

        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }
}
