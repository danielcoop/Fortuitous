using System.Linq;
using System.Text;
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
            var json = FileAccess.GetFileAsString("res://content/alpha.json");
            var results = SmokeCheck.Run(json);
            var passed = results.All(r => r.Passed);

            var report = new StringBuilder();
            report.AppendLine($"Fortuitous smoke test — {(passed ? "PASS" : "FAIL")}");
            report.AppendLine($"Godot {Engine.GetVersionInfo()["string"]}, {OS.GetName()}, {Engine.GetArchitectureName()}, " +
                              $"{(OS.HasFeature("editor") ? "editor" : "exported")}");
            report.AppendLine();

            foreach (var result in results)
            {
                report.AppendLine($"[{(result.Passed ? "pass" : "FAIL")}] {result.Name}");
                report.AppendLine($"       {result.Detail}");
            }

            GD.Print(report.ToString());
            GetNode<Label>("Output").Text = report.ToString();

            if (OS.GetCmdlineUserArgs().Contains("--quit"))
            {
                GetTree().Quit(passed ? 0 : 1);
            }
        }
    }
}
