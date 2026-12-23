using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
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

    internal static class NativeUi
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        public static void EnableDpiAwareness()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[agy-langpack] SetProcessDPIAware failed: " + ex.Message);
            }
        }

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int useDark = 1;
                if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine("[agy-langpack] EnableDarkTitleBar failed: " + ex.Message);
            }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return path;
            }
            int maxR = Math.Min(bounds.Width, bounds.Height) / 2;
            int r = Math.Min(radius, maxR);
            if (r <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int d = r * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Icon CreateAppIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var bgPath = CreateRoundedRect(new Rectangle(1, 1, 29, 29), 7))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 32, 32),
                    Color.FromArgb(59, 130, 246), Color.FromArgb(99, 102, 241), 45f))
                {
                    g.FillPath(brush, bgPath);
                }
                using (var pen = new Pen(Color.White, 1.8f))
                {
                    g.DrawEllipse(pen, 7, 7, 17, 17);
                    g.DrawEllipse(pen, 11.5f, 7, 8f, 17f);
                    g.DrawLine(pen, 7.5f, 15.5f, 23.5f, 15.5f);
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var tempIcon = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tempIcon.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }

    internal sealed class RoundedCard : Panel
    {
        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }

        public RoundedCard()
        {
            CornerRadius = 12;
            FillColor = Color.FromArgb(22, 25, 34);
            BorderColor = Color.FromArgb(40, 46, 61);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = NativeUi.CreateRoundedRect(rect, CornerRadius))
            using (var fill = new SolidBrush(FillColor))
            using (var border = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
        }
    }

    internal sealed class ModernButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressColor { get; set; }
        public Color DisabledFillColor { get; set; }
        public Color BorderColor { get; set; }
        public Color TextColor { get; set; }
        public Color DisabledTextColor { get; set; }

        public ModernButton()
        {
            CornerRadius = 9;
            FillColor = Color.FromArgb(37, 99, 235);
            HoverColor = Color.FromArgb(59, 130, 246);
            PressColor = Color.FromArgb(29, 78, 216);
            DisabledFillColor = Color.FromArgb(30, 34, 46);
            BorderColor = Color.Transparent;
            TextColor = Color.White;
            DisabledTextColor = Color.FromArgb(100, 110, 130);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = !Enabled ? DisabledFillColor : (_pressed ? PressColor : (_hovered ? HoverColor : FillColor));
            Color fg = Enabled ? TextColor : DisabledTextColor;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = NativeUi.CreateRoundedRect(rect, CornerRadius))
            using (var fill = new SolidBrush(bg))
            {
                e.Graphics.FillPath(fill, path);
                if (BorderColor != Color.Transparent)
                {
                    using (var pen = new Pen(BorderColor, 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            );
        }
    }

    internal sealed class StatusPill : Control
    {
        public Color DotColor { get; set; }
        public Color PillBgColor { get; set; }
        public Color PillTextColor { get; set; }

        public StatusPill()
        {
            DotColor = Color.FromArgb(148, 163, 184);
            PillBgColor = Color.FromArgb(30, 35, 48);
            PillTextColor = Color.FromArgb(203, 213, 225);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = Math.Max(4, (Height - 1) / 2);
            using (var path = NativeUi.CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), radius))
            using (var fill = new SolidBrush(PillBgColor))
            {
                e.Graphics.FillPath(fill, path);
            }
            using (var dot = new SolidBrush(DotColor))
            {
                e.Graphics.FillEllipse(dot, 10, (Height - 7) / 2, 7, 7);
            }
            var textRect = new Rectangle(22, 0, Width - 28, Height);
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                textRect,
                PillTextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            );
        }
    }

    internal sealed class SlimProgressBar : Control
    {
        private int _value;
        public int Value
        {
            get { return _value; }
            set
            {
                _value = Math.Max(0, Math.Min(100, value));
                Invalidate();
            }
        }

        public SlimProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(14, 16, 22);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int r = Math.Max(2, Height / 2);
            using (var trackPath = NativeUi.CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), r))
            using (var trackBrush = new SolidBrush(Color.FromArgb(30, 34, 46)))
            {
                e.Graphics.FillPath(trackBrush, trackPath);
            }
            if (_value > 0)
            {
                int fillW = Math.Max(Height, (int)((Width - 1) * (_value / 100.0)));
                using (var barPath = NativeUi.CreateRoundedRect(new Rectangle(0, 0, fillW, Height - 1), r))
                using (var barBrush = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, fillW), Math.Max(1, Height)),
                    Color.FromArgb(59, 130, 246), Color.FromArgb(99, 102, 241), 0f))
                {
                    e.Graphics.FillPath(barBrush, barPath);
                }
            }
        }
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
            try
            {
                File.WriteAllText(tmpPath, content, Utf8NoBom);
                ReplaceFileAtomic(tmpPath, targetPath);
            }
            finally
            {
                try
                {
                    if (File.Exists(tmpPath)) File.Delete(tmpPath);
                }
                catch (Exception ex)
                {
                    Trace.WriteLine("[agy-langpack] Temp file cleanup failed (" + tmpPath + "): " + ex.Message);
                }
            }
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

        public static int GetLanguageCount()
        {
            return GetAvailableLocales().Count;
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
        private readonly List<IDisposable> _ownedGdi = new List<IDisposable>();
        private string _appDir;
        private bool _isBusy;
        private bool _canUninstall;
        private bool _logExpanded;
        private int _compactHeight = 408;
        private int _expandedHeight = 548;

        private readonly StatusPill _statusPill;
        private readonly Label _lblPathVal;
        private readonly Label _lblLiveStatus;
        private readonly ComboBox _cmbDefaultLang;
        private readonly ModernButton _btnBrowse;
        private readonly ModernButton _btnInstall;
        private readonly ModernButton _btnUninstall;
        private readonly ModernButton _btnOpenFolder;
        private readonly ModernButton _btnToggleLog;
        private readonly CheckBox _chkCollect;
        private readonly SlimProgressBar _progress;
        private readonly RoundedCard _logCard;
        private readonly TextBox _txtLog;

        private Font TrackFont(string family, float size, FontStyle style)
        {
            var f = new Font(family, size, style);
            _ownedGdi.Add(f);
            return f;
        }

        public MainForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Antigravity Language Pack";
            var appIcon = NativeUi.CreateAppIcon();
            _ownedGdi.Add(appIcon);
            Icon = appIcon;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(500, _compactHeight);
            BackColor = Color.FromArgb(14, 16, 22);
            ForeColor = Color.FromArgb(241, 245, 249);
            Font = TrackFont("Malgun Gothic", 9.5f, FontStyle.Regular);

            var fontTitle = TrackFont("Malgun Gothic", 15f, FontStyle.Bold);
            var fontSub = TrackFont("Malgun Gothic", 8.8f, FontStyle.Regular);
            var fontSection = TrackFont("Malgun Gothic", 8.5f, FontStyle.Bold);
            var fontBody = TrackFont("Malgun Gothic", 9.2f, FontStyle.Regular);
            var fontSmall = TrackFont("Malgun Gothic", 8.4f, FontStyle.Regular);
            var fontInstallBtn = TrackFont("Malgun Gothic", 10f, FontStyle.Bold);
            var fontRestoreBtn = TrackFont("Malgun Gothic", 9.5f, FontStyle.Bold);
            var fontLog = TrackFont("Consolas", 8.5f, FontStyle.Regular);

            // 상단 헤더 영역 (여백 중심의 미니멀 다크 레이아웃)
            var lblTitle = new Label
            {
                Text = "Antigravity Language Pack",
                ForeColor = Color.FromArgb(248, 250, 252),
                Font = fontTitle,
                AutoSize = true,
                Location = new Point(24, 22),
                BackColor = Color.Transparent
            };
            Controls.Add(lblTitle);

            var lblSub = new Label
            {
                Text = string.Format("{0}개 언어 지원 · 설정(Settings)에서 언제든 실시간 전환", EmbeddedAssets.GetLanguageCount()),
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = fontSub,
                AutoSize = true,
                Location = new Point(25, 53),
                BackColor = Color.Transparent
            };
            Controls.Add(lblSub);

            _statusPill = new StatusPill
            {
                Location = new Point(24, 80),
                Size = new Size(210, 24),
                Font = fontSmall,
                Text = "확인 중..."
            };
            Controls.Add(_statusPill);

            // 메인 설정 카드 (Antigravity 설정 카드와 동일한 다크 라운드 스타일)
            var mainCard = new RoundedCard
            {
                Location = new Point(24, 118),
                Size = new Size(452, 134),
                CornerRadius = 12,
                FillColor = Color.FromArgb(21, 24, 33),
                BorderColor = Color.FromArgb(40, 46, 61)
            };

            var lblPathCap = new Label
            {
                Text = "대상 앱 경로",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = fontSection,
                AutoSize = true,
                Location = new Point(16, 14),
                BackColor = Color.Transparent
            };
            mainCard.Controls.Add(lblPathCap);

            _lblPathVal = new Label
            {
                Text = "-",
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = fontBody,
                Location = new Point(16, 34),
                Size = new Size(348, 22),
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            mainCard.Controls.Add(_lblPathVal);

            _btnBrowse = new ModernButton
            {
                Text = "변경",
                Location = new Point(374, 24),
                Size = new Size(62, 30),
                CornerRadius = 7,
                FillColor = Color.FromArgb(32, 37, 50),
                HoverColor = Color.FromArgb(45, 52, 69),
                PressColor = Color.FromArgb(26, 30, 42),
                BorderColor = Color.FromArgb(55, 63, 82),
                TextColor = Color.FromArgb(226, 232, 240),
                Font = fontSmall
            };
            _btnBrowse.Click += OnBrowseClick;
            mainCard.Controls.Add(_btnBrowse);

            // 카드 내부 구분선
            var divider = new Panel
            {
                Location = new Point(16, 67),
                Size = new Size(420, 1),
                BackColor = Color.FromArgb(36, 41, 55)
            };
            mainCard.Controls.Add(divider);

            var lblLangCap = new Label
            {
                Text = "초기 표시 언어",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = fontSection,
                AutoSize = true,
                Location = new Point(16, 80),
                BackColor = Color.Transparent
            };
            mainCard.Controls.Add(lblLangCap);

            var lblLangSub = new Label
            {
                Text = "설치 후 앱 설정에서 변경 가능",
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = fontSmall,
                AutoSize = true,
                Location = new Point(16, 100),
                BackColor = Color.Transparent
            };
            mainCard.Controls.Add(lblLangSub);

            _cmbDefaultLang = new ComboBox
            {
                Location = new Point(236, 86),
                Size = new Size(200, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 34, 46),
                ForeColor = Color.FromArgb(241, 245, 249),
                Font = fontBody
            };
            foreach (var opt in EmbeddedAssets.GetAvailableLocales())
            {
                _cmbDefaultLang.Items.Add(opt);
            }
            if (_cmbDefaultLang.Items.Count > 0) _cmbDefaultLang.SelectedIndex = 0;
            mainCard.Controls.Add(_cmbDefaultLang);

            Controls.Add(mainCard);

            // 주요 버튼 2개 (둥근 모던 CTA)
            _btnInstall = new ModernButton
            {
                Text = "언어팩 설치 / 업데이트",
                Location = new Point(24, 268),
                Size = new Size(276, 46),
                CornerRadius = 10,
                FillColor = Color.FromArgb(59, 130, 246),
                HoverColor = Color.FromArgb(79, 146, 252),
                PressColor = Color.FromArgb(37, 99, 235),
                TextColor = Color.White,
                Font = fontInstallBtn
            };
            _btnInstall.Click += OnInstallClick;
            Controls.Add(_btnInstall);

            _btnUninstall = new ModernButton
            {
                Text = "원본으로 복구",
                Location = new Point(312, 268),
                Size = new Size(164, 46),
                CornerRadius = 10,
                FillColor = Color.FromArgb(26, 30, 41),
                HoverColor = Color.FromArgb(38, 44, 59),
                PressColor = Color.FromArgb(20, 23, 33),
                BorderColor = Color.FromArgb(48, 55, 72),
                TextColor = Color.FromArgb(226, 232, 240),
                Font = fontRestoreBtn
            };
            _btnUninstall.Click += OnUninstallClick;
            Controls.Add(_btnUninstall);

            // 슬림 프로그레스바 + 한 줄 상태 메시지
            _progress = new SlimProgressBar
            {
                Location = new Point(24, 328),
                Size = new Size(452, 5),
                Value = 0
            };
            Controls.Add(_progress);

            _lblLiveStatus = new Label
            {
                Text = "준비 완료",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = fontSmall,
                Location = new Point(24, 339),
                Size = new Size(452, 20),
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            Controls.Add(_lblLiveStatus);

            // 하단 보조 도구 바
            _chkCollect = new CheckBox
            {
                Text = "미번역 자동 수집",
                Location = new Point(25, 371),
                AutoSize = true,
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Color.Transparent,
                Font = fontSmall
            };
            _chkCollect.CheckedChanged += OnCollectChanged;
            Controls.Add(_chkCollect);

            _btnOpenFolder = new ModernButton
            {
                Text = "언어팩 폴더",
                Location = new Point(282, 366),
                Size = new Size(92, 28),
                CornerRadius = 7,
                FillColor = Color.FromArgb(21, 24, 33),
                HoverColor = Color.FromArgb(32, 37, 50),
                PressColor = Color.FromArgb(17, 20, 28),
                BorderColor = Color.FromArgb(40, 46, 61),
                TextColor = Color.FromArgb(186, 198, 214),
                Font = fontSmall
            };
            _btnOpenFolder.Click += OnOpenFolderClick;
            Controls.Add(_btnOpenFolder);

            _btnToggleLog = new ModernButton
            {
                Text = "상세 로그 ▾",
                Location = new Point(382, 366),
                Size = new Size(94, 28),
                CornerRadius = 7,
                FillColor = Color.FromArgb(21, 24, 33),
                HoverColor = Color.FromArgb(32, 37, 50),
                PressColor = Color.FromArgb(17, 20, 28),
                BorderColor = Color.FromArgb(40, 46, 61),
                TextColor = Color.FromArgb(186, 198, 214),
                Font = fontSmall
            };
            _btnToggleLog.Click += OnToggleLogClick;
            Controls.Add(_btnToggleLog);

            // 접이식 로그 카드 (기본 숨김)
            _logCard = new RoundedCard
            {
                Location = new Point(24, 408),
                Size = new Size(452, 122),
                CornerRadius = 10,
                FillColor = Color.FromArgb(10, 12, 17),
                BorderColor = Color.FromArgb(35, 40, 54),
                Visible = false
            };

            _txtLog = new TextBox
            {
                Location = new Point(10, 8),
                Size = new Size(432, 106),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(10, 12, 17),
                ForeColor = Color.FromArgb(186, 198, 214),
                BorderStyle = BorderStyle.None,
                Font = fontLog
            };
            _logCard.Controls.Add(_txtLog);
            Controls.Add(_logCard);

            ResumeLayout(false);
            PerformLayout();
            _compactHeight = _btnToggleLog.Bottom + 16;
            _expandedHeight = _logCard.Bottom + 16;
            ClientSize = new Size(ClientSize.Width, _compactHeight);

            _appDir = AppLocator.FindDefaultAppDir();
            LoadConfigToUi();
            RefreshStatus();
            Log("준비 완료. 설치 후 Antigravity 설정(일반 → Application)에서 언어를 변경할 수 있습니다.");
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                base.Dispose(disposing);
            }
            finally
            {
                if (disposing)
                {
                    foreach (var item in _ownedGdi)
                    {
                        try
                        {
                            item.Dispose();
                        }
                        catch (Exception ex)
                        {
                            Trace.WriteLine("[agy-langpack] GDI dispose error: " + ex.Message);
                        }
                    }
                    _ownedGdi.Clear();
                }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeUi.EnableDarkTitleBar(Handle);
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

        private void OnToggleLogClick(object sender, EventArgs e)
        {
            _logExpanded = !_logExpanded;
            _logCard.Visible = _logExpanded;
            _btnToggleLog.Text = _logExpanded ? "상세 로그 ▴" : "상세 로그 ▾";
            ClientSize = new Size(ClientSize.Width, _logExpanded ? _expandedHeight : _compactHeight);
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
                try
                {
                    BeginInvoke(new Action<string>(Log), msg);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (InvalidOperationException)
                {
                    return;
                }
                return;
            }
            _lblLiveStatus.Text = msg;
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
                try
                {
                    BeginInvoke(new Action<bool, int>(SetBusy), busy, progress);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (InvalidOperationException)
                {
                    return;
                }
                return;
            }
            _isBusy = busy;
            bool hasAsar = AppLocator.GetAsarPath(_appDir) != null;
            _btnInstall.Enabled = !busy && hasAsar;
            _btnUninstall.Enabled = !busy && hasAsar && _canUninstall;
            _btnBrowse.Enabled = !busy;
            _cmbDefaultLang.Enabled = !busy;
            _chkCollect.Enabled = !busy;
            if (progress >= 0 && progress <= 100) _progress.Value = progress;
        }

        private void SetStatusBadge(string text, Color dotColor, Color bgColor, Color textColor)
        {
            _statusPill.Text = text;
            _statusPill.DotColor = dotColor;
            _statusPill.PillBgColor = bgColor;
            _statusPill.PillTextColor = textColor;
            int w = TextRenderer.MeasureText(text, _statusPill.Font).Width + 36;
            _statusPill.Width = Math.Max(140, Math.Min(452, w));
            _statusPill.Invalidate();
        }

        private void RefreshStatus()
        {
            if (IsDisposed) return;
            string asarPath = AppLocator.GetAsarPath(_appDir);
            if (asarPath == null)
            {
                _lblPathVal.Text = "Antigravity 폴더를 찾지 못했습니다 (변경 버튼으로 지정)";
                SetStatusBadge("Antigravity 미감지", Color.FromArgb(248, 113, 113), Color.FromArgb(45, 22, 26), Color.FromArgb(252, 165, 165));
                _canUninstall = false;
                _btnInstall.Enabled = false;
                _btnUninstall.Enabled = false;
                return;
            }

            _lblPathVal.Text = _appDir;
            try
            {
                string pkgJson = AsarPatcher.ReadFileText(asarPath, "package.json");
                string versionText = "";
                if (!string.IsNullOrEmpty(pkgJson))
                {
                    var ser = new JavaScriptSerializer();
                    var pkg = ser.Deserialize<Dictionary<string, object>>(pkgJson);
                    if (pkg != null && pkg.ContainsKey("version"))
                    {
                        versionText = "v" + Convert.ToString(pkg["version"]);
                    }
                }

                string mainJs = AsarPatcher.ReadFileText(asarPath, "dist/main.js") ?? "";
                string preloadJs = AsarPatcher.ReadFileText(asarPath, "dist/preload.js") ?? "";
                bool installed = HookMarkers.HasMainHook(mainJs) && HookMarkers.HasPreloadHook(preloadJs);
                bool hasBackup = File.Exists(AppLocator.GetBackupPath(asarPath));

                string verSuffix = string.IsNullOrEmpty(versionText) ? "" : " · " + versionText;
                if (installed)
                {
                    SetStatusBadge("언어팩 설치됨" + verSuffix, Color.FromArgb(52, 211, 153), Color.FromArgb(16, 43, 36), Color.FromArgb(110, 231, 183));
                }
                else
                {
                    SetStatusBadge("미설치 (원본)" + verSuffix, Color.FromArgb(148, 163, 184), Color.FromArgb(30, 35, 48), Color.FromArgb(203, 213, 225));
                }
                _canUninstall = installed || hasBackup;
                _btnInstall.Enabled = !_isBusy;
                _btnUninstall.Enabled = !_isBusy && _canUninstall;
            }
            catch (Exception ex)
            {
                SetStatusBadge("읽기 오류", Color.FromArgb(248, 113, 113), Color.FromArgb(45, 22, 26), Color.FromArgb(252, 165, 165));
                Log("상태 확인 오류: " + ex.Message);
                _canUninstall = false;
                _btnInstall.Enabled = false;
                _btnUninstall.Enabled = false;
            }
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

        private void SetCollectCheckboxSilently(bool checkedState)
        {
            _chkCollect.CheckedChanged -= OnCollectChanged;
            _chkCollect.Checked = checkedState;
            _chkCollect.CheckedChanged += OnCollectChanged;
        }

        private void OnCollectChanged(object sender, EventArgs e)
        {
            if (_isBusy) return;
            bool targetState = _chkCollect.Checked;
            try
            {
                Dictionary<string, object> cfg;
                string readErr;
                if (!EmbeddedAssets.TryReadConfig(out cfg, out readErr))
                {
                    SetCollectCheckboxSilently(!targetState);
                    Log("[경고] 기존 설정 파일 읽기 실패: " + readErr);
                    return;
                }
                bool enabled = EmbeddedAssets.SafeReadBool(cfg, "enabled", true);
                string locale = cfg.ContainsKey("locale") ? Convert.ToString(cfg["locale"]) : "ko";
                EmbeddedAssets.SaveConfig(enabled, locale, targetState);
                Log(targetState ? "미번역 수집기 ON" : "미번역 수집기 OFF");
            }
            catch (Exception ex)
            {
                SetCollectCheckboxSilently(!targetState);
                Log("설정 저장 실패: " + ex.Message);
            }
        }

        private void OnOpenFolderClick(object sender, EventArgs e)
        {
            try
            {
                string target = Directory.Exists(Path.Combine(EmbeddedAssets.DeployedAppDir, "locales"))
                    ? Path.Combine(EmbeddedAssets.DeployedAppDir, "locales")
                    : EmbeddedAssets.UserDataDir;
                Directory.CreateDirectory(target);
                using (var proc = Process.Start("explorer.exe", "\"" + target + "\""))
                {
                    // Process handle released on dispose
                }
            }
            catch (Exception ex)
            {
                Log("[오류] 폴더 열기 실패: " + ex.Message);
                Msg.Error(this, "언어팩 폴더를 열지 못했습니다:\n" + ex.Message, "폴더 열기 오류");
            }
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
                Log("Antigravity.exe를 찾지 못해 자동 실행을 건너뛰었습니다.");
                return false;
            }
            try
            {
                Log("Antigravity 실행 중...");
                using (var proc = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }))
                {
                    // Process handle released on dispose
                }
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
                    "Antigravity가 현재 실행 중입니다.\n\n안전하게 적용하려면 Antigravity를 종료해야 합니다.\n지금 종료하고 설치 후 자동으로 다시 실행할까요?",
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
                    Log("1/4 다국어 언어팩 배포 중...");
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
                        Log("2/4 최신 원본 app.asar 백업 중...");
                        string tmpBak = backupPath + ".tmp";
                        try
                        {
                            File.Copy(asarPath, tmpBak, true);
                            EmbeddedAssets.ReplaceFileAtomic(tmpBak, backupPath);
                        }
                        finally
                        {
                            try
                            {
                                if (File.Exists(tmpBak)) File.Delete(tmpBak);
                            }
                            catch (Exception tmpEx)
                            {
                                Trace.WriteLine("[agy-langpack] Backup tmp cleanup failed: " + tmpEx.Message);
                            }
                        }
                    }
                    else if (File.Exists(backupPath))
                    {
                        Log("2/4 기존 원본 백업 유지 확인");
                    }
                    else
                    {
                        Log("2/4 백업 없음 (복구 시 훅만 안전하게 제거)");
                    }
                    SetBusy(true, 65);

                    Log("3/4 언어팩 모듈 적용 중...");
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
                        try
                        {
                            if (File.Exists(tmpAsar)) File.Delete(tmpAsar);
                        }
                        catch (Exception tmpEx)
                        {
                            Trace.WriteLine("[agy-langpack] Install tmp cleanup failed: " + tmpEx.Message);
                        }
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
                        tail + "\n\n설정(일반 → Application)에서 언제든 언어를 전환할 수 있습니다.\n(단축키: Ctrl+Alt+L)",
                        "설치 완료"
                    );
                }
                else
                {
                    if (Msg.ConfirmInfo(
                        this,
                        "언어팩 설치가 완료되었습니다!\n\n설정(일반 → Application)에서 언어를 바로 변경할 수 있습니다.\n지금 바로 Antigravity를 실행할까요?",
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
                Log("[오류] " + ioEx.Message);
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
                        Log("원본 백업으로 복구 중...");
                        string tmpRestore = asarPath + ".restore.tmp";
                        try
                        {
                            File.Copy(backupPath, tmpRestore, true);
                            EmbeddedAssets.ReplaceFileAtomic(tmpRestore, asarPath);
                        }
                        finally
                        {
                            try
                            {
                                if (File.Exists(tmpRestore)) File.Delete(tmpRestore);
                            }
                            catch (Exception tmpEx)
                            {
                                Trace.WriteLine("[agy-langpack] Restore tmp cleanup failed: " + tmpEx.Message);
                            }
                        }
                        try
                        {
                            File.Delete(backupPath);
                        }
                        catch (Exception delEx)
                        {
                            Log("[경고] 백업 파일 삭제 실패: " + delEx.Message);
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
                            try
                            {
                                if (File.Exists(tmpAsar)) File.Delete(tmpAsar);
                            }
                            catch (Exception tmpEx)
                            {
                                Trace.WriteLine("[agy-langpack] Uninstall tmp cleanup failed: " + tmpEx.Message);
                            }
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

            NativeUi.EnableDpiAwareness();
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
                        try
                        {
                            if (File.Exists(tmpOut)) File.Delete(tmpOut);
                        }
                        catch (Exception tmpEx)
                        {
                            Trace.WriteLine("[agy-langpack] SelfTest tmp cleanup failed: " + tmpEx.Message);
                        }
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
