using System;
using System.Linq;
using FortuitousSmoke;
using UnityEngine;

/// <summary>
/// Runs the Fortuitous device smoke check when the player starts, shows the report on screen and
/// writes it to the player log.
/// </summary>
/// <remarks>
/// Started from <see cref="RuntimeInitializeOnLoadMethodAttribute"/> rather than from a scene, so
/// the build needs no authored scene or asset references. Launch the player with
/// <c>-quit-when-done</c> to exit afterwards with code 0 if every check passed and 1 otherwise.
/// </remarks>
public sealed class SmokeRunner : MonoBehaviour
{
    private string _report = "Running...";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        var host = new GameObject("Fortuitous smoke test");
        host.AddComponent<SmokeRunner>();
    }

    private void Start()
    {
        var results = SmokeCheck.Run();
        var passed = results.All(r => r.Passed);

#if ENABLE_IL2CPP
        const string backend = "IL2CPP";
#else
        const string backend = "Mono";
#endif

        _report =
            $"Unity {Application.unityVersion}, {Application.platform}, {SystemInfo.processorType}, " +
            $"{SystemInfo.deviceModel}, {(Application.isEditor ? "editor" : "player")}, {backend}\n" +
            SmokeCheck.Report(results);

        Debug.Log(_report);

        if (!Application.isEditor && Environment.GetCommandLineArgs().Contains("-quit-when-done"))
        {
            Application.Quit(passed ? 0 : 1);
        }
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(20, 20, Screen.width - 40, Screen.height - 40), _report);
    }
}
