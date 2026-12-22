using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Claude Code Token & Speed Optimizer Setup Wizard")]
[assembly: AssemblyDescription("3-Tier Opus/Sonnet/Haiku Quota Shield, Backup, Reset & Hook Installer for Claude Code")]
[assembly: AssemblyCompany("Fcetin")]
[assembly: AssemblyProduct("ClaudeCodeOptimizerSetup")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace ClaudeCodeOptimizer
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);
        private const int ATTACH_PARENT_PROCESS = -1;

        [STAThread]
        private static int Main(string[] args)
        {
            bool headless = false;
            bool smokeUi = false;
            string restoreDir = null;
            string targetHome = null;
            string vsCodeSettings = null;
            string lang = "Turkish";
            bool reset = true;
            bool skipRtkDownload = false;
            bool installRtk = true;
            bool patchVsCode = true;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--headless", StringComparison.OrdinalIgnoreCase)) headless = true;
                else if (string.Equals(a, "--ui-smoke-test", StringComparison.OrdinalIgnoreCase)) smokeUi = true;
                else if (string.Equals(a, "--no-reset", StringComparison.OrdinalIgnoreCase)) reset = false;
                else if (string.Equals(a, "--skip-rtk-download", StringComparison.OrdinalIgnoreCase)) skipRtkDownload = true;
                else if (string.Equals(a, "--no-rtk", StringComparison.OrdinalIgnoreCase)) installRtk = false;
                else if (string.Equals(a, "--no-vscode", StringComparison.OrdinalIgnoreCase)) patchVsCode = false;
                else if (string.Equals(a, "--target-home", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) targetHome = args[++i];
                else if (string.Equals(a, "--vscode-settings", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) vsCodeSettings = args[++i];
                else if (string.Equals(a, "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) lang = args[++i];
                else if (string.Equals(a, "--restore", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) restoreDir = args[++i];
                else if (string.Equals(a, "--help", StringComparison.OrdinalIgnoreCase) || a == "-h")
                {
                    AttachConsole(ATTACH_PARENT_PROCESS);
                    Console.WriteLine("ClaudeCodeOptimizerSetup.exe [options]");
                    Console.WriteLine("  (no args)                 Launch interactive Windows GUI Setup Wizard");
                    Console.WriteLine("  --headless                Run automated backup + reset + install + 5-point self-test");
                    Console.WriteLine("  --restore <backup-dir>    Restore a previous wizard-backup-* directory");
                    Console.WriteLine("  --lang <Turkish|English>  Select CLAUDE.md and response language (default: Turkish)");
                    Console.WriteLine("  --no-reset                Install without resetting existing files first");
                    Console.WriteLine("  --no-rtk                  Skip RTK binary setup");
                    Console.WriteLine("  --no-vscode               Skip VS Code settings.json optimization patch");
                    Console.WriteLine("  --target-home <dir>       Override target home directory (for sandbox testing)");
                    return 0;
                }
            }

            if (headless || !string.IsNullOrEmpty(restoreDir))
            {
                AttachConsole(ATTACH_PARENT_PROCESS);
                try
                {
                    if (!string.IsNullOrEmpty(restoreDir))
                    {
                        CoreInstaller.RestoreBackup(restoreDir, targetHome, vsCodeSettings, delegate(string msg)
                        {
                            Console.WriteLine(msg);
                        });
                        return 0;
                    }

                    var opts = new InstallOptions
                    {
                        TargetHome = targetHome,
                        CustomVsCodeSettingsPath = vsCodeSettings,
                        ResetBeforeInstall = reset,
                        InstallRtk = installRtk,
                        SkipRtkDownload = skipRtkDownload,
                        PatchVsCode = patchVsCode,
                        Language = lang,
                        UpdateUserPath = string.IsNullOrEmpty(targetHome)
                    };

                    InstallResult res = CoreInstaller.RunFullSetup(
                        opts,
                        delegate(string msg) { Console.WriteLine(msg); },
                        null);

                    if (!res.Success)
                    {
                        Console.Error.WriteLine("ERROR: " + res.ErrorMessage);
                        return 1;
                    }
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("FATAL: " + ex);
                    return 1;
                }
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WizardForm(targetHome, vsCodeSettings, smokeUi));
            return 0;
        }
    }
}
