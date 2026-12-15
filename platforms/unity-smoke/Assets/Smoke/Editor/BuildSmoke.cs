using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the smoke test player: IL2CPP by default, or Mono with <c>-smokeMono</c>, always with
/// managed stripping High and the .NET Standard API profile.
/// Run from Run-UnitySmoke.ps1, or from the Fortuitous menu in the editor.
/// </summary>
/// <remarks>
/// Settings are applied in code on every build rather than committed as ProjectSettings, so the
/// build cannot quietly run with low stripping, or with a backend other than the one asked for.
/// </remarks>
public static class BuildSmoke
{
    private const string ScenePath = "Assets/Smoke/Smoke.unity";

    [MenuItem("Fortuitous/Build smoke test (Windows)")]
    public static void Windows() =>
        Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, NamedBuildTarget.Standalone,
            "Build/Windows-{backend}/FortuitousSmoke.exe");

    [MenuItem("Fortuitous/Build smoke test (Android)")]
    public static void Android()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.fortuitous.smoke");
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        Build(BuildTarget.Android, BuildTargetGroup.Android, NamedBuildTarget.Android,
            "Build/Android-{backend}/FortuitousSmoke.apk");
    }

    private static void Build(BuildTarget target, BuildTargetGroup group, NamedBuildTarget named, string path)
    {
        PlayerSettings.companyName = "Fortuitous";
        PlayerSettings.productName = "FortuitousSmoke";
        // IL2CPP is what phones and consoles run, and what M10 verifies. -smokeMono is a diagnostic
        // for a machine without IL2CPP's C++ toolchain. Android ARM64 has no Mono backend at all.
        var il2cpp = target == BuildTarget.Android || !Environment.GetCommandLineArgs().Contains("-smokeMono");
        PlayerSettings.SetScriptingBackend(named, il2cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);

        // One output folder per backend: Unity refuses to build IL2CPP over a Mono build.
        path = path.Replace("{backend}", il2cpp ? "IL2CPP" : "Mono");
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
            // Unity 2021.2+ names its .NET Standard 2.1 profile NET_Standard_2_0 in this enum's
            // ToString: the two names share one value, and the older one wins.
            $"api {PlayerSettings.GetApiCompatibilityLevel(named)} (.NET Standard 2.1 profile), " +
            $"{report.summary.totalErrors} error(s) -> {path}");

        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }
}
