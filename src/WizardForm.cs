using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ClaudeCodeOptimizer
{
    public sealed class WizardForm : Form
    {
        private readonly Color BgDark = Color.FromArgb(15, 23, 42);
        private readonly Color BgSidebar = Color.FromArgb(11, 17, 32);
        private readonly Color BgCard = Color.FromArgb(30, 41, 59);
        private readonly Color AccentBlue = Color.FromArgb(56, 189, 248);
        private readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private readonly string _targetHomeOverride;
        private readonly string _vsCodeOverride;
        private readonly bool _smokeTestMode;

        private EnvironmentReport _env;
        private InstallResult _lastResult;
        private int _stepIndex = 0;
        private bool _isInstalling = false;

        private Label[] _stepLabels;
        private Panel _contentHost;
        private Panel[] _pages;

        private Button _btnBack;
        private Button _btnNext;
        private Button _btnRestore;

        // Page 1 controls
        private Label _lblEnvSummary;

        // Page 2 controls
        private CheckBox _chkReset;
        private CheckBox _chkInstallRtk;
        private CheckBox _chkPatchVsCode;
        private ComboBox _cmbLang;

        // Page 3 controls
        private ProgressBar _progressBar;
        private TextBox _txtLog;

        // Page 4 controls
        private Label _lblFinishHeadline;
        private Label _lblFinishDetails;

        public WizardForm(string targetHomeOverride, string vsCodeOverride, bool smokeTestMode)
        {
            _targetHomeOverride = targetHomeOverride;
            _vsCodeOverride = vsCodeOverride;
            _smokeTestMode = smokeTestMode;

            Text = "Claude Code Token & Speed Optimizer — Setup Wizard v1.1.1 (Opus & Sonnet 5.6 + 3D Ready)";
            ClientSize = new Size(880, 560);
            MinimumSize = new Size(860, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;

            BuildLayout();
            RefreshEnvironment();
            ShowStep(0);

            if (_smokeTestMode)
            {
                var t = new System.Windows.Forms.Timer { Interval = 450 };
                t.Tick += delegate
                {
                    t.Stop();
                    ShowStep(1);
                    Application.DoEvents();
                    Close();
                };
                t.Start();
            }
        }

        private void BuildLayout()
        {
            // Left Sidebar
            var sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 240,
                BackColor = BgSidebar,
                Padding = new Padding(22, 26, 18, 22)
            };

            var lblBrand = new Label
            {
                Text = "CLAUDE CODE\nOPTIMIZER",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = AccentBlue,
                AutoSize = true,
                Location = new Point(22, 24)
            };
            sidebar.Controls.Add(lblBrand);

            var lblSub = new Label
            {
                Text = "3-Tier Architecture & Quota Shield",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(22, 78)
            };
            sidebar.Controls.Add(lblSub);

            string[] titles = new[]
            {
                "1. Sistem Kontrolu",
                "2. Sifirlama & Ayarlar",
                "3. Yedekleme & Kurulum",
                "4. Dogrulama & Ozet"
            };
            _stepLabels = new Label[titles.Length];
            for (int i = 0; i < titles.Length; i++)
            {
                var l = new Label
                {
                    Text = titles[i],
                    Font = new Font("Segoe UI", 10f, FontStyle.Regular),
                    ForeColor = TextMuted,
                    AutoSize = false,
                    Size = new Size(200, 34),
                    Location = new Point(22, 130 + i * 42),
                    TextAlign = ContentAlignment.MiddleLeft
                };
                _stepLabels[i] = l;
                sidebar.Controls.Add(l);
            }

            _btnRestore = CreateStyledButton("Yedekten Geri Yukle...", Color.FromArgb(51, 65, 85), TextPrimary, 196, 36);
            _btnRestore.Location = new Point(22, 498);
            _btnRestore.Click += OnRestoreClicked;
            sidebar.Controls.Add(_btnRestore);

            // Bottom Footer Bar
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 66,
                BackColor = Color.FromArgb(19, 28, 49)
            };

            _btnBack = CreateStyledButton("< Geri", Color.FromArgb(51, 65, 85), TextPrimary, 115, 38);
            _btnBack.Location = new Point(365, 14);
            _btnBack.Click += delegate { if (!_isInstalling && _stepIndex > 0) ShowStep(_stepIndex - 1); };
            footer.Controls.Add(_btnBack);

            _btnNext = CreateStyledButton("Ileri >", AccentBlue, Color.FromArgb(11, 17, 32), 165, 38);
            _btnNext.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _btnNext.Location = new Point(492, 14);
            _btnNext.Click += OnNextClicked;
            footer.Controls.Add(_btnNext);

            // Main Content Host
            _contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgDark,
                Padding = new Padding(28, 24, 28, 16)
            };

            Controls.Add(_contentHost);
            Controls.Add(footer);
            Controls.Add(sidebar);

            _pages = new Panel[]
            {
                BuildPage1(),
                BuildPage2(),
                BuildPage3(),
                BuildPage4()
            };
            foreach (Panel p in _pages)
            {
                p.Dock = DockStyle.Fill;
                p.Visible = false;
                _contentHost.Controls.Add(p);
            }
        }

        private Panel BuildPage1()
        {
            var p = new Panel { BackColor = BgDark };

            p.Controls.Add(CreateHeading("Sistem Denetimi & Mimari Ozet", 0));
            p.Controls.Add(CreateSubheading(
                "Bu sihirbaz mevcut Claude Code ayarlarinizi tam yedekler, eski siskinligi guvenle sifirlar (giris bilgilerinizi ve sohbet gecmisinizi korur) ve dogrulanmis 3-katmanli kota koruma mimarisini kurar.", 36));

            var archCard = CreateCard(12, 92, 584, 154);
            var lblArch = new Label
            {
                Location = new Point(16, 14),
                Size = new Size(552, 128),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.25f),
                Text =
                    "• 3-Katmanli 5.6 Mimari: Opus 5.6 (Mimari, Gorsel Zeka & Derin Sentez) -> Sonnet 5.6 (coder) -> Haiku 5.5 (Explore)\n" +
                    "• 5.6 Tam Yetenek & 3D Kilidi Acik: .png/.pdf gorseller, 3D/Shader/CAD dosyalari ve .md analizler Opus 5.6'da serbesttir\n" +
                    "• 120k Baglam Kalkani: 1M pencerede 750k'ya sisme riskini ~120k tavanda keser (~4-5x kota verimi, 12k dilim tavan)\n" +
                    "• Izole Ajan Okuma Onbellegi: Ana oturum okumalari alt ajanlari (Sonnet 5.6) asla yanlis bloklamaz\n" +
                    "• Graphify MCP & Auto-Mode Uyumu: Yapisal kod grafigi hazir; Auto Mode cift-tur hatasi (%100 sifir surtunme)"
            };
            archCard.Controls.Add(lblArch);
            p.Controls.Add(archCard);

            var envCard = CreateCard(12, 260, 584, 198);
            _lblEnvSummary = new Label
            {
                Location = new Point(16, 14),
                Size = new Size(552, 170),
                ForeColor = TextPrimary,
                Font = new Font("Consolas", 9.25f)
            };
            envCard.Controls.Add(_lblEnvSummary);
            p.Controls.Add(envCard);

            return p;
        }

        private Panel BuildPage2()
        {
            var p = new Panel { BackColor = BgDark };
            p.Controls.Add(CreateHeading("Sifirlama & Kurulum Secenekleri", 0));
            p.Controls.Add(CreateSubheading(
                "Kurulumdan once ~/.claude/backups/ altina zaman damgali tam yedek otomatik alinir.", 36));

            var card = CreateCard(12, 86, 584, 360);

            var chkBackup = new CheckBox
            {
                Text = "Tam yedek al (~/.claude/backups/wizard-backup-*) [Zorunlu Guvenlik Kurali]",
                Checked = true,
                Enabled = false,
                AutoSize = true,
                Location = new Point(18, 22),
                ForeColor = AccentGreen
            };
            card.Controls.Add(chkBackup);

            _chkReset = new CheckBox
            {
                Text = "Eski Claude yapilandirmasini sifirla ve kullanilmayan skill siskinligini arsivle",
                Checked = true,
                AutoSize = true,
                Location = new Point(18, 64),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold)
            };
            card.Controls.Add(_chkReset);

            var lblResetNote = new Label
            {
                Text = "Not: Abonelik oturumunuz (.credentials.json) ve tum proje sohbet gecmisiniz (projects/ & memory/) %100 korunur; hicbir dosya kalici silinmez.",
                Location = new Point(40, 90),
                Size = new Size(524, 38),
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.75f)
            };
            card.Controls.Add(lblResetNote);

            _chkInstallRtk = new CheckBox
            {
                Text = "RTK CLI cikti sikistiricisini (rtk.exe) kur ve kullanici PATH degiskenine ekle",
                Checked = true,
                AutoSize = true,
                Location = new Point(18, 144),
                ForeColor = TextPrimary
            };
            card.Controls.Add(_chkInstallRtk);

            _chkPatchVsCode = new CheckBox
            {
                Text = "VS Code Claude Code eklenti ayarlarini optimize et (mevcut ayarlariniz korunur)",
                Checked = true,
                AutoSize = true,
                Location = new Point(18, 184),
                ForeColor = TextPrimary
            };
            card.Controls.Add(_chkPatchVsCode);

            var lblLang = new Label
            {
                Text = "Claude Yanit ve Global CLAUDE.md Dili:",
                Location = new Point(18, 236),
                AutoSize = true,
                ForeColor = TextPrimary
            };
            card.Controls.Add(lblLang);

            _cmbLang = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(290, 232),
                Width = 220,
                BackColor = BgDark,
                ForeColor = TextPrimary
            };
            _cmbLang.Items.Add("Turkish (Turkce - Varsayilan)");
            _cmbLang.Items.Add("English");
            _cmbLang.SelectedIndex = 0;
            card.Controls.Add(_cmbLang);

            var lblWarn = new Label
            {
                Text = "Ipucu: Su an acik bir Claude Code sekmesi varsa kancalar (hooks) ve alt ajanlar aninda devreye girer; yeni CLAUDE.md ve ortam degiskenleri ise bir sonraki yeni oturumda tam yuklenir.",
                Location = new Point(18, 286),
                Size = new Size(544, 54),
                ForeColor = AccentAmber,
                Font = new Font("Segoe UI", 8.75f)
            };
            card.Controls.Add(lblWarn);

            p.Controls.Add(card);
            return p;
        }

        private Panel BuildPage3()
        {
            var p = new Panel { BackColor = BgDark };
            p.Controls.Add(CreateHeading("Yedekleme, Sifirlama ve Kurulum Gunlugu", 0));
            p.Controls.Add(CreateSubheading("Islem adimlari ve 5 asamali canli kanca testleri asagida anlik yurutuluyor.", 36));

            _progressBar = new ProgressBar
            {
                Location = new Point(12, 82),
                Size = new Size(584, 22),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            p.Controls.Add(_progressBar);

            _txtLog = new TextBox
            {
                Location = new Point(12, 118),
                Size = new Size(584, 338),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(9, 13, 24),
                ForeColor = Color.FromArgb(203, 213, 225),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };
            p.Controls.Add(_txtLog);
            return p;
        }

        private Panel BuildPage4()
        {
            var p = new Panel { BackColor = BgDark };
            _lblFinishHeadline = CreateHeading("Kurulum Tamamlandi!", 0);
            p.Controls.Add(_lblFinishHeadline);

            var card = CreateCard(12, 56, 584, 320);
            _lblFinishDetails = new Label
            {
                Location = new Point(18, 18),
                Size = new Size(548, 284),
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.5f)
            };
            card.Controls.Add(_lblFinishDetails);
            p.Controls.Add(card);

            var btnOpenClaude = CreateStyledButton("~/.claude Klasorunu Ac", Color.FromArgb(51, 65, 85), TextPrimary, 190, 38);
            btnOpenClaude.Location = new Point(12, 396);
            btnOpenClaude.Click += delegate
            {
                if (_lastResult != null && Directory.Exists(_lastResult.ClaudeDir))
                    Process.Start("explorer.exe", _lastResult.ClaudeDir);
            };
            p.Controls.Add(btnOpenClaude);

            var btnOpenBackup = CreateStyledButton("Alinan Yedegi Ac", Color.FromArgb(51, 65, 85), TextPrimary, 190, 38);
            btnOpenBackup.Location = new Point(214, 396);
            btnOpenBackup.Click += delegate
            {
                if (_lastResult != null && Directory.Exists(_lastResult.BackupDir))
                    Process.Start("explorer.exe", _lastResult.BackupDir);
            };
            p.Controls.Add(btnOpenBackup);

            return p;
        }

        private void RefreshEnvironment()
        {
            _env = CoreInstaller.DetectEnvironment(_targetHomeOverride, _vsCodeOverride);
            string pyStatus = string.IsNullOrEmpty(_env.PythonVersion) ? "[EKSIK - Python 3 gerekli]" : ("[OK] " + _env.PythonVersion);
            string bashStatus = File.Exists(_env.GitBashPath) ? ("[OK] " + _env.GitBashPath) : ("[VARSAYILAN] " + _env.GitBashPath);
            string rtkStatus = string.IsNullOrEmpty(_env.RtkVersion) ? "[Kurulumda indirilecek]" : ("[OK] " + _env.RtkVersion);
            string extStatus;
            if (string.IsNullOrEmpty(_env.ClaudeExtensionVersion))
            {
                extStatus = "[CLI veya bulunamadi — 2.1.354+ onerilir]";
            }
            else if (_env.Is56ReadyVersion)
            {
                extStatus = "[OK - 5.6 Hazir] " + _env.ClaudeExtensionVersion;
            }
            else
            {
                extStatus = "[GUNCELLE: 2.1.354+ ile 5.6 acilir] " + _env.ClaudeExtensionVersion;
            }

            _lblEnvSummary.Text =
                "Hedef Klasor  : " + _env.ClaudeDir + "\n" +
                "Python 3      : " + pyStatus + "\n" +
                "Git Bash      : " + bashStatus + "\n" +
                "RTK CLI       : " + rtkStatus + "\n" +
                "Claude Surumu : " + extStatus + "\n" +
                "Mevcut Ayar   : " + (_env.ExistingSettingsFound ? "Bulundu (yedeklenip sifirlanacak)" : "Temiz kurulum") +
                " | Gevsek Skill: " + _env.LooseSkillsCount + " adet\n" +
                "Onceki Yedek  : " + _env.ExistingBackups.Count + " adet geri yuklenebilir yedek mevcut";

            _btnRestore.Enabled = !_isInstalling && _env.ExistingBackups.Count > 0;
        }

        private void ShowStep(int idx)
        {
            _stepIndex = idx;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = (i == idx);
                if (i == idx)
                {
                    _stepLabels[i].ForeColor = AccentBlue;
                    _stepLabels[i].Font = new Font("Segoe UI", 10f, FontStyle.Bold);
                }
                else if (i < idx)
                {
                    _stepLabels[i].ForeColor = AccentGreen;
                    _stepLabels[i].Font = new Font("Segoe UI", 10f, FontStyle.Regular);
                }
                else
                {
                    _stepLabels[i].ForeColor = TextMuted;
                    _stepLabels[i].Font = new Font("Segoe UI", 10f, FontStyle.Regular);
                }
            }

            _btnBack.Enabled = !_isInstalling && idx == 1;
            if (idx == 0)
            {
                _btnNext.Text = "Ileri >";
                _btnNext.Enabled = true;
            }
            else if (idx == 1)
            {
                _btnNext.Text = "Yedekle, Sifirla ve Kur";
                _btnNext.Enabled = true;
            }
            else if (idx == 2)
            {
                _btnNext.Text = _isInstalling ? "Kuruluyor..." : "Sonucu Gor >";
                _btnNext.Enabled = !_isInstalling;
            }
            else if (idx == 3)
            {
                _btnNext.Text = "Kapat";
                _btnNext.Enabled = true;
            }
        }

        private void OnNextClicked(object sender, EventArgs e)
        {
            if (_stepIndex == 0)
            {
                RefreshEnvironment();
                if (string.IsNullOrEmpty(_env.PythonVersion))
                {
                    DialogResult dr = MessageBox.Show(
                        "Sistem PATH uzerinde Python 3 bulunamadi. Fiziksel token-guard kancalari (hooks) Python 3 gerektirir.\n\nYine de kuruluma devam etmek istiyor musunuz?",
                        "Python 3 Uyarisi",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (dr != DialogResult.Yes) return;
                }
                ShowStep(1);
            }
            else if (_stepIndex == 1)
            {
                StartInstallAsync();
            }
            else if (_stepIndex == 2 && !_isInstalling)
            {
                ShowStep(3);
            }
            else if (_stepIndex == 3)
            {
                Close();
            }
        }

        private void StartInstallAsync()
        {
            var opts = new InstallOptions
            {
                TargetHome = _targetHomeOverride,
                CustomVsCodeSettingsPath = _vsCodeOverride,
                ResetBeforeInstall = _chkReset.Checked,
                InstallRtk = _chkInstallRtk.Checked,
                PatchVsCode = _chkPatchVsCode.Checked,
                Language = (_cmbLang.SelectedIndex == 1) ? "English" : "Turkish"
            };

            _isInstalling = true;
            _btnRestore.Enabled = false;
            _txtLog.Clear();
            _progressBar.Value = 0;
            ShowStep(2);

            ThreadPool.QueueUserWorkItem(delegate
            {
                InstallResult res = CoreInstaller.RunFullSetup(
                    opts,
                    delegate(string line)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _txtLog.AppendText(line + Environment.NewLine);
                        });
                    },
                    delegate(int pct)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _progressBar.Value = Math.Max(0, Math.Min(100, pct));
                        });
                    });

                BeginInvoke((MethodInvoker)delegate
                {
                    _lastResult = res;
                    _isInstalling = false;
                    PopulateFinishPage(res);
                    RefreshEnvironment();
                    ShowStep(3);
                });
            });
        }

        private void PopulateFinishPage(InstallResult res)
        {
            if (res.Success)
            {
                _lblFinishHeadline.Text = "Kurulum ve 5/5 Dogrulama Basarili!";
                _lblFinishHeadline.ForeColor = AccentGreen;
                _lblFinishDetails.Text =
                    "Durum          : BASARILI (" + res.ChecksPassed + "/" + res.ChecksTotal + " canli kanca testi gecti)\n\n" +
                    "Kurulum Dizini : " + res.ClaudeDir + "\n" +
                    "Tam Yedek      : " + res.BackupDir + "\n\n" +
                    "Kurulan Bilesenler (v1.1.1 — Opus 5.6 & Sonnet 5.6 + 3D Spatial Edition):\n" +
                    "  • settings.json (Opus & Sonnet 5.6 medium effort + 120k auto-compact + 3D Builds Artifact acik)\n" +
                    "  • skills/3d-spatial-assets/ (3D/Three.js/Blender/CAD/Shader islerinde otomatik devreye girer)\n" +
                    "  • agents/Explore.md (Haiku 5.5) & agents/coder.md (Sonnet 5.6 paralel arac + ESCALATE_TO_OPUS)\n" +
                    "  • hooks/token-guard-read.py (izole onbellek + 3D binary), token-guard-bash.py, token-guard-delegate.py\n\n" +
                    "Sonraki Adim: Claude Code v2.1.354+ ile yeni oturum acin. Ek tasarruf icin Graphify (github.com/safishamsi/graphify) onerilir.";
            }
            else
            {
                _lblFinishHeadline.Text = "Kurulum Uyari ile Tamamlandi (" + res.ChecksPassed + "/" + res.ChecksTotal + ")";
                _lblFinishHeadline.ForeColor = AccentAmber;
                _lblFinishDetails.Text =
                    "Detay: " + res.ErrorMessage + "\n\n" +
                    "Alinan Yedek: " + res.BackupDir + "\n\n" +
                    "Sol menudeki '< Geri' veya 'Yedekten Geri Yukle...' dugmesiyle gunlugu inceleyebilir ya da tek tikla onceki ayarlariniza donebilirsiniz.";
            }
        }

        private void OnRestoreClicked(object sender, EventArgs e)
        {
            RefreshEnvironment();
            if (_env.ExistingBackups.Count == 0)
            {
                MessageBox.Show("Geri yuklenebilir yedek bulunamadi.", "Yedek Yok", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string latest = _env.ExistingBackups[0];
            DialogResult dr = MessageBox.Show(
                "En son alinan yedek geri yuklensin mi?\n\n" + latest + "\n\n('Hayir' secerseniz baska bir yedek klasoru secebilirsiniz.)",
                "Yedekten Geri Yukle",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);

            if (dr == DialogResult.Cancel) return;

            string chosen = latest;
            if (dr == DialogResult.No)
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = Path.Combine(_env.ClaudeDir, "backups");
                    fbd.Description = "manifest.json iceren wizard-backup-* klasorunu secin";
                    if (fbd.ShowDialog(this) != DialogResult.OK) return;
                    chosen = fbd.SelectedPath;
                }
            }

            try
            {
                _txtLog.Clear();
                ShowStep(2);
                CoreInstaller.RestoreBackup(chosen, _targetHomeOverride, _vsCodeOverride, delegate(string line)
                {
                    _txtLog.AppendText(line + Environment.NewLine);
                });
                _progressBar.Value = 100;
                RefreshEnvironment();
                MessageBox.Show("Onceki Claude Code yapilandirmaniz basariyla geri yuklendi.", "Geri Yukleme Tamam", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Geri yukleme hatasi: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private Label CreateHeading(string text, int top)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(10, top)
            };
        }

        private Label CreateSubheading(string text, int top)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                ForeColor = TextMuted,
                Location = new Point(12, top),
                Size = new Size(584, 42)
            };
        }

        private Panel CreateCard(int x, int y, int w, int h)
        {
            return new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BgCard
            };
        }

        private Button CreateStyledButton(string text, Color bg, Color fg, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }
}
