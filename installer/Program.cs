using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AntigravityLangpackInstaller
{
    internal sealed class LocaleOption
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public override string ToString() { return Name; }
    }

    internal static class Msg
    {
        private const uint MB_OK = 0x00000000;
        private const uint MB_YESNO = 0x00000004;
        private const uint MB_ICONERROR = 0x00000010;
        private const uint MB_ICONQUESTION = 0x00000020;
        private const uint MB_ICONWARNING = 0x00000030;
        private const uint MB_ICONINFORMATION = 0x00000040;
        private const int IDYES = 6;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        public static void Info(IWin32Window owner, string text, string caption)
        {
            IntPtr handle = owner != null ? owner.Handle : IntPtr.Zero;
            MessageBoxW(handle, text, caption, MB_OK | MB_ICONINFORMATION);
        }

        public static void Warn(IWin32Window owner, string text, string caption)
        {
            IntPtr handle = owner != null ? owner.Handle : IntPtr.Zero;
            MessageBoxW(handle, text, caption, MB_OK | MB_ICONWARNING);
        }

        public static void Error(IWin32Window owner, string text, string caption)
        {
            IntPtr handle = owner != null ? owner.Handle : IntPtr.Zero;
            MessageBoxW(handle, text, caption, MB_OK | MB_ICONERROR);
        }

        public static bool Confirm(IWin32Window owner, string text, string caption)
        {
            IntPtr handle = owner != null ? owner.Handle : IntPtr.Zero;
            return MessageBoxW(handle, text, caption, MB_YESNO | MB_ICONQUESTION) == IDYES;
        }

        public static bool ConfirmInfo(IWin32Window owner, string text, string caption)
        {
            IntPtr handle = owner != null ? owner.Handle : IntPtr.Zero;
            return MessageBoxW(handle, text, caption, MB_YESNO | MB_ICONINFORMATION) == IDYES;
        }
    }

    internal static class EmbeddedAssets
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private const string LocaleResPrefix = "locale:";

        public static string ReadResourceText(string resourceName)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("내장 리소스를 찾을 수 없습니다: " + resourceName);
                }
                using (var sr = new StreamReader(stream, Encoding.UTF8, true))
                {
                    return sr.ReadToEnd();
                }
            }
        }

        public static List<string> GetEmbeddedLocaleResourceNames()
        {
            var list = new List<string>();
            foreach (string name in Assembly.GetExecutingAssembly().GetManifestResourceNames())
            {
                if (name.StartsWith(LocaleResPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    list.Add(name);
                }
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static List<LocaleOption> GetAvailableLocales()
        {
            var options = new List<LocaleOption>();
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

            foreach (string resName in GetEmbeddedLocaleResourceNames())
            {
                string fileName = resName.Substring(LocaleResPrefix.Length);
                if (string.Equals(fileName, "glossary.json", StringComparison.OrdinalIgnoreCase)) continue;
                if (!fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;

                string code = fileName.Substring(0, fileName.Length - 5);
                string display = code;
                try
                {
                    var data = ser.Deserialize<Dictionary<string, object>>(ReadResourceText(resName));
                    object metaObj;
                    if (data != null && data.TryGetValue("meta", out metaObj))
                    {
                        var meta = metaObj as Dictionary<string, object>;
                        if (meta != null && meta.ContainsKey("name"))
                        {
                            display = Convert.ToString(meta["name"]);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Trace.WriteLine("[agy-langpack] Failed to read locale meta " + resName + ": " + ex.Message);
                }
                options.Add(new LocaleOption { Code = code, Name = display });
            }

            options.Add(new LocaleOption { Code = "en", Name = "English (Original)" });
            int koIdx = options.FindIndex(o => string.Equals(o.Code, "ko", StringComparison.OrdinalIgnoreCase));
            if (koIdx > 0)
            {
                var ko = options[koIdx];
                options.RemoveAt(koIdx);
                options.Insert(0, ko);
            }
            return options;
        }

        public static string UserDataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".antigravity-langpack"); }
        }

        public static string DeployedAppDir
        {
            get { return Path.Combine(UserDataDir, "app"); }
        }

        public static string ConfigFile
        {
            get { return Path.Combine(UserDataDir, "config.json"); }
        }

        public static string PointerFile
        {
            get { return Path.Combine(UserDataDir, "runtime.json"); }
        }

        public static void DeployRuntimeFiles(string initialLocale, bool collectMissing)
        {
            string appDir = DeployedAppDir;
            string libDir = Path.Combine(appDir, "lib");
            string runtimeDir = Path.Combine(appDir, "runtime");
            string localesDir = Path.Combine(appDir, "locales");
            string collectedDir = Path.Combine(UserDataDir, "collected");

            Directory.CreateDirectory(libDir);
            Directory.CreateDirectory(runtimeDir);
            Directory.CreateDirectory(localesDir);
            Directory.CreateDirectory(collectedDir);

            File.WriteAllText(Path.Combine(libDir, "paths.js"), ReadResourceText("paths.js"), Utf8NoBom);
            File.WriteAllText(Path.Combine(runtimeDir, "main-bridge.js"), ReadResourceText("main-bridge.js"), Utf8NoBom);

            foreach (string resName in GetEmbeddedLocaleResourceNames())
            {
                string fileName = resName.Substring(LocaleResPrefix.Length);
                File.WriteAllText(Path.Combine(localesDir, fileName), ReadResourceText(resName), Utf8NoBom);
            }

            var ser = new JavaScriptSerializer();
            var pointer = new Dictionary<string, object>
            {
                { "projectRoot", appDir },
                { "mainBridge", Path.Combine(runtimeDir, "main-bridge.js") },
                { "localesDir", localesDir },
                { "updatedAt", DateTime.UtcNow.ToString("o") }
            };
            WriteTextAtomic(PointerFile, ser.Serialize(pointer) + "\n");

            bool enabled = !string.Equals(initialLocale, "en", StringComparison.OrdinalIgnoreCase);
            SaveConfig(enabled, initialLocale, collectMissing);
        }

        public static bool TryReadConfig(out Dictionary<string, object> cfg, out string error)
        {
            error = null;
            cfg = new Dictionary<string, object>
            {
                { "enabled", true },
                { "locale", "ko" },
                { "collectMissing", false },
                { "showToast", true },
                { "translateNativeMenu", true }
            };
            if (!File.Exists(ConfigFile)) return true;
            try
            {
                var ser = new JavaScriptSerializer();
                var loaded = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigFile, Encoding.UTF8));
                if (loaded != null)
                {
                    foreach (var kv in loaded) cfg[kv.Key] = kv.Value;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void SaveConfig(bool enabled, string locale, bool collectMissing)
        {
            Directory.CreateDirectory(UserDataDir);
            Dictionary<string, object> cfg;
            string readErr;
            if (!TryReadConfig(out cfg, out readErr))
            {
                Trace.WriteLine("[agy-langpack] Existing config unreadable (" + readErr + "); resetting defaults.");
            }
            cfg["enabled"] = enabled;
            cfg["locale"] = locale;
            cfg["collectMissing"] = collectMissing;
            var ser = new JavaScriptSerializer();
            WriteTextAtomic(ConfigFile, ser.Serialize(cfg) + "\n");
        }

        public static bool SafeReadBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            object val;
            if (dict == null || !dict.TryGetValue(key, out val) || val == null) return fallback;
            if (val is bool) return (bool)val;
            bool parsed;
            if (!bool.TryParse(Convert.ToString(val), out parsed)) return fallback;
            return parsed;
        }

        public static void WriteTextAtomic(string targetPath, string content)
        {
            string tmpPath = targetPath + ".tmp";
            File.WriteAllText(tmpPath, content, Utf8NoBom);
            ReplaceFileAtomic(tmpPath, targetPath);
        }

        public static void ReplaceFileAtomic(string tempSourcePath, string targetPath)
        {
            if (File.Exists(targetPath))
            {
                File.Replace(tempSourcePath, targetPath, null, true);
            }
            else
            {
                File.Move(tempSourcePath, targetPath);
            }
        }

        public static string GetPackSummary()
        {
            var locales = GetAvailableLocales();
            var names = new List<string>();
            for (int i = 0; i < locales.Count && i < 6; i++)
            {
                var l = locales[i];
                names.Add(l.Code == "en" ? "English" : l.Name.Split(' ')[0]);
            }
            string suffix = locales.Count > 6 ? " 외 " + (locales.Count - 6) + "개" : "";
            return string.Format("{0}개 언어 포함 ({1}{2})", locales.Count, string.Join(" · ", names), suffix);
        }
    }

    internal static class AppLocator
    {
        public static string FindDefaultAppDir()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] candidates = new[]
            {
                Path.Combine(localAppData, "Programs", "Antigravity"),
                Path.Combine(localAppData, "Programs", "Google Antigravity"),
                Path.Combine(programFiles, "Antigravity"),
                Path.Combine(programFiles, "Google", "Antigravity")
            };
            foreach (string dir in candidates)
            {
                if (File.Exists(Path.Combine(dir, "resources", "app.asar")))
                {
                    return dir;
                }
            }
            return null;
        }

        public static string GetAsarPath(string appDir)
        {
            if (string.IsNullOrEmpty(appDir)) return null;
            if (appDir.EndsWith(".asar", StringComparison.OrdinalIgnoreCase) && File.Exists(appDir)) return appDir;
            string p = Path.Combine(appDir, "resources", "app.asar");
            return File.Exists(p) ? p : null;
        }

        public static string GetExePath(string appDir)
        {
            if (string.IsNullOrEmpty(appDir)) return null;
            string p = Path.Combine(appDir, "Antigravity.exe");
            return File.Exists(p) ? p : null;
        }

        public static string GetBackupPath(string asarPath)
        {
            return asarPath + ".langpack.bak";
        }
    }

    internal sealed class MainForm : Form
    {
        private string _appDir;
        private bool _isBusy;
        private bool _canUninstall;
        private readonly Label _lblPathVal;
        private readonly Label _lblVersionVal;
        private readonly Label _lblStatusVal;
        private readonly Label _lblPackVal;
        private readonly ComboBox _cmbDefaultLang;
        private readonly Button _btnBrowse;
        private readonly Button _btnInstall;
        private readonly Button _btnUninstall;
        private readonly Button _btnOpenFolder;
        private readonly Button _btnRefresh;
        private readonly CheckBox _chkCollect;
        private readonly ProgressBar _progress;
        private readonly TextBox _txtLog;

        public MainForm()
        {
            Text = "Antigravity 언어팩 설치기 (Language Pack Setup)";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(570, 558);
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular);

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Color.FromArgb(24, 34, 56),
                Padding = new Padding(22, 14, 22, 14)
            };
            var lblTitle = new Label
            {
                Text = "Antigravity 언어팩 (Language Pack)",
                ForeColor = Color.White,
                Font = new Font("Malgun Gothic", 15f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(22, 13)
            };
            var lblSub = new Label
            {
                Text = "설치 후 Antigravity 설정(Settings)에 언어 선택 항목이 추가됩니다 · 언제든 100% 복구 가능",
                ForeColor = Color.FromArgb(191, 207, 232),
                Font = new Font("Malgun Gothic", 8.8f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(23, 47)
            };
            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSub);
            Controls.Add(header);

            var grpInfo = new GroupBox
            {
                Text = " 설치 정보 ",
                Location = new Point(20, 98),
                Size = new Size(530, 172),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold)
            };

            var regFont = new Font("Malgun Gothic", 9f, FontStyle.Regular);
            AddInfoRow(grpInfo, "설치 경로", 26, out _lblPathVal, regFont, 355);
            _btnBrowse = new Button
            {
                Text = "변경...",
                Location = new Point(455, 22),
                Size = new Size(60, 25),
                Font = regFont,
                FlatStyle = FlatStyle.System
            };
            _btnBrowse.Click += OnBrowseClick;
            grpInfo.Controls.Add(_btnBrowse);

            AddInfoRow(grpInfo, "앱 버전", 54, out _lblVersionVal, regFont, 415);
            AddInfoRow(grpInfo, "현재 상태", 80, out _lblStatusVal, new Font("Malgun Gothic", 9f, FontStyle.Bold), 415);
            AddInfoRow(grpInfo, "내장 언어", 106, out _lblPackVal, regFont, 415);
            _lblPackVal.Text = EmbeddedAssets.GetPackSummary();

            var lblDefaultLang = new Label
            {
                Text = "초기 언어",
                Location = new Point(14, 136),
                Size = new Size(76, 22),
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = regFont
            };
            _cmbDefaultLang = new ComboBox
            {
                Location = new Point(94, 132),
                Size = new Size(215, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = regFont
            };
            foreach (var opt in EmbeddedAssets.GetAvailableLocales())
            {
                _cmbDefaultLang.Items.Add(opt);
            }
            if (_cmbDefaultLang.Items.Count > 0) _cmbDefaultLang.SelectedIndex = 0;

            var lblLangHint = new Label
            {
                Text = "(설치 후 앱 설정에서 변경 가능)",
                Location = new Point(316, 136),
                AutoSize = true,
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Regular)
            };
            grpInfo.Controls.Add(lblDefaultLang);
            grpInfo.Controls.Add(_cmbDefaultLang);
            grpInfo.Controls.Add(lblLangHint);
            Controls.Add(grpInfo);

            _btnInstall = new Button
            {
                Text = "언어팩 설치 / 업데이트",
                Location = new Point(20, 284),
                Size = new Size(258, 48),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.Click += OnInstallClick;
            Controls.Add(_btnInstall);

            _btnUninstall = new Button
            {
                Text = "원본으로 복구 (제거)",
                Location = new Point(292, 284),
                Size = new Size(258, 48),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Malgun Gothic", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnUninstall.FlatAppearance.BorderSize = 0;
            _btnUninstall.Click += OnUninstallClick;
            Controls.Add(_btnUninstall);

            _chkCollect = new CheckBox
            {
                Text = "미번역 영문 UI 자동 수집 (Collector)",
                Location = new Point(22, 346),
                AutoSize = true,
                Font = regFont,
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            _chkCollect.CheckedChanged += OnCollectChanged;
            Controls.Add(_chkCollect);

            _btnOpenFolder = new Button
            {
                Text = "언어팩 폴더 열기",
                Location = new Point(338, 341),
                Size = new Size(124, 28),
                Font = regFont,
                FlatStyle = FlatStyle.System
            };
            _btnOpenFolder.Click += OnOpenFolderClick;
            Controls.Add(_btnOpenFolder);

            _btnRefresh = new Button
            {
                Text = "새로고침",
                Location = new Point(470, 341),
                Size = new Size(80, 28),
                Font = regFont,
                FlatStyle = FlatStyle.System
            };
            _btnRefresh.Click += OnRefreshClick;
            Controls.Add(_btnRefresh);

            _progress = new ProgressBar
            {
                Location = new Point(20, 380),
                Size = new Size(530, 10),
                Style = ProgressBarStyle.Continuous,
                Value = 0
            };
            Controls.Add(_progress);

            _txtLog = new TextBox
            {
                Location = new Point(20, 400),
                Size = new Size(530, 138),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(226, 232, 240),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.8f)
            };
            Controls.Add(_txtLog);

            _appDir = AppLocator.FindDefaultAppDir();
            LoadConfigToUi();
            RefreshStatus();
            Log("준비 완료. 설치 후 Antigravity 설정(Settings) 화면에서 언어를 변경할 수 있습니다.");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_isBusy)
            {
                e.Cancel = true;
                Msg.Warn(this, "설치 또는 복구 작업이 진행 중입니다. 완료될 때까지 잠시 기다려 주세요.", "작업 진행 중");
                return;
            }
            base.OnFormClosing(e);
        }

        private static void AddInfoRow(Control parent, string labelText, int top, out Label valueLabel, Font valFont, int width)
        {
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(14, top),
                Size = new Size(76, 20),
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Malgun Gothic", 9f, FontStyle.Regular)
            };
            valueLabel = new Label
            {
                Text = "-",
                Location = new Point(94, top),
                Size = new Size(width, 20),
                ForeColor = Color.FromArgb(15, 23, 42),
                Font = valFont,
                AutoEllipsis = true
            };
            parent.Controls.Add(lbl);
            parent.Controls.Add(valueLabel);
        }

        private void LoadConfigToUi()
        {
            Dictionary<string, object> cfg;
            string err;
            if (!EmbeddedAssets.TryReadConfig(out cfg, out err))
            {
                Log("[경고] 기존 설정 파일 읽기 실패 (기본값 사용): " + err);
            }

            bool collect = EmbeddedAssets.SafeReadBool(cfg, "collectMissing", false);
            _chkCollect.CheckedChanged -= OnCollectChanged;
            _chkCollect.Checked = collect;
            _chkCollect.CheckedChanged += OnCollectChanged;

            bool enabled = EmbeddedAssets.SafeReadBool(cfg, "enabled", true);
            string curLocale = enabled && cfg.ContainsKey("locale") ? Convert.ToString(cfg["locale"]) : "en";
            for (int i = 0; i < _cmbDefaultLang.Items.Count; i++)
            {
                var opt = _cmbDefaultLang.Items[i] as LocaleOption;
                if (opt != null && string.Equals(opt.Code, curLocale, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbDefaultLang.SelectedIndex = i;
                    break;
                }
            }
        }

        private void Log(string msg)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                if (!IsHandleCreated) return;
                try { BeginInvoke(new Action<string>(Log), msg); } catch (ObjectDisposedException) { }
                return;
            }
            string line = string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, msg);
            if (_txtLog.TextLength > 0) _txtLog.AppendText(Environment.NewLine);
            _txtLog.AppendText(line);
        }

        private void SetBusy(bool busy, int progress = 0)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                if (!IsHandleCreated) return;
                try { BeginInvoke(new Action<bool, int>(SetBusy), busy, progress); } catch (ObjectDisposedException) { }
                return;
            }
            _isBusy = busy;
            bool hasAsar = AppLocator.GetAsarPath(_appDir) != null;
            _btnInstall.Enabled = !busy && hasAsar;
            _btnUninstall.Enabled = !busy && hasAsar && _canUninstall;
            _btnBrowse.Enabled = !busy;
            _btnRefresh.Enabled = !busy;
            _cmbDefaultLang.Enabled = !busy;
            _chkCollect.Enabled = !busy;
            _progress.Style = busy && progress == 0 ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
            if (progress >= 0 && progress <= 100) _progress.Value = progress;
        }

        private void RefreshStatus()
        {
            if (IsDisposed) return;
            string asarPath = AppLocator.GetAsarPath(_appDir);
            if (asarPath == null)
            {
                _lblPathVal.Text = "Antigravity 설치 폴더를 찾지 못했습니다 (변경 버튼으로 지정)";
                _lblVersionVal.Text = "-";
                _lblStatusVal.Text = "미감지";
                _lblStatusVal.ForeColor = Color.FromArgb(185, 28, 28);
                _canUninstall = false;
                _btnInstall.Enabled = false;
                _btnUninstall.Enabled = false;
                return;
            }

            _lblPathVal.Text = _appDir;
            try
            {
                string pkgJson = AsarPatcher.ReadFileText(asarPath, "package.json");
                string versionText = "알 수 없음";
                if (!string.IsNullOrEmpty(pkgJson))
                {
                    var ser = new JavaScriptSerializer();
                    var pkg = ser.Deserialize<Dictionary<string, object>>(pkgJson);
                    if (pkg != null && pkg.ContainsKey("version"))
                    {
                        versionText = "v" + Convert.ToString(pkg["version"]);
                    }
                }
                _lblVersionVal.Text = versionText;

                string mainJs = AsarPatcher.ReadFileText(asarPath, "dist/main.js") ?? "";
                string preloadJs = AsarPatcher.ReadFileText(asarPath, "dist/preload.js") ?? "";
                bool installed = HookMarkers.HasMainHook(mainJs) && HookMarkers.HasPreloadHook(preloadJs);
                bool hasBackup = File.Exists(AppLocator.GetBackupPath(asarPath));

                if (installed)
                {
                    _lblStatusVal.Text = hasBackup ? "언어팩 설치됨 (원본 백업 보유)" : "언어팩 설치됨";
                    _lblStatusVal.ForeColor = Color.FromArgb(22, 163, 74);
                }
                else
                {
                    _lblStatusVal.Text = "미설치 (기본 상태)";
                    _lblStatusVal.ForeColor = Color.FromArgb(71, 85, 105);
                }
                _canUninstall = installed || hasBackup;
                _btnInstall.Enabled = !_isBusy;
                _btnUninstall.Enabled = !_isBusy && _canUninstall;
            }
            catch (Exception ex)
            {
                _lblVersionVal.Text = "읽기 오류";
                _lblStatusVal.Text = ex.Message;
                _lblStatusVal.ForeColor = Color.FromArgb(185, 28, 28);
                _canUninstall = false;
                _btnInstall.Enabled = false;
                _btnUninstall.Enabled = false;
            }
        }

        private void OnRefreshClick(object sender, EventArgs e)
        {
            RefreshStatus();
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Antigravity가 설치된 폴더를 선택하세요 (Antigravity.exe가 있는 폴더)";
                if (!string.IsNullOrEmpty(_appDir) && Directory.Exists(_appDir))
                {
                    dlg.SelectedPath = _appDir;
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    if (AppLocator.GetAsarPath(dlg.SelectedPath) == null)
                    {
                        Msg.Warn(this, "선택한 폴더에서 resources\\app.asar를 찾지 못했습니다.", "경로 오류");
                        return;
                    }
                    _appDir = dlg.SelectedPath;
                    RefreshStatus();
                    Log("설치 경로 변경: " + _appDir);
                }
            }
        }

        private void OnCollectChanged(object sender, EventArgs e)
        {
            if (_isBusy) return;
            try
            {
                Dictionary<string, object> cfg;
                string readErr;
                if (!EmbeddedAssets.TryReadConfig(out cfg, out readErr))
                {
                    Log("[경고] 기존 설정 파일 읽기 실패: " + readErr);
                    return;
                }
                bool enabled = EmbeddedAssets.SafeReadBool(cfg, "enabled", true);
                string locale = cfg.ContainsKey("locale") ? Convert.ToString(cfg["locale"]) : "ko";
                EmbeddedAssets.SaveConfig(enabled, locale, _chkCollect.Checked);
                Log(_chkCollect.Checked ? "미번역 수집기 ON (앱 실행 중이면 자동 반영)" : "미번역 수집기 OFF");
            }
            catch (Exception ex)
            {
                Log("설정 저장 실패: " + ex.Message);
            }
        }

        private void OnOpenFolderClick(object sender, EventArgs e)
        {
            string target = Directory.Exists(Path.Combine(EmbeddedAssets.DeployedAppDir, "locales"))
                ? Path.Combine(EmbeddedAssets.DeployedAppDir, "locales")
                : EmbeddedAssets.UserDataDir;
            Directory.CreateDirectory(target);
            Process.Start("explorer.exe", "\"" + target + "\"");
        }

        private static bool HasRunningAntigravity()
        {
            var procs = Process.GetProcessesByName("Antigravity");
            try
            {
                return procs.Length > 0;
            }
            finally
            {
                foreach (var p in procs) p.Dispose();
            }
        }

        private async Task<bool> StopAntigravityAsync()
        {
            return await Task.Run(() =>
            {
                Log("실행 중인 Antigravity 종료 중...");
                var procs = Process.GetProcessesByName("Antigravity");
                try
                {
                    foreach (var p in procs)
                    {
                        try
                        {
                            if (!p.HasExited) p.Kill();
                        }
                        catch (Exception ex)
                        {
                            Log("[경고] 프로세스 종료 시도 중 오류 (PID " + p.Id + "): " + ex.Message);
                        }
                    }
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }

                for (int i = 0; i < 25; i++)
                {
                    Thread.Sleep(300);
                    if (!HasRunningAntigravity())
                    {
                        Thread.Sleep(400);
                        return true;
                    }
                }
                return !HasRunningAntigravity();
            });
        }

        private bool RelaunchAntigravity()
        {
            string exe = AppLocator.GetExePath(_appDir);
            if (exe == null)
            {
                Log("[안내] Antigravity.exe를 찾지 못해 자동 실행을 건너뛰었습니다.");
                return false;
            }
            try
            {
                Log("Antigravity 실행 중: " + exe);
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                Log("[경고] Antigravity 자동 실행 실패: " + ex.Message);
                return false;
            }
        }

        private async void OnInstallClick(object sender, EventArgs e)
        {
            string asarPath = AppLocator.GetAsarPath(_appDir);
            if (asarPath == null) return;

            bool wasRunning = HasRunningAntigravity();
            if (wasRunning)
            {
                if (!Msg.Confirm(
                    this,
                    "Antigravity가 현재 실행 중입니다.\n\n안전하게 적용하려면 Antigravity를 종료해야 합니다.\n지금 종료하고 완료 후 자동으로 다시 실행할까요?",
                    "Antigravity 종료 확인"))
                {
                    Log("설치가 취소되었습니다.");
                    return;
                }
            }

            var selectedOpt = _cmbDefaultLang.SelectedItem as LocaleOption;
            string initialLocale = selectedOpt != null ? selectedOpt.Code : "ko";
            bool collectMissing = _chkCollect.Checked;
            SetBusy(true, 10);

            try
            {
                if (wasRunning)
                {
                    bool stopped = await StopAntigravityAsync();
                    if (!stopped)
                    {
                        throw new IOException("Antigravity 프로세스가 완전히 종료되지 않았습니다. 직접 종료한 뒤 다시 시도해 주세요.");
                    }
                }

                await Task.Run(() =>
                {
                    Log("1/4 다국어 언어팩 및 런타임 배포 중 (초기 언어: " + initialLocale + ")...");
                    EmbeddedAssets.DeployRuntimeFiles(initialLocale, collectMissing);
                    SetBusy(true, 40);

                    string mainJs = AsarPatcher.ReadFileText(asarPath, "dist/main.js");
                    string preloadJs = AsarPatcher.ReadFileText(asarPath, "dist/preload.js");
                    if (string.IsNullOrEmpty(mainJs) || string.IsNullOrEmpty(preloadJs))
                    {
                        throw new InvalidOperationException("app.asar 내부 구조가 예상과 다릅니다.");
                    }

                    string backupPath = AppLocator.GetBackupPath(asarPath);
                    bool alreadyHooked = HookMarkers.HasMainHook(mainJs) || HookMarkers.HasPreloadHook(preloadJs);
                    if (!alreadyHooked)
                    {
                        Log("2/4 최신 원본 app.asar 백업 저장 중...");
                        string tmpBak = backupPath + ".tmp";
                        File.Copy(asarPath, tmpBak, true);
                        EmbeddedAssets.ReplaceFileAtomic(tmpBak, backupPath);
                    }
                    else if (File.Exists(backupPath))
                    {
                        Log("2/4 기존 원본 백업 유지 확인.");
                    }
                    else
                    {
                        Log("2/4 이미 훅이 적용된 상태이며 기존 백업 파일이 없습니다 (복구 시 훅만 안전하게 제거됩니다).");
                    }
                    SetBusy(true, 65);

                    Log("3/4 언어팩 훅 및 설정 UI 모듈 적용 중...");
                    string domEngine = EmbeddedAssets.ReadResourceText("dom-engine.js");
                    string patchedMain = HookMarkers.ApplyMainHook(mainJs);
                    string patchedPreload = HookMarkers.ApplyPreloadHook(preloadJs, domEngine);

                    string tmpAsar = asarPath + ".langpack.tmp";
                    try
                    {
                        AsarPatcher.RewriteAsar(asarPath, tmpAsar, new Dictionary<string, string>
                        {
                            { "dist/main.js", patchedMain },
                            { "dist/preload.js", patchedPreload }
                        });
                        EmbeddedAssets.ReplaceFileAtomic(tmpAsar, asarPath);
                    }
                    finally
                    {
                        try { if (File.Exists(tmpAsar)) File.Delete(tmpAsar); } catch { }
                    }
                    SetBusy(true, 95);
                    Log("4/4 언어팩 설치 완료!");
                });

                SetBusy(false, 100);
                RefreshStatus();
                if (IsDisposed) return;

                if (wasRunning)
                {
                    bool launched = RelaunchAntigravity();
                    string tail = launched
                        ? "언어팩 설치가 완료되어 Antigravity를 다시 실행했습니다!"
                        : "언어팩 설치가 완료되었습니다. Antigravity를 직접 실행해 주세요.";
                    Msg.Info(
                        this,
                        tail + "\n\n이제 Antigravity의 설정(Settings) 화면에 [언어 (Language)] 메뉴가 추가되며,\n원하는 언어로 실시간 전환할 수 있습니다. (단축키: Ctrl+Alt+L)",
                        "설치 완료"
                    );
                }
                else
                {
                    if (Msg.ConfirmInfo(
                        this,
                        "언어팩 설치가 완료되었습니다!\n\nAntigravity 설정(Settings) 화면에서 [언어 (Language)]를 바로 변경할 수 있습니다.\n지금 바로 Antigravity를 실행할까요?",
                        "설치 완료"))
                    {
                        RelaunchAntigravity();
                    }
                }
            }
            catch (IOException ioEx)
            {
                SetBusy(false, 0);
                RefreshStatus();
                Log("[오류] 파일 접근 실패: " + ioEx.Message);
                if (!IsDisposed)
                {
                    Msg.Error(
                        this,
                        "app.asar 파일에 접근하지 못했습니다:\n" + ioEx.Message + "\n\n시스템 트레이에 Antigravity가 남아 있다면 완전히 종료한 뒤 다시 시도해 주세요.",
                        "파일 사용 중"
                    );
                }
            }
            catch (Exception ex)
            {
                SetBusy(false, 0);
                RefreshStatus();
                Log("[오류] " + ex.Message);
                if (!IsDisposed)
                {
                    Msg.Error(this, "설치 중 오류가 발생했습니다:\n" + ex.Message, "오류");
                }
            }
        }

        private async void OnUninstallClick(object sender, EventArgs e)
        {
            string asarPath = AppLocator.GetAsarPath(_appDir);
            if (asarPath == null) return;

            bool wasRunning = HasRunningAntigravity();
            if (wasRunning)
            {
                if (!Msg.Confirm(
                    this,
                    "Antigravity가 현재 실행 중입니다.\n\n원본으로 복구하려면 Antigravity를 종료해야 합니다.\n지금 종료하고 복구 후 자동으로 다시 실행할까요?",
                    "Antigravity 종료 확인"))
                {
                    Log("복구가 취소되었습니다.");
                    return;
                }
            }

            SetBusy(true, 15);
            try
            {
                if (wasRunning)
                {
                    bool stopped = await StopAntigravityAsync();
                    if (!stopped)
                    {
                        throw new IOException("Antigravity 프로세스가 완전히 종료되지 않았습니다. 직접 종료한 뒤 다시 시도해 주세요.");
                    }
                }

                await Task.Run(() =>
                {
                    string backupPath = AppLocator.GetBackupPath(asarPath);
                    if (File.Exists(backupPath))
                    {
                        Log("원본 백업 파일로 100% 복구 중...");
                        string tmpRestore = asarPath + ".restore.tmp";
                        try
                        {
                            File.Copy(backupPath, tmpRestore, true);
                            EmbeddedAssets.ReplaceFileAtomic(tmpRestore, asarPath);
                        }
                        finally
                        {
                            try { if (File.Exists(tmpRestore)) File.Delete(tmpRestore); } catch { }
                        }
                        try
                        {
                            File.Delete(backupPath);
                        }
                        catch (Exception delEx)
                        {
                            Log("[경고] 백업 파일 삭제 실패 (수동 삭제 가능): " + delEx.Message);
                        }
                    }
                    else
                    {
                        Log("언어팩 훅 제거 중...");
                        string mainJs = AsarPatcher.ReadFileText(asarPath, "dist/main.js");
                        string preloadJs = AsarPatcher.ReadFileText(asarPath, "dist/preload.js");
                        if (string.IsNullOrEmpty(mainJs) || string.IsNullOrEmpty(preloadJs))
                        {
                            throw new InvalidOperationException("app.asar 내부에서 dist/main.js 또는 dist/preload.js를 읽지 못했습니다.");
                        }
                        string tmpAsar = asarPath + ".langpack.tmp";
                        try
                        {
                            AsarPatcher.RewriteAsar(asarPath, tmpAsar, new Dictionary<string, string>
                            {
                                { "dist/main.js", HookMarkers.RemoveMainHook(mainJs) },
                                { "dist/preload.js", HookMarkers.RemovePreloadHook(preloadJs) }
                            });
                            EmbeddedAssets.ReplaceFileAtomic(tmpAsar, asarPath);
                        }
                        finally
                        {
                            try { if (File.Exists(tmpAsar)) File.Delete(tmpAsar); } catch { }
                        }
                    }
                    SetBusy(true, 95);
                    Log("원본 상태로 복구 완료!");
                });

                SetBusy(false, 100);
                RefreshStatus();
                if (IsDisposed) return;

                if (wasRunning) RelaunchAntigravity();
                Msg.Info(this, "Antigravity가 원본 상태로 완전히 복구되었습니다.", "복구 완료");
            }
            catch (Exception ex)
            {
                SetBusy(false, 0);
                RefreshStatus();
                Log("[오류] " + ex.Message);
                if (!IsDisposed)
                {
                    Msg.Error(this, "복구 중 오류가 발생했습니다:\n" + ex.Message, "오류");
                }
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunSelfTest();
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        private static int RunSelfTest()
        {
            try
            {
                var locales = EmbeddedAssets.GetAvailableLocales();
                if (locales.Count < 16)
                {
                    throw new Exception("Expected at least 16 embedded locales, got " + locales.Count);
                }

                string domEngine = EmbeddedAssets.ReadResourceText("dom-engine.js");
                string mainBridge = EmbeddedAssets.ReadResourceText("main-bridge.js");
                string pathsJs = EmbeddedAssets.ReadResourceText("paths.js");
                if (domEngine.Length < 1000 || mainBridge.Length < 1000 || pathsJs.Length < 500)
                {
                    throw new Exception("Embedded resources appear truncated.");
                }

                string appDir = AppLocator.FindDefaultAppDir();
                if (appDir != null)
                {
                    string realAsar = AppLocator.GetAsarPath(appDir);
                    string origMain = AsarPatcher.ReadFileText(realAsar, "dist/main.js");
                    string origPreload = AsarPatcher.ReadFileText(realAsar, "dist/preload.js");
                    string origMenu = AsarPatcher.ReadFileText(realAsar, "dist/menu.js");

                    string tmpOut = Path.Combine(Path.GetTempPath(), "agy-cs-selftest-" + Guid.NewGuid().ToString("N") + ".asar");
                    try
                    {
                        AsarPatcher.RewriteAsar(realAsar, tmpOut, new Dictionary<string, string>
                        {
                            { "dist/main.js", HookMarkers.ApplyMainHook(origMain) },
                            { "dist/preload.js", HookMarkers.ApplyPreloadHook(origPreload, domEngine) }
                        });

                        string patchedMain = AsarPatcher.ReadFileText(tmpOut, "dist/main.js");
                        string patchedPreload = AsarPatcher.ReadFileText(tmpOut, "dist/preload.js");
                        string untouchedMenu = AsarPatcher.ReadFileText(tmpOut, "dist/menu.js");

                        if (!HookMarkers.HasMainHook(patchedMain) || !HookMarkers.HasPreloadHook(patchedPreload))
                        {
                            throw new Exception("Hook markers not found after C# ASAR rewrite.");
                        }
                        if (!string.Equals(origMenu, untouchedMenu, StringComparison.Ordinal))
                        {
                            throw new Exception("Untouched file dist/menu.js corrupted after rewrite.");
                        }
                    }
                    finally
                    {
                        try { if (File.Exists(tmpOut)) File.Delete(tmpOut); } catch { }
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "agy-selftest-err.txt"), ex.ToString());
                return 1;
            }
        }
    }
}
