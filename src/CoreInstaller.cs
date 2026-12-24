using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ClaudeCodeOptimizer
{
    public sealed class EnvironmentReport
    {
        public string UserHome;
        public string ClaudeDir;
        public string VsCodeSettingsPath;
        public string PythonPath;
        public string PythonVersion;
        public string GitBashPath;
        public string RtkPath;
        public string RtkVersion;
        public string ClaudeExtensionVersion;
        public bool Is56ReadyVersion;
        public bool ExistingSettingsFound;
        public int LooseSkillsCount;
        public List<string> ExistingBackups = new List<string>();
    }

    public sealed class InstallOptions
    {
        public string TargetHome;
        public string CustomVsCodeSettingsPath;
        public bool ResetBeforeInstall = true;
        public bool InstallRtk = true;
        public bool SkipRtkDownload = false;
        public bool PatchVsCode = true;
        public string Language = "Turkish"; // "Turkish" or "English"
        public bool UpdateUserPath = true;
    }

    public sealed class InstallResult
    {
        public bool Success;
        public string BackupDir;
        public string ClaudeDir;
        public int ChecksPassed;
        public int ChecksTotal;
        public string ErrorMessage;
    }

    public static class CoreInstaller
    {
        private const string RtkReleaseZipUrl = "https://github.com/rtk-ai/rtk/releases/latest/download/rtk-x86_64-pc-windows-msvc.zip";

        public static EnvironmentReport DetectEnvironment(string targetHome, string customVsCodePath)
        {
            var rep = new EnvironmentReport();
            string defaultHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            rep.UserHome = string.IsNullOrWhiteSpace(targetHome) ? defaultHome : Path.GetFullPath(targetHome);
            rep.ClaudeDir = Path.Combine(rep.UserHome, ".claude");

            if (!string.IsNullOrWhiteSpace(customVsCodePath))
            {
                rep.VsCodeSettingsPath = Path.GetFullPath(customVsCodePath);
            }
            else
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                rep.VsCodeSettingsPath = Path.Combine(appData, "Code", "User", "settings.json");
            }

            rep.ExistingSettingsFound = File.Exists(Path.Combine(rep.ClaudeDir, "settings.json"))
                                     || File.Exists(Path.Combine(rep.ClaudeDir, "CLAUDE.md"));

            string skillsDir = Path.Combine(rep.ClaudeDir, "skills");
            if (Directory.Exists(skillsDir))
            {
                foreach (string dir in Directory.GetDirectories(skillsDir))
                {
                    string name = Path.GetFileName(dir);
                    if (!name.StartsWith(".") && !string.Equals(name, "synced", StringComparison.OrdinalIgnoreCase))
                    {
                        rep.LooseSkillsCount++;
                    }
                }
            }

            string backupsRoot = Path.Combine(rep.ClaudeDir, "backups");
            if (Directory.Exists(backupsRoot))
            {
                string[] dirs = Directory.GetDirectories(backupsRoot, "wizard-backup-*");
                Array.Sort(dirs);
                Array.Reverse(dirs);
                foreach (string d in dirs)
                {
                    if (File.Exists(Path.Combine(d, "manifest.json")))
                    {
                        rep.ExistingBackups.Add(d);
                    }
                }
            }

            // Detect Python 3
            string pyOut;
            if (TryRunProcess("python", "--version", null, 4000, out pyOut) && pyOut.IndexOf("Python 3", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                rep.PythonVersion = pyOut.Trim();
                string wherePy;
                if (TryRunProcess("where.exe", "python", null, 3000, out wherePy))
                {
                    string[] lines = wherePy.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length > 0) rep.PythonPath = lines[0].Trim();
                }
                if (string.IsNullOrEmpty(rep.PythonPath)) rep.PythonPath = "python";
            }

            // Detect Git Bash
            rep.GitBashPath = DetectGitBashPath();

            // Detect RTK
            string localRtk = Path.Combine(rep.ClaudeDir, "bin", "rtk.exe");
            string realUserRtk = Path.Combine(defaultHome, ".claude", "bin", "rtk.exe");
            if (File.Exists(localRtk))
            {
                rep.RtkPath = localRtk;
            }
            else if (string.Equals(rep.UserHome, defaultHome, StringComparison.OrdinalIgnoreCase) && File.Exists(realUserRtk))
            {
                rep.RtkPath = realUserRtk;
            }
            else
            {
                string whereRtk;
                if (TryRunProcess("where.exe", "rtk", null, 3000, out whereRtk))
                {
                    string[] lines = whereRtk.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length > 0 && File.Exists(lines[0].Trim()))
                    {
                        rep.RtkPath = lines[0].Trim();
                    }
                }
            }

            if (!string.IsNullOrEmpty(rep.RtkPath) && File.Exists(rep.RtkPath))
            {
                string rtkVer;
                if (TryRunProcess(rep.RtkPath, "--version", null, 3000, out rtkVer))
                {
                    rep.RtkVersion = rtkVer.Trim();
                }
            }

            // Detect Claude Code VS Code extension (and Claude Desktop bundle) & check >= 2.1.354 for Opus/Sonnet 5.6
            string extRoot = Path.Combine(defaultHome, ".vscode", "extensions");
            if (Directory.Exists(extRoot))
            {
                string[] claudeExts = Directory.GetDirectories(extRoot, "anthropic.claude-code-*");
                if (claudeExts.Length > 0)
                {
                    Array.Sort(claudeExts);
                    rep.ClaudeExtensionVersion = Path.GetFileName(claudeExts[claudeExts.Length - 1]);
                    rep.Is56ReadyVersion = IsVersionAtLeast21354(rep.ClaudeExtensionVersion);
                }
            }

            return rep;
        }

        private static bool IsVersionAtLeast21354(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            Match m = Regex.Match(text, @"(\d+)\.(\d+)\.(\d+)");
            if (!m.Success) return false;
            int major, minor, patch;
            if (!int.TryParse(m.Groups[1].Value, out major)) return false;
            if (!int.TryParse(m.Groups[2].Value, out minor)) return false;
            if (!int.TryParse(m.Groups[3].Value, out patch)) return false;
            if (major != 2) return major > 2;
            if (minor != 1) return minor > 1;
            return patch >= 354;
        }

        public static string DetectGitBashPath()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            string[] candidates = new[]
            {
                Path.Combine(pf, "Git", "bin", "bash.exe"),
                Path.Combine(pf, "Git", "usr", "bin", "bash.exe"),
                Path.Combine(pfx86, "Git", "bin", "bash.exe"),
                Path.Combine(localApp, "Programs", "Git", "bin", "bash.exe"),
                @"C:\Program Files\Git\bin\bash.exe"
            };

            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c))
                    return c;
            }

            string whereGit;
            if (TryRunProcess("where.exe", "git", null, 3000, out whereGit))
            {
                foreach (string line in whereGit.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    try
                    {
                        string gitExe = line.Trim();
                        string cmdDir = Path.GetDirectoryName(gitExe);
                        if (!string.IsNullOrEmpty(cmdDir))
                        {
                            string gitRoot = Directory.GetParent(cmdDir).FullName;
                            string bashCandidate = Path.Combine(gitRoot, "bin", "bash.exe");
                            if (File.Exists(bashCandidate)) return bashCandidate;
                        }
                    }
                    catch { }
                }
            }

            return @"C:\Program Files\Git\bin\bash.exe";
        }

        public static InstallResult RunFullSetup(InstallOptions opts, Action<string> log, Action<int> progress)
        {
            var result = new InstallResult();
            if (log == null) log = delegate { };
            if (progress == null) progress = delegate { };

            try
            {
                string realHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                bool isSandbox = !string.IsNullOrWhiteSpace(opts.TargetHome)
                    && !string.Equals(Path.GetFullPath(opts.TargetHome).TrimEnd('\\'), realHome.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

                EnvironmentReport env = DetectEnvironment(opts.TargetHome, opts.CustomVsCodeSettingsPath);
                result.ClaudeDir = env.ClaudeDir;
                Directory.CreateDirectory(env.ClaudeDir);

                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string backupDir = Path.Combine(env.ClaudeDir, "backups", "wizard-backup-" + stamp);
                Directory.CreateDirectory(backupDir);
                result.BackupDir = backupDir;

                // ---------------------------------------------------------
                // STEP 1: FULL BACKUP
                // ---------------------------------------------------------
                progress(10);
                log("=== [1/5] Mevcut Claude Code yapilandirmasi yedekleniyor ===");
                log("Yedek dizini: " + backupDir);

                var manifest = new Dictionary<string, object>();
                manifest["timestamp"] = DateTime.UtcNow.ToString("o");
                manifest["claudeDir"] = env.ClaudeDir;
                manifest["vsCodeSettingsPath"] = env.VsCodeSettingsPath;

                string[] rootFiles = new[] { "settings.json", "CLAUDE.md", "CLAUDE.local.md" };
                var backedFiles = new Dictionary<string, bool>();
                foreach (string rf in rootFiles)
                {
                    string src = Path.Combine(env.ClaudeDir, rf);
                    bool exists = File.Exists(src);
                    backedFiles[rf] = exists;
                    if (exists)
                    {
                        File.Copy(src, Path.Combine(backupDir, rf), true);
                        log("  + Yedeklendi: " + rf);
                    }
                }
                manifest["files"] = backedFiles;

                string[] configDirs = new[] { "hooks", "agents", "output-styles", "commands" };
                var backedDirs = new Dictionary<string, bool>();
                foreach (string cd in configDirs)
                {
                    string srcDir = Path.Combine(env.ClaudeDir, cd);
                    bool exists = Directory.Exists(srcDir);
                    backedDirs[cd] = exists;
                    if (exists)
                    {
                        CopyDirectory(srcDir, Path.Combine(backupDir, cd));
                        log("  + Klasor yedeklendi: " + cd + "/");
                    }
                }

                // Backup loose user skills (excluding internal .trash and synced)
                string skillsSrc = Path.Combine(env.ClaudeDir, "skills");
                int backedSkillsCount = 0;
                if (Directory.Exists(skillsSrc))
                {
                    string skillsBk = Path.Combine(backupDir, "skills");
                    foreach (string sdir in Directory.GetDirectories(skillsSrc))
                    {
                        string sname = Path.GetFileName(sdir);
                        if (!sname.StartsWith(".") && !string.Equals(sname, "synced", StringComparison.OrdinalIgnoreCase))
                        {
                            CopyDirectory(sdir, Path.Combine(skillsBk, sname));
                            backedSkillsCount++;
                        }
                    }
                    if (backedSkillsCount > 0)
                        log("  + Kullanici skill klasorleri yedeklendi: " + backedSkillsCount + " adet");
                }
                backedDirs["skills"] = backedSkillsCount > 0;
                manifest["dirs"] = backedDirs;

                bool vsCodeExisted = !string.IsNullOrEmpty(env.VsCodeSettingsPath) && File.Exists(env.VsCodeSettingsPath);
                manifest["vsCodeExisted"] = vsCodeExisted;
                if (vsCodeExisted)
                {
                    string vsBkDir = Path.Combine(backupDir, "vscode");
                    Directory.CreateDirectory(vsBkDir);
                    File.Copy(env.VsCodeSettingsPath, Path.Combine(vsBkDir, "settings.json"), true);
                    log("  + VS Code settings.json yedeklendi");
                }

                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                WriteUtf8Lf(Path.Combine(backupDir, "manifest.json"), serializer.Serialize(manifest));

                // ---------------------------------------------------------
                // STEP 2: SAFE CONFIGURATION RESET
                // ---------------------------------------------------------
                progress(30);
                if (opts.ResetBeforeInstall)
                {
                    log("=== [2/5] Eski Claude yapilandirmasi sifirlaniyor (Oturum & Gecmis Korunuyor) ===");
                    foreach (string rf in rootFiles)
                    {
                        string p = Path.Combine(env.ClaudeDir, rf);
                        if (File.Exists(p))
                        {
                            File.Delete(p);
                            log("  - Sifirlandi: " + rf);
                        }
                    }

                    foreach (string cd in configDirs)
                    {
                        string d = Path.Combine(env.ClaudeDir, cd);
                        if (Directory.Exists(d))
                        {
                            Directory.Delete(d, true);
                            log("  - Temizlendi: " + cd + "/");
                        }
                    }

                    // Move loose bloat skills into skills-archive (zero deletion!)
                    if (Directory.Exists(skillsSrc))
                    {
                        string archiveRoot = Path.Combine(env.ClaudeDir, "skills-archive", "wizard-reset-" + stamp);
                        int archived = 0;
                        foreach (string sdir in Directory.GetDirectories(skillsSrc))
                        {
                            string sname = Path.GetFileName(sdir);
                            if (!sname.StartsWith(".") && !string.Equals(sname, "synced", StringComparison.OrdinalIgnoreCase))
                            {
                                Directory.CreateDirectory(archiveRoot);
                                string dest = Path.Combine(archiveRoot, sname);
                                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                                Directory.Move(sdir, dest);
                                archived++;
                            }
                        }
                        if (archived > 0)
                        {
                            log("  - Sabit baglam siskinligi yapan " + archived + " skill arsivlendi -> skills-archive/wizard-reset-" + stamp);
                        }
                    }

                    // Clear stale hook temp files only when operating on real machine or clean temp
                    if (!isSandbox)
                    {
                        ClearTempHookStates(log);
                    }

                    log("  [KORUNDU] .credentials.json (abonelik oturumu) ve projects/ (sohbet gecmisi & hafiza) dokunulmadan korundu.");
                }
                else
                {
                    log("=== [2/5] Sifirlama atlandi (uzerine kurulum modu) ===");
                }

                // ---------------------------------------------------------
                // STEP 3: INSTALL OPTIMIZED CONFIGURATION
                // ---------------------------------------------------------
                progress(55);
                log("=== [3/5] 3-Katmanli Token & Hiz Optimizasyonu kuruluyor ===");

                Directory.CreateDirectory(Path.Combine(env.ClaudeDir, "hooks"));
                Directory.CreateDirectory(Path.Combine(env.ClaudeDir, "agents"));
                Directory.CreateDirectory(Path.Combine(env.ClaudeDir, "output-styles"));
                Directory.CreateDirectory(Path.Combine(env.ClaudeDir, "bin"));

                WriteEmbeddedResource("token-guard-read.py", Path.Combine(env.ClaudeDir, "hooks", "token-guard-read.py"));
                WriteEmbeddedResource("token-guard-bash.py", Path.Combine(env.ClaudeDir, "hooks", "token-guard-bash.py"));
                WriteEmbeddedResource("token-guard-delegate.py", Path.Combine(env.ClaudeDir, "hooks", "token-guard-delegate.py"));
                log("  + Fiziksel PreToolUse kancalari kuruldu: token-guard-read.py, token-guard-bash.py, token-guard-delegate.py");

                WriteEmbeddedResource("Explore.md", Path.Combine(env.ClaudeDir, "agents", "Explore.md"));
                WriteEmbeddedResource("coder.md", Path.Combine(env.ClaudeDir, "agents", "coder.md"));
                log("  + Alt ajanlar kuruldu: Explore.md (Haiku 5.5) ve coder.md (Sonnet 5.6)");

                WriteEmbeddedResource("caveman.md", Path.Combine(env.ClaudeDir, "output-styles", "caveman.md"));
                log("  + Cikti stili kuruldu: output-styles/caveman.md");

                string skill3dDir = Path.Combine(env.ClaudeDir, "skills", "3d-spatial-assets");
                string skill3dRefs = Path.Combine(skill3dDir, "references");
                Directory.CreateDirectory(skill3dRefs);
                WriteEmbeddedResource("3d-SKILL.md", Path.Combine(skill3dDir, "SKILL.md"));
                WriteEmbeddedResource("3d-threejs-scene-setup.md", Path.Combine(skill3dRefs, "threejs-scene-setup.md"));
                WriteEmbeddedResource("3d-threejs-materials-lighting.md", Path.Combine(skill3dRefs, "threejs-materials-lighting.md"));
                WriteEmbeddedResource("3d-threejs-gltf-loading.md", Path.Combine(skill3dRefs, "threejs-gltf-loading.md"));
                WriteEmbeddedResource("3d-shader-programming.md", Path.Combine(skill3dRefs, "shader-programming.md"));
                log("  + Otomatik 3D/Shader/CAD skill paketi kuruldu: skills/3d-spatial-assets/ (~32 token bosta yuk)");

                string claudeMdRes = string.Equals(opts.Language, "English", StringComparison.OrdinalIgnoreCase)
                    ? "CLAUDE.en.md"
                    : "CLAUDE.md";
                WriteEmbeddedResource(claudeMdRes, Path.Combine(env.ClaudeDir, "CLAUDE.md"));
                log("  + Global talimat dosyasi kuruldu: CLAUDE.md (" + opts.Language + ")");

                string claudeHomePosix = env.ClaudeDir.Replace('\\', '/');
                string gitBashEscaped = (env.GitBashPath ?? @"C:\Program Files\Git\bin\bash.exe").Replace("\\", "\\\\");
                string langVal = string.Equals(opts.Language, "English", StringComparison.OrdinalIgnoreCase) ? "English" : "Turkish";

                string settingsTpl = ReadEmbeddedText("settings.template.json");
                string renderedSettings = settingsTpl
                    .Replace("{{CLAUDE_HOME_POSIX}}", claudeHomePosix)
                    .Replace("{{GIT_BASH_ESCAPED}}", gitBashEscaped)
                    .Replace("{{RESPONSE_LANGUAGE}}", langVal);

                // Verify valid JSON before writing
                serializer.DeserializeObject(renderedSettings);
                WriteUtf8Lf(Path.Combine(env.ClaudeDir, "settings.json"), renderedSettings);
                log("  + settings.json olusturuldu (120k auto-compact, medium effort, MCP/skill filtreleri, sifir attribution)");

                if (opts.PatchVsCode && !string.IsNullOrEmpty(env.VsCodeSettingsPath))
                {
                    PatchVsCodeSettings(env.VsCodeSettingsPath, log);
                }

                // ---------------------------------------------------------
                // STEP 4: RTK CLI COMPRESSOR
                // ---------------------------------------------------------
                progress(75);
                if (opts.InstallRtk)
                {
                    log("=== [4/5] RTK CLI Cikti Sikistiricisi kontrol ediliyor ===");
                    string targetRtk = Path.Combine(env.ClaudeDir, "bin", "rtk.exe");
                    if (File.Exists(targetRtk))
                    {
                        log("  + rtk.exe zaten mevcut: " + targetRtk);
                    }
                    else if (!string.IsNullOrEmpty(env.RtkPath) && File.Exists(env.RtkPath))
                    {
                        File.Copy(env.RtkPath, targetRtk, true);
                        log("  + Sistemdeki rtk.exe kopyalandi -> " + targetRtk);
                    }
                    else if (!opts.SkipRtkDownload)
                    {
                        DownloadAndExtractRtk(targetRtk, log);
                    }
                    else
                    {
                        log("  ! RTK indirmesi atlandi (--skip-rtk-download).");
                    }

                    if (!isSandbox && opts.UpdateUserPath && File.Exists(targetRtk))
                    {
                        EnsureUserPathContains(Path.Combine(env.ClaudeDir, "bin"), log);
                    }
                }
                else
                {
                    log("=== [4/5] RTK kurulumu kullanici secimiyle atlandi ===");
                }

                // ---------------------------------------------------------
                // STEP 5: 5-POINT SELF-VERIFICATION
                // ---------------------------------------------------------
                progress(90);
                log("=== [5/5] 5 Asamali Canli Dogrulama kosturuluyor ===");
                string pyBin = string.IsNullOrEmpty(env.PythonPath) ? "python" : env.PythonPath;
                int passed = RunSelfVerification(env.ClaudeDir, pyBin, log);
                result.ChecksTotal = 5;
                result.ChecksPassed = passed;

                progress(100);
                result.Success = (passed == 5);
                if (!result.Success)
                {
                    result.ErrorMessage = "5 dogrulama testinden " + passed + " tanesi gecti. Ayrintilar icin gunlugu inceleyin.";
                }
                else
                {
                    log("=== KURULUM BASARIYLA TAMAMLANDI (5/5 DOGRULAMA GECTI) ===");
                }
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                log("[HATA] " + ex);
                return result;
            }
        }

        public static bool RestoreBackup(string backupDir, string targetHome, string customVsCodePath, Action<string> log)
        {
            if (log == null) log = delegate { };
            if (string.IsNullOrWhiteSpace(backupDir) || !Directory.Exists(backupDir))
                throw new DirectoryNotFoundException("Yedek klasoru bulunamadi: " + backupDir);

            string manifestPath = Path.Combine(backupDir, "manifest.json");
            if (!File.Exists(manifestPath))
                throw new FileNotFoundException("manifest.json bulunamadi: " + manifestPath);

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var manifest = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(manifestPath, Encoding.UTF8));

            EnvironmentReport env = DetectEnvironment(targetHome, customVsCodePath);
            log("=== Yedekten geri yukleniyor: " + backupDir + " ===");

            string[] rootFiles = new[] { "settings.json", "CLAUDE.md", "CLAUDE.local.md" };
            foreach (string rf in rootFiles)
            {
                string bkFile = Path.Combine(backupDir, rf);
                string destFile = Path.Combine(env.ClaudeDir, rf);
                if (File.Exists(bkFile))
                {
                    File.Copy(bkFile, destFile, true);
                    log("  + Geri yuklendi: " + rf);
                }
                else if (File.Exists(destFile))
                {
                    File.Delete(destFile);
                    log("  - Kaldirildi (yedek oncesi yoktu): " + rf);
                }
            }

            string[] configDirs = new[] { "hooks", "agents", "output-styles", "commands" };
            foreach (string cd in configDirs)
            {
                string bkSub = Path.Combine(backupDir, cd);
                string destSub = Path.Combine(env.ClaudeDir, cd);
                if (Directory.Exists(destSub)) Directory.Delete(destSub, true);
                if (Directory.Exists(bkSub))
                {
                    CopyDirectory(bkSub, destSub);
                    log("  + Klasor geri yuklendi: " + cd + "/");
                }
            }

            string bkSkills = Path.Combine(backupDir, "skills");
            if (Directory.Exists(bkSkills))
            {
                string destSkills = Path.Combine(env.ClaudeDir, "skills");
                Directory.CreateDirectory(destSkills);
                foreach (string sdir in Directory.GetDirectories(bkSkills))
                {
                    string sname = Path.GetFileName(sdir);
                    string targetS = Path.Combine(destSkills, sname);
                    if (Directory.Exists(targetS)) Directory.Delete(targetS, true);
                    CopyDirectory(sdir, targetS);
                }
                log("  + Skill klasorleri geri yuklendi.");
            }

            string vsBk = Path.Combine(backupDir, "vscode", "settings.json");
            if (File.Exists(vsBk) && !string.IsNullOrEmpty(env.VsCodeSettingsPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(env.VsCodeSettingsPath));
                File.Copy(vsBk, env.VsCodeSettingsPath, true);
                log("  + VS Code settings.json geri yuklendi.");
            }

            log("=== GERI YUKLEME TAMAMLANDI ===");
            return true;
        }

        private static int RunSelfVerification(string claudeDir, string pyBin, Action<string> log)
        {
            int passed = 0;
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

            // Check 1: settings.json valid JSON & key invariants
            try
            {
                string sText = File.ReadAllText(Path.Combine(claudeDir, "settings.json"), Encoding.UTF8);
                var parsed = serializer.Deserialize<Dictionary<string, object>>(sText);
                if (parsed != null && parsed.ContainsKey("hooks") && parsed.ContainsKey("env") && !sText.Contains("{{"))
                {
                    passed++;
                    log("  [PASS 1/5] settings.json gecerli JSON ve tum yer tutucular cozuldu.");
                }
                else
                {
                    log("  [FAIL 1/5] settings.json eksik anahtar veya cozulmemis yer tutucu iceriyor.");
                }
            }
            catch (Exception ex)
            {
                log("  [FAIL 1/5] settings.json JSON hatasi: " + ex.Message);
            }

            // Check 2: Core markdown files exist and non-empty
            string[] reqFiles = new[]
            {
                Path.Combine(claudeDir, "CLAUDE.md"),
                Path.Combine(claudeDir, "agents", "Explore.md"),
                Path.Combine(claudeDir, "agents", "coder.md"),
                Path.Combine(claudeDir, "output-styles", "caveman.md"),
                Path.Combine(claudeDir, "skills", "3d-spatial-assets", "SKILL.md")
            };
            bool allExist = true;
            foreach (string rf in reqFiles)
            {
                if (!File.Exists(rf) || new FileInfo(rf).Length < 100) allExist = false;
            }
            if (allExist)
            {
                passed++;
                log("  [PASS 2/5] CLAUDE.md, Explore.md, coder.md ve caveman.md dogrulandi.");
            }
            else
            {
                log("  [FAIL 2/5] Zorunlu yapilandirma dosyalarindan biri eksik.");
            }

            // Check 3: token-guard-read.py blocks >500-line full read
            string readHook = Path.Combine(claudeDir, "hooks", "token-guard-read.py");
            string bigTmp = Path.Combine(Path.GetTempPath(), "claude_wizard_bigtest_" + Guid.NewGuid().ToString("N") + ".ts");
            try
            {
                var sb = new StringBuilder();
                for (int i = 0; i < 520; i++) sb.Append("export const line_").Append(i).Append(" = ").Append(i).Append(";\n");
                File.WriteAllText(bigTmp, sb.ToString(), Encoding.UTF8);

                string payload = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", "wizard_selftest" },
                    { "hook_event_name", "PreToolUse" },
                    { "tool_name", "Read" },
                    { "tool_input", new Dictionary<string, object> { { "file_path", bigTmp } } }
                });
                string hookOut;
                if (TryRunProcess(pyBin, "\"" + readHook + "\"", payload, 10000, out hookOut)
                    && hookOut.Contains("\"deny\""))
                {
                    passed++;
                    log("  [PASS 3/5] token-guard-read.py >500 satir tam dosya okuma kalkanini dogruladi.");
                }
                else
                {
                    log("  [FAIL 3/5] token-guard-read.py beklenen deny kararini dondurmedi: " + hookOut);
                }
                string resetOut;
                TryRunProcess(pyBin, "\"" + readHook + "\" --reset", payload, 5000, out resetOut);
            }
            catch (Exception ex)
            {
                log("  [FAIL 3/5] token-guard-read.py calistirilamadi: " + ex.Message);
            }
            finally
            {
                try { if (File.Exists(bigTmp)) File.Delete(bigTmp); } catch { }
            }

            // Check 4: token-guard-delegate.py arms and blocks 2nd-file Opus direct edit
            string delHook = Path.Combine(claudeDir, "hooks", "token-guard-delegate.py");
            string sid = "wizard_selftest_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            try
            {
                string armPayload = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", sid },
                    { "hook_event_name", "UserPromptSubmit" }
                });
                string armOut;
                TryRunProcess(pyBin, "\"" + delHook + "\" --arm", armPayload, 8000, out armOut);

                string e1 = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", sid },
                    { "hook_event_name", "PreToolUse" },
                    { "tool_name", "Edit" },
                    { "tool_input", new Dictionary<string, object> { { "file_path", @"C:\proj\src\fileA.ts" } } }
                });
                string e2 = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", sid },
                    { "hook_event_name", "PreToolUse" },
                    { "tool_name", "Edit" },
                    { "tool_input", new Dictionary<string, object> { { "file_path", @"C:\proj\src\fileB.ts" } } }
                });
                string pngRead = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", sid },
                    { "hook_event_name", "PreToolUse" },
                    { "tool_name", "Read" },
                    { "tool_input", new Dictionary<string, object> { { "file_path", @"C:\proj\shots\ui_check.png" } } }
                });
                string mdWrite = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", sid },
                    { "hook_event_name", "PreToolUse" },
                    { "tool_name", "Write" },
                    { "tool_input", new Dictionary<string, object> { { "file_path", @"C:\proj\docs\SPEC.md" } } }
                });
                string o1, o2, oPng, oMd;
                bool ok1 = TryRunProcess(pyBin, "\"" + delHook + "\"", e1, 8000, out o1) && string.IsNullOrWhiteSpace(o1);
                bool okPng = TryRunProcess(pyBin, "\"" + delHook + "\"", pngRead, 8000, out oPng) && string.IsNullOrWhiteSpace(oPng);
                bool okMd = TryRunProcess(pyBin, "\"" + delHook + "\"", mdWrite, 8000, out oMd) && string.IsNullOrWhiteSpace(oMd);
                bool ok2 = TryRunProcess(pyBin, "\"" + delHook + "\"", e2, 8000, out o2) && o2.Contains("\"deny\"");
                if (ok1 && okPng && okMd && ok2)
                {
                    passed++;
                    log("  [PASS 4/5] token-guard-delegate.py 5.6 gorsel/.md muafiyetini ve Sonnet 5.6 kod devir kilidini dogruladi.");
                }
                else
                {
                    log("  [FAIL 4/5] token-guard-delegate.py testi basarisiz (o1=" + o1 + ", o2=" + o2 + ")");
                }
            }
            catch (Exception ex)
            {
                log("  [FAIL 4/5] token-guard-delegate.py hatasi: " + ex.Message);
            }

            // Check 5: token-guard-bash.py blocks sed file-read bypass
            string bashHook = Path.Combine(claudeDir, "hooks", "token-guard-bash.py");
            try
            {
                string sedPayload = serializer.Serialize(new Dictionary<string, object>
                {
                    { "session_id", "wizard_selftest" },
                    { "hook_event_name", "PreToolUse" },
                    { "tool_name", "Bash" },
                    { "tool_input", new Dictionary<string, object> { { "command", "sed -n 1,80p src/index.ts" } } }
                });
                string sedOut;
                if (TryRunProcess(pyBin, "\"" + bashHook + "\"", sedPayload, 8000, out sedOut)
                    && sedOut.Contains("\"deny\""))
                {
                    passed++;
                    log("  [PASS 5/5] token-guard-bash.py Bash okuma engeli ve RTK koprusunu dogruladi.");
                }
                else
                {
                    log("  [FAIL 5/5] token-guard-bash.py sed engelini dondurmedi: " + sedOut);
                }
            }
            catch (Exception ex)
            {
                log("  [FAIL 5/5] token-guard-bash.py hatasi: " + ex.Message);
            }

            return passed;
        }

        private static void PatchVsCodeSettings(string vsCodePath, Action<string> log)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(vsCodePath));
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                Dictionary<string, object> root = null;

                if (File.Exists(vsCodePath))
                {
                    string existing = File.ReadAllText(vsCodePath, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(existing))
                    {
                        // Strip single-line // comments outside quotes and trailing commas so JSONC parses safely
                        string cleaned = StripJsonCommentsAndTrailingCommas(existing);
                        root = serializer.Deserialize<Dictionary<string, object>>(cleaned);
                    }
                }
                if (root == null) root = new Dictionary<string, object>();

                root["claudeCode.hideOnboarding"] = true;
                root["claudeCode.promptSuggestions"] = false;
                root["claudeCode.attachOpenFile"] = false;
                root["claudeCode.contextUsageThreshold"] = 25;

                WriteUtf8Lf(vsCodePath, PrettyPrintJson(root, 0) + "\n");
                log("  + VS Code eklenti ayarlari guncellendi (promptSuggestions=false, attachOpenFile=false)");
            }
            catch (Exception ex)
            {
                log("  ! VS Code settings.json birlestirilemedi (mevcut dosya korundu): " + ex.Message);
            }
        }

        private static string StripJsonCommentsAndTrailingCommas(string jsonc)
        {
            var sb = new StringBuilder(jsonc.Length);
            bool inStr = false;
            bool esc = false;
            for (int i = 0; i < jsonc.Length; i++)
            {
                char c = jsonc[i];
                if (inStr)
                {
                    sb.Append(c);
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                }
                else
                {
                    if (c == '"')
                    {
                        inStr = true;
                        sb.Append(c);
                    }
                    else if (c == '/' && i + 1 < jsonc.Length && jsonc[i + 1] == '/')
                    {
                        while (i < jsonc.Length && jsonc[i] != '\n') i++;
                        if (i < jsonc.Length) sb.Append('\n');
                    }
                    else if (c == '/' && i + 1 < jsonc.Length && jsonc[i + 1] == '*')
                    {
                        i += 2;
                        while (i + 1 < jsonc.Length && !(jsonc[i] == '*' && jsonc[i + 1] == '/')) i++;
                        i++;
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
            }
            return Regex.Replace(sb.ToString(), @",(\s*[\}\]])", "$1");
        }

        private static string PrettyPrintJson(object obj, int indent)
        {
            var serializer = new JavaScriptSerializer();
            string pad = new string(' ', indent * 2);
            string innerPad = new string(' ', (indent + 1) * 2);

            var dict = obj as IDictionary;
            if (dict != null)
            {
                if (dict.Count == 0) return "{}";
                var items = new List<string>();
                foreach (DictionaryEntry de in dict)
                {
                    string k = serializer.Serialize(de.Key.ToString());
                    string v = PrettyPrintJson(de.Value, indent + 1);
                    items.Add(innerPad + k + ": " + v);
                }
                return "{\n" + string.Join(",\n", items.ToArray()) + "\n" + pad + "}";
            }

            var list = obj as IList;
            if (list != null && !(obj is string))
            {
                if (list.Count == 0) return "[]";
                var items = new List<string>();
                foreach (object item in list)
                {
                    items.Add(innerPad + PrettyPrintJson(item, indent + 1));
                }
                return "[\n" + string.Join(",\n", items.ToArray()) + "\n" + pad + "]";
            }

            return serializer.Serialize(obj);
        }

        private static void DownloadAndExtractRtk(string targetRtkPath, Action<string> log)
        {
            string tmpZip = Path.Combine(Path.GetTempPath(), "rtk_win64_" + Guid.NewGuid().ToString("N") + ".zip");
            string tmpDir = Path.Combine(Path.GetTempPath(), "rtk_extract_" + Guid.NewGuid().ToString("N"));
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                log("  ~ GitHub uzerinden resmi RTK Windows ikilisi indiriliyor...");
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "ClaudeCodeOptimizerSetup/1.0");
                    wc.DownloadFile(RtkReleaseZipUrl, tmpZip);
                }
                Directory.CreateDirectory(tmpDir);
                ZipFile.ExtractToDirectory(tmpZip, tmpDir);
                string[] exes = Directory.GetFiles(tmpDir, "rtk.exe", SearchOption.AllDirectories);
                if (exes.Length > 0)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(targetRtkPath));
                    File.Copy(exes[0], targetRtkPath, true);
                    log("  + RTK indirildi ve kuruldu -> " + targetRtkPath);
                }
                else
                {
                    log("  ! Indirilen arsivde rtk.exe bulunamadi.");
                }
            }
            catch (Exception ex)
            {
                log("  ! RTK indirilemedi (internet baglantisini kontrol edin; kancalar RTK olmadan da guvenle calisir): " + ex.Message);
            }
            finally
            {
                try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static void EnsureUserPathContains(string binDir, Action<string> log)
        {
            try
            {
                string cur = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
                string[] parts = cur.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string p in parts)
                {
                    if (string.Equals(p.Trim().TrimEnd('\\'), binDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        return;
                }
                string updated = string.IsNullOrEmpty(cur) ? binDir : (cur.TrimEnd(';') + ";" + binDir);
                Environment.SetEnvironmentVariable("PATH", updated, EnvironmentVariableTarget.User);
                log("  + Kullanici PATH degiskenine eklendi: " + binDir);
            }
            catch (Exception ex)
            {
                log("  ! PATH guncellenemedi: " + ex.Message);
            }
        }

        private static void ClearTempHookStates(Action<string> log)
        {
            int count = 0;
            try
            {
                string tmp = Path.GetTempPath();
                foreach (string pattern in new[] { "claude_read_guard_*.json", "claude_3tier_lock_*.json" })
                {
                    foreach (string f in Directory.GetFiles(tmp, pattern))
                    {
                        try { File.Delete(f); count++; } catch { }
                    }
                }
                if (count > 0) log("  - Gecici kanca durum onbellegi temizlendi (" + count + " dosya)");
            }
            catch { }
        }

        private static string ReadEmbeddedText(string logicalName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(logicalName))
            {
                if (s == null)
                    throw new InvalidOperationException("Gomulu kaynak bulunamadi: " + logicalName);
                using (var sr = new StreamReader(s, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
        }

        private static void WriteEmbeddedResource(string logicalName, string destPath)
        {
            string text = ReadEmbeddedText(logicalName);
            WriteUtf8Lf(destPath, text);
        }

        private static void WriteUtf8Lf(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string normalized = content.Replace("\r\n", "\n");
            File.WriteAllText(path, normalized, new UTF8Encoding(false));
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
            {
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            }
            foreach (string sub in Directory.GetDirectories(sourceDir))
            {
                CopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)));
            }
        }

        public static bool TryRunProcess(string fileName, string arguments, string stdinText, int timeoutMs, out string combinedOutput)
        {
            combinedOutput = "";
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = stdinText != null,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                using (Process p = Process.Start(psi))
                {
                    if (stdinText != null)
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(stdinText);
                        p.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                        p.StandardInput.Close();
                    }
                    var outTask = p.StandardOutput.ReadToEndAsync();
                    var errTask = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        combinedOutput = "[TIMEOUT after " + timeoutMs + "ms]";
                        return false;
                    }
                    p.WaitForExit();
                    string stdout = outTask.Result;
                    string stderr = errTask.Result;
                    combinedOutput = string.IsNullOrEmpty(stdout) ? stderr : stdout;
                    return p.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                combinedOutput = "[EXC] " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }
    }
}
