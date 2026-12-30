using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KerekeSetup
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                RunUninstall(args.Length > 1 ? args[1] : AppDomain.CurrentDomain.BaseDirectory);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerForm());
        }

        private static void RunUninstall(string targetDir)
        {
            string cleanDir = Path.GetFullPath(targetDir).TrimEnd('\\', '/');
            DialogResult res = MessageBox.Show(
                "¿Deseas desinstalar Kereke de:\n" + cleanDir + "?",
                "Desinstalar Kereke",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            try
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Kereke.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Kereke");
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);

                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kereke", false);

                string tempBat = Path.Combine(Path.GetTempPath(), "kereke_uninst_" + Guid.NewGuid().ToString("N") + ".bat");
                string bat = "@echo off\r\n" +
                             "timeout /t 2 /nobreak >nul\r\n" +
                             "rmdir /s /q \"" + cleanDir + "\"\r\n" +
                             "del \"%~f0\"\r\n";
                File.WriteAllText(tempBat, bat);

                Process.Start(new ProcessStartInfo
                {
                    FileName = tempBat,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });

                MessageBox.Show("Kereke se desinstaló correctamente.", "Desinstalar Kereke", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo completar la desinstalación:\n" + ex.Message, "Desinstalar Kereke", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    internal sealed class InstallerForm : Form
    {
        private readonly TextBox _pathBox;
        private readonly Button _browseBtn;
        private readonly CheckBox _desktopChk;
        private readonly CheckBox _startMenuChk;
        private readonly CheckBox _launchChk;
        private readonly ProgressBar _progress;
        private readonly Label _statusLbl;
        private readonly Button _installBtn;
        private readonly Button _cancelBtn;

        private bool _installing;
        private bool _finished;
        private string _installedExePath;

        private static readonly Color BgDark = Color.FromArgb(19, 23, 32);
        private static readonly Color CardBg = Color.FromArgb(28, 34, 46);
        private static readonly Color GoldAccent = Color.FromArgb(242, 182, 50);
        private static readonly Color GreenBtn = Color.FromArgb(40, 148, 86);
        private static readonly Color TextMain = Color.FromArgb(236, 240, 247);
        private static readonly Color TextMuted = Color.FromArgb(162, 174, 194);

        public InstallerForm()
        {
            Text = "Instalador de Kereke";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 388);
            BackColor = BgDark;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5f);

            try
            {
                Icon selfIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (selfIcon != null) Icon = selfIcon;
            }
            catch { }

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = CardBg
            };
            Controls.Add(header);

            int textStartX = 22;
            try
            {
                using (Stream logoStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KerekeLogo.png"))
                {
                    if (logoStream != null)
                    {
                        var logoBox = new PictureBox
                        {
                            Image = Image.FromStream(logoStream),
                            SizeMode = PictureBoxSizeMode.Zoom,
                            Location = new Point(16, 8),
                            Size = new Size(60, 60),
                            BackColor = Color.Transparent
                        };
                        header.Controls.Add(logoBox);
                        textStartX = 86;
                    }
                }
            }
            catch { }

            var title = new Label
            {
                Text = "KEREKE — INSTALADOR PARA WINDOWS",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = GoldAccent,
                Location = new Point(textStartX, 14),
                AutoSize = true
            };
            header.Controls.Add(title);

            var sub = new Label
            {
                Text = "Shooter táctico 5v5 • Solo vs Bots / LAN / Online Steam",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = TextMuted,
                Location = new Point(textStartX + 1, 44),
                AutoSize = true
            };
            header.Controls.Add(sub);

            var pathLbl = new Label
            {
                Text = "Carpeta de instalación:",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = TextMain,
                Location = new Point(22, 94),
                AutoSize = true
            };
            Controls.Add(pathLbl);

            string defaultDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "Kereke");

            _pathBox = new TextBox
            {
                Text = defaultDir,
                Location = new Point(22, 120),
                Size = new Size(416, 26),
                BackColor = CardBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(_pathBox);

            _browseBtn = new Button
            {
                Text = "Examinar...",
                Location = new Point(448, 119),
                Size = new Size(90, 27),
                FlatStyle = FlatStyle.Flat,
                BackColor = CardBg,
                ForeColor = TextMain
            };
            _browseBtn.FlatAppearance.BorderColor = Color.FromArgb(66, 78, 98);
            _browseBtn.Click += OnBrowse;
            Controls.Add(_browseBtn);

            var reqInfo = new Label
            {
                Text = "Espacio requerido: ~440 MB  •  Compatible con Windows 10 / 11 (64 bits)",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = TextMuted,
                Location = new Point(22, 154),
                AutoSize = true
            };
            Controls.Add(reqInfo);

            _desktopChk = new CheckBox
            {
                Text = "Crear acceso directo en el Escritorio",
                Checked = true,
                Location = new Point(24, 186),
                AutoSize = true,
                ForeColor = TextMain
            };
            Controls.Add(_desktopChk);

            _startMenuChk = new CheckBox
            {
                Text = "Crear acceso directo en el Menú Inicio",
                Checked = true,
                Location = new Point(24, 212),
                AutoSize = true,
                ForeColor = TextMain
            };
            Controls.Add(_startMenuChk);

            _launchChk = new CheckBox
            {
                Text = "Abrir Kereke al finalizar la instalación",
                Checked = true,
                Location = new Point(24, 238),
                AutoSize = true,
                ForeColor = GoldAccent
            };
            Controls.Add(_launchChk);

            _statusLbl = new Label
            {
                Text = "Listo para instalar.",
                Location = new Point(22, 278),
                Size = new Size(516, 20),
                ForeColor = TextMuted
            };
            Controls.Add(_statusLbl);

            _progress = new ProgressBar
            {
                Location = new Point(22, 302),
                Size = new Size(516, 22),
                Minimum = 0,
                Maximum = 100
            };
            Controls.Add(_progress);

            _installBtn = new Button
            {
                Text = "INSTALAR",
                Location = new Point(316, 338),
                Size = new Size(124, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = GreenBtn,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            _installBtn.FlatAppearance.BorderSize = 0;
            _installBtn.Click += OnInstallOrFinish;
            Controls.Add(_installBtn);

            _cancelBtn = new Button
            {
                Text = "Cancelar",
                Location = new Point(450, 338),
                Size = new Size(88, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = CardBg,
                ForeColor = TextMain
            };
            _cancelBtn.FlatAppearance.BorderColor = Color.FromArgb(66, 78, 98);
            _cancelBtn.Click += (s, e) => Close();
            Controls.Add(_cancelBtn);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_installing)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        private void OnBrowse(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Selecciona la carpeta donde instalar Kereke";
                dlg.SelectedPath = _pathBox.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    string sel = dlg.SelectedPath.TrimEnd('\\', '/');
                    if (!sel.EndsWith("Kereke", StringComparison.OrdinalIgnoreCase))
                    {
                        sel = Path.Combine(sel, "Kereke");
                    }
                    _pathBox.Text = sel;
                }
            }
        }

        private void OnInstallOrFinish(object sender, EventArgs e)
        {
            if (_finished)
            {
                if (_launchChk.Checked && !string.IsNullOrEmpty(_installedExePath) && File.Exists(_installedExePath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = _installedExePath,
                        WorkingDirectory = Path.GetDirectoryName(_installedExePath),
                        UseShellExecute = true
                    });
                }
                Close();
                return;
            }

            if (_installing) return;

            string destDir = (_pathBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(destDir))
            {
                MessageBox.Show(this, "Indica una carpeta válida de instalación.", "Instalador de Kereke", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _installing = true;
            _pathBox.Enabled = false;
            _browseBtn.Enabled = false;
            _desktopChk.Enabled = false;
            _startMenuChk.Enabled = false;
            _installBtn.Enabled = false;
            _cancelBtn.Enabled = false;

            bool makeDesktop = _desktopChk.Checked;
            bool makeStartMenu = _startMenuChk.Checked;

            var worker = new Thread(() => DoInstall(destDir, makeDesktop, makeStartMenu))
            {
                IsBackground = true
            };
            worker.Start();
        }

        private void DoInstall(string destDir, bool makeDesktop, bool makeStartMenu)
        {
            try
            {
                ReportProgress(2, "Preparando carpeta de destino...");
                foreach (Process p in Process.GetProcessesByName("Kereke"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                Directory.CreateDirectory(destDir);

                string oldData = Path.Combine(destDir, "Kereke_Data");
                if (Directory.Exists(oldData)) Directory.Delete(oldData, true);
                string oldMono = Path.Combine(destDir, "MonoBleedingEdge");
                if (Directory.Exists(oldMono)) Directory.Delete(oldMono, true);

                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream resStream = asm.GetManifestResourceStream("KerekePayload.zip"))
                {
                    if (resStream == null)
                    {
                        throw new InvalidOperationException("No se encontró el paquete integrado KerekePayload.zip.");
                    }

                    using (var archive = new ZipArchive(resStream, ZipArchiveMode.Read))
                    {
                        int total = Math.Max(1, archive.Entries.Count);
                        int count = 0;
                        string fullDest = Path.GetFullPath(destDir);
                        if (!fullDest.EndsWith(Path.DirectorySeparatorChar.ToString()))
                        {
                            fullDest += Path.DirectorySeparatorChar;
                        }

                        foreach (ZipArchiveEntry entry in archive.Entries)
                        {
                            count++;
                            string targetPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                            if (!targetPath.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            if (string.IsNullOrEmpty(entry.Name))
                            {
                                Directory.CreateDirectory(targetPath);
                            }
                            else
                            {
                                string parent = Path.GetDirectoryName(targetPath);
                                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                                entry.ExtractToFile(targetPath, true);
                            }

                            if (count == total || count % 8 == 0)
                            {
                                int pct = Math.Min(94, 5 + (int)((count / (double)total) * 89.0));
                                ReportProgress(pct, string.Format("Extrayendo archivos ({0}/{1})...", count, total));
                            }
                        }
                    }
                }

                _installedExePath = Path.Combine(destDir, "Kereke.exe");
                if (!File.Exists(_installedExePath))
                {
                    throw new FileNotFoundException("No se encontró Kereke.exe después de extraer.", _installedExePath);
                }

                ReportProgress(96, "Creando accesos directos...");
                string uninstCopy = Path.Combine(destDir, "Desinstalar_Kereke.exe");
                try { File.Copy(Application.ExecutablePath, uninstCopy, true); } catch { }

                if (makeDesktop)
                {
                    string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Kereke.lnk");
                    CreateShortcut(desktopLnk, _installedExePath, destDir, "Jugar Kereke");
                }
                if (makeStartMenu)
                {
                    string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Kereke");
                    Directory.CreateDirectory(startDir);
                    CreateShortcut(Path.Combine(startDir, "Kereke.lnk"), _installedExePath, destDir, "Jugar Kereke");
                    if (File.Exists(uninstCopy))
                    {
                        CreateShortcut(Path.Combine(startDir, "Desinstalar Kereke.lnk"), uninstCopy, destDir, "Desinstalar Kereke", "--uninstall \"" + destDir + "\"");
                    }
                }

                RegisterUninstall(destDir, _installedExePath, uninstCopy);
                ReportProgress(100, "¡Instalación completada con éxito!");

                Invoke((Action)(() =>
                {
                    _installing = false;
                    _finished = true;
                    _installBtn.Text = "FINALIZAR";
                    _installBtn.Enabled = true;
                }));
            }
            catch (Exception ex)
            {
                Invoke((Action)(() =>
                {
                    _installing = false;
                    _pathBox.Enabled = true;
                    _browseBtn.Enabled = true;
                    _desktopChk.Enabled = true;
                    _startMenuChk.Enabled = true;
                    _installBtn.Enabled = true;
                    _cancelBtn.Enabled = true;
                    _statusLbl.Text = "Error en la instalación.";
                    MessageBox.Show(this, "Ocurrió un error al instalar:\n" + ex.Message, "Instalador de Kereke", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }));
            }
        }

        private void ReportProgress(int percent, string message)
        {
            if (IsDisposed) return;
            try
            {
                Invoke((Action)(() =>
                {
                    _progress.Value = Math.Max(0, Math.Min(100, percent));
                    _statusLbl.Text = message;
                }));
            }
            catch { }
        }

        private static void CreateShortcut(string shortcutPath, string targetExe, string workDir, string description, string arguments = "")
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                if (lnk == null) return;
                Type lnkType = lnk.GetType();
                lnkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { targetExe });
                lnkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
                lnkType.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { description });
                lnkType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { targetExe + ",0" });
                if (!string.IsNullOrEmpty(arguments))
                {
                    lnkType.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { arguments });
                }
                lnkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            catch { }
        }

        private static void RegisterUninstall(string destDir, string exePath, string uninstExe)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kereke"))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "Kereke");
                    key.SetValue("DisplayIcon", exePath);
                    key.SetValue("InstallLocation", destDir);
                    key.SetValue("Publisher", "Kereke");
                    key.SetValue("DisplayVersion", "1.0");
                    key.SetValue("EstimatedSize", 443000, RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    if (File.Exists(uninstExe))
                    {
                        key.SetValue("UninstallString", "\"" + uninstExe + "\" --uninstall \"" + destDir + "\"");
                    }
                }
            }
            catch { }
        }
    }
}
