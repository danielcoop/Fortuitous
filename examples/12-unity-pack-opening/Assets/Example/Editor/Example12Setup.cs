using System;
using System.IO;
using System.Linq;
using System.Reflection;
using PackOpening;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes the project runnable from a fresh clone. ProjectSettings are not checked in (only the
/// editor version is), so the render pipeline asset, the scene and the player settings are made
/// here the first time the editor opens the project — and again by a batch build.
/// </summary>
[InitializeOnLoad]
public static class Example12Setup
{
    private const string Generated = "Assets/Example/Generated";
    private const string ScenePath = "Assets/Example/Scenes/PackOpening.unity";
    private const string PipelinePath = Generated + "/Pipeline.asset";
    private const string RendererPath = Generated + "/Pipeline_Renderer.asset";

    static Example12Setup()
    {
        if (!Application.isBatchMode)
        {
            EditorApplication.delayCall += () =>
            {
                Ensure(rebuildScene: false);
                if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path) && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorSceneManager.OpenScene(ScenePath);
                }
            };
        }
    }

    [MenuItem("Fortuitous/Rebuild example setup")]
    public static void Rebuild() => Ensure(rebuildScene: true);

    /// <summary>
    /// Makes what is missing. The scene is only touched when it does not exist, unless
    /// <paramref name="rebuildScene"/>: this runs on every script reload, and reopening a scene
    /// there would throw away unsaved edits.
    /// </summary>
    public static void Ensure(bool rebuildScene)
    {
        Directory.CreateDirectory(Generated);
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EnsurePipeline();
        EnsurePlayerSettings();
        if (rebuildScene || !File.Exists(ScenePath))
        {
            EnsureScene();
        }

        AssetDatabase.SaveAssets();
    }

    private static void EnsurePipeline()
    {
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (asset == null)
        {
            ScriptableRendererData renderer = null;

            // URP's own factory fills in the renderer's resources; it is internal, so reach it by name
            // and fall back to building the renderer by hand if a later URP renames it.
            var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
            if (create != null && create.GetParameters().Length == 4)
            {
                renderer = (ScriptableRendererData)create.Invoke(null, new object[] { RendererPath, RendererType.UniversalRenderer, false, "Renderer" });
            }

            if (renderer == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(data, RendererPath);
                renderer = data;
            }

            asset = UniversalRenderPipelineAsset.Create(renderer);
            asset.supportsHDR = true;
            asset.msaaSampleCount = 4;
            asset.renderScale = 1f;
            AssetDatabase.CreateAsset(asset, PipelinePath);
            Debug.Log("[example-setup] Created the URP asset.");
        }

        if (GraphicsSettings.defaultRenderPipeline != asset)
        {
            GraphicsSettings.defaultRenderPipeline = asset;
        }

        var current = QualitySettings.GetQualityLevel();
        for (var i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            if (QualitySettings.renderPipeline != null && QualitySettings.renderPipeline != asset)
            {
                QualitySettings.renderPipeline = asset;
            }
        }

        QualitySettings.SetQualityLevel(current, false);
    }

    private static void EnsurePlayerSettings()
    {
        PlayerSettings.companyName = "Fortuitous";
        PlayerSettings.productName = "Fortuitous Pack Opening";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
    }

    private static void EnsureScene()
    {
        var shaders = new[] { "Card", "Glow", "Rays", "Sky", "Layer", "Foil", "Text", "Particle" }
            .Select(n => Shader.Find("Fortuitous/" + n))
            .ToArray();
        if (shaders.Any(s => s == null))
        {
            Debug.LogWarning("[example-setup] Shaders not imported yet; the scene will be made on the next pass.");
            return;
        }

        var existing = SceneManager.GetActiveScene();
        var reopen = existing.path;
        var scene = File.Exists(ScenePath)
            ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var bootstrap = UnityEngine.Object.FindAnyObjectByType<Bootstrap>();
        if (bootstrap == null)
        {
            bootstrap = new GameObject("Bootstrap").AddComponent<Bootstrap>();
        }

        bootstrap.card = shaders[0];
        bootstrap.glow = shaders[1];
        bootstrap.rays = shaders[2];
        bootstrap.sky = shaders[3];
        bootstrap.layer = shaders[4];
        bootstrap.foil = shaders[5];
        bootstrap.text = shaders[6];
        bootstrap.particle = shaders[7];
        EditorUtility.SetDirty(bootstrap);
        EditorSceneManager.SaveScene(scene, ScenePath);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        if (!string.IsNullOrEmpty(reopen) && reopen != ScenePath)
        {
            EditorSceneManager.OpenScene(reopen);
        }
    }

    /// <summary>Batch entry point: builds a Windows player. IL2CPP unless <c>-exampleBackend mono</c> is passed.</summary>
    public static void Windows()
    {
        Ensure(rebuildScene: true);
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-exampleBackend");
        var mono = at >= 0 && at + 1 < args.Length && args[at + 1] == "mono";
        var backend = mono ? ScriptingImplementation.Mono2x : ScriptingImplementation.IL2CPP;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, backend);

        var folder = mono ? "Windows-Mono" : "Windows-IL2CPP";
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = $"Build/{folder}/PackOpening.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });

        var summary = report.summary;
        Debug.Log($"[example-build] {summary.result} {backend} in {summary.totalTime.TotalSeconds:F0}s, " +
            $"{summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors -> {summary.outputPath}");
        if (summary.result != BuildResult.Succeeded && Application.isBatchMode)
        {
            EditorApplication.Exit(1);
        }
    }
}

/// <summary>The name Build.ps1 calls.</summary>
public static class Example12Build
{
    public static void Windows() => Example12Setup.Windows();
}
