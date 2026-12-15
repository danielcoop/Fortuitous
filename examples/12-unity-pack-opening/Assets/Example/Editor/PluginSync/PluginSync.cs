using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using Debug = UnityEngine.Debug;

/// <summary>
/// Keeps <c>Assets/Plugins/Fortuitous</c> in step with the library source in this repository:
/// when the DLLs are missing, or older than any source file, it runs <c>dotnet publish</c> and
/// copies the result in. Unity does not read NuGet packages, so this is how the project gets the
/// library.
/// </summary>
/// <remarks>
/// The game's assemblies compile only when <c>FORTUITOUS_PLUGINS</c> is defined, and this sets it once
/// the DLLs are in place. On a fresh clone that means nothing fails to compile: this assembly, which
/// references nothing of the game's, runs first, fetches the DLLs, sets the define, and Unity
/// recompiles with the game included. Without the constraint the game scripts would fail for want
/// of the DLLs, and Unity would stop before running anything that could fetch them.
/// </remarks>
[InitializeOnLoad]
public static class PluginSync
{
    private const string Library = "Fortuitous.Json";
    private const string Define = "FORTUITOUS_PLUGINS";

    static PluginSync()
    {
        Prepare();
    }

    /// <summary>
    /// Brings the DLLs up to date and switches the game's assemblies on. Also the first of the two
    /// batch passes <c>Build.ps1</c> makes: a define changed in a pass only takes effect in the next.
    /// </summary>
    public static void Prepare()
    {
        var ok = !Stale(out var reason) || Sync(reason);
        SetDefine(ok && File.Exists(Path.Combine(Plugins, Library + ".dll")));
    }

    private static void SetDefine(bool on)
    {
        var target = UnityEditor.Build.NamedBuildTarget.Standalone;
        var defines = PlayerSettings.GetScriptingDefineSymbols(target)
            .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
            .ToList();
        if (defines.Contains(Define) == on)
        {
            return;
        }

        if (on)
        {
            defines.Add(Define);
        }
        else
        {
            defines.Remove(Define);
        }

        PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
        AssetDatabase.SaveAssets();
        Debug.Log($"[plugin-sync] {(on ? "Defined" : "Removed")} {Define}; the game scripts will {(on ? "now" : "no longer")} compile.");
    }

    private static string Project => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));

    private static string Repo => Path.GetFullPath(Path.Combine(Project, "..", ".."));

    private static string Plugins => Path.Combine(UnityEngine.Application.dataPath, "Plugins", "Fortuitous");

    [MenuItem("Fortuitous/Update library DLLs")]
    public static void Force()
    {
        if (Sync("asked for from the menu"))
        {
            SetDefine(true);
        }
    }

    private static bool Stale(out string reason)
    {
        var dll = Path.Combine(Plugins, Library + ".dll");
        if (!File.Exists(dll))
        {
            reason = "the library DLLs are missing";
            return true;
        }

        var built = File.GetLastWriteTimeUtc(dll);
        var source = Path.Combine(Repo, "src");
        if (!Directory.Exists(source))
        {
            reason = null;
            return false;
        }

        var newer = new[] { "Fortuitous", "Fortuitous.Json" }
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(source, p), "*.*", SearchOption.AllDirectories))
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".csproj", StringComparison.Ordinal))
                && f.IndexOf($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) < 0
                && f.IndexOf($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) < 0)
            .Append(Path.Combine(Repo, "Directory.Build.props"))
            .Where(File.Exists)
            .FirstOrDefault(f => File.GetLastWriteTimeUtc(f) > built);
        reason = newer == null ? null : $"{Path.GetFileName(newer)} changed since the DLLs were built";
        return newer != null;
    }

    private static bool Sync(string reason)
    {
        var csproj = Path.Combine(Repo, "src", Library, Library + ".csproj");
        if (!File.Exists(csproj))
        {
            Debug.LogError($"[plugin-sync] Cannot find {csproj}. This project builds the library from the repository it sits in; " +
                "open it from examples/12-unity-pack-opening of a Fortuitous checkout.");
            return false;
        }

        Debug.Log($"[plugin-sync] Publishing {Library}: {reason}.");
        var staging = Path.Combine(Project, "Temp", "FortuitousPublish");
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, true);
        }

        try
        {
            EditorUtility.DisplayProgressBar("Fortuitous", $"Building {Library} with dotnet publish ...", 0.3f);
            var (exit, output) = Run(Dotnet(), $"publish \"{csproj}\" -c Release -o \"{staging}\" -nologo -v q");
            if (exit != 0)
            {
                Debug.LogError($"[plugin-sync] dotnet publish failed ({exit}):\n{output}");
                return false;
            }

            Directory.CreateDirectory(Plugins);
            foreach (var old in Directory.GetFiles(Plugins, "*.dll"))
            {
                if (!File.Exists(Path.Combine(staging, Path.GetFileName(old))))
                {
                    File.Delete(old);
                }
            }

            var copied = 0;
            foreach (var dll in Directory.GetFiles(staging, "*.dll"))
            {
                File.Copy(dll, Path.Combine(Plugins, Path.GetFileName(dll)), true);
                copied++;
            }

            Debug.Log($"[plugin-sync] Copied {copied} DLLs into Assets/Plugins/Fortuitous.");
        }
        catch (Exception e)
        {
            Debug.LogError($"[plugin-sync] Could not update the library DLLs: {e.Message}");
            return false;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        return true;
    }

    /// <summary>dotnet from PATH, or its default install folder if the editor was started without it.</summary>
    private static string Dotnet()
    {
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        var onPath = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Select(d => Path.Combine(d.Trim(), UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WindowsEditor ? "dotnet.exe" : "dotnet"))
            .FirstOrDefault(File.Exists);
        return onPath ?? (File.Exists(installed) ? installed : "dotnet");
    }

    private static (int Exit, string Output) Run(string file, string arguments)
    {
        var start = new ProcessStartInfo(file, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Repo,
        };
        using (var process = Process.Start(start))
        {
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            return (process.ExitCode, stdout.Result + stderr.Result);
        }
    }
}
