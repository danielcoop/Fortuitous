using System.Linq;
using Godot;

namespace FortuitousSmoke
{
    /// <summary>
    /// Runs <see cref="SmokeCheck"/> on start, shows the result on screen and prints it to stdout.
    /// </summary>
    /// <remarks>
    /// Pass <c>-- --quit</c> on the command line to exit when done, with exit code 0 if every
    /// check passed and 1 otherwise — so an exported build can be checked from a script.
    /// </remarks>
    public partial class Main : Control
    {
        public override void _Ready()
        {
            var results = SmokeCheck.Run();
            var passed = results.All(r => r.Passed);

            var report =
                $"Godot {Engine.GetVersionInfo()["string"]}, {OS.GetName()}, {Engine.GetArchitectureName()}, " +
                $"{(OS.HasFeature("editor") ? "editor" : "exported")}\n" +
                SmokeCheck.Report(results);

            GD.Print(report);
            GetNode<Label>("Output").Text = report;

            if (OS.GetCmdlineUserArgs().Contains("--quit"))
            {
                GetTree().Quit(passed ? 0 : 1);
            }
        }
    }
}
