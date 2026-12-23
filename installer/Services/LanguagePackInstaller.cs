using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using LanguagePackSetup.Models;
using Microsoft.Win32;

namespace LanguagePackSetup.Services
{
    /// <summary>Finds Antigravity, applies the language pack and undoes it. No UI in here.</summary>
    internal sealed class LanguagePackInstaller
    {
        private const string MainPath = "dist/main.js";
        private const string PreloadPath = "dist/preload.js";
        private const int MoveReplaceExisting = 1;
        private const int MoveWriteThrough = 8;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string from, string to, int flags);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(int access, bool inherit, int processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        private readonly string _asar;
        private readonly string _backup;

        public string AppDir { get; private set; }

        public LanguagePackInstaller(string appDir)
        {
            AppDir = Path.GetFullPath(appDir).TrimEnd('\\');
            _asar = Path.Combine(AppDir, "resources", "app.asar");
            _backup = _asar + ".langpack.bak";
        }

        public static bool IsAppDir(string dir)
        {
            return !string.IsNullOrEmpty(dir)
                && dir.IndexOfAny(Path.GetInvalidPathChars()) < 0
                && File.Exists(Path.Combine(dir, "resources", "app.asar"))
                && File.Exists(Path.Combine(dir, "Antigravity.exe"));
        }

        /// <summary>Where Windows says Antigravity is installed, then the usual folders.</summary>
        public static string FindAppDir()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            return RegisteredDirs().Concat(new[]
            {
                Path.Combine(local, "Programs", "Antigravity"),
                Path.Combine(programs, "Antigravity"),
                Path.Combine(programs, "Google", "Antigravity")
            }).FirstOrDefault(IsAppDir);
        }

        private static IEnumerable<string> RegisteredDirs()
        {
            const string uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                using (var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var list = root.OpenSubKey(uninstall))
                {
                    if (list == null) continue;
                    foreach (string name in list.GetSubKeyNames())
                    {
                        using (var entry = list.OpenSubKey(name))
                        {
                            string title = entry == null ? null : entry.GetValue("DisplayName") as string;
                            if (title == null || !title.StartsWith("Antigravity", StringComparison.OrdinalIgnoreCase)) continue;
                            // The icon is "C:\...\Antigravity.exe,0".
                            var icon = Regex.Match(entry.GetValue("DisplayIcon") as string ?? "", "^\"?(.+)\\\\[^\\\\]+\\.exe", RegexOptions.IgnoreCase);
                            if (icon.Success) yield return icon.Groups[1].Value;
                            var location = entry.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(location)) yield return location.Trim('"');
                        }
                    }
                }
            }
        }

        private static string ReadResource(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>"Follow the system" first, then every language by its own name.</summary>
        public static List<LanguageOption> ReadLanguages()
        {
            var languages = new List<LanguageOption> { new LanguageOption(null, Strings.Get("SystemLanguage"), null) };
            foreach (var pair in new JavaScriptSerializer().Deserialize<Dictionary<string, string[]>>(ReadResource("languages.json")))
            {
                languages.Add(new LanguageOption(pair.Key, pair.Value[0], pair.Value[1]));
            }
            return languages;
        }

        /// <summary>The language the app is set to now, or null when it follows the system.</summary>
        public static string CurrentLocale()
        {
            try
            {
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Antigravity", "app_storage.json");
                var match = Regex.Match(File.Exists(file) ? File.ReadAllText(file) : "", "\"agy\\.locale\"\\s*:\\s*\"([A-Za-z0-9-]+)\"");
                return match.Success ? match.Groups[1].Value : LegacyLocale();
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>The language chosen in v0.1.x, so an upgrade keeps it.</summary>
        private static string LegacyLocale()
        {
            string file = Path.Combine(LegacyDir, "config.json");
            if (!File.Exists(file)) return null;
            string config = File.ReadAllText(file);
            var match = Regex.Match(config, "\"locale\"\\s*:\\s*\"([A-Za-z0-9-]+)\"");
            return match.Success && !Regex.IsMatch(config, "\"enabled\"\\s*:\\s*false") ? match.Groups[1].Value : null;
        }

        private static string LegacyDir
        {
            get { return Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? "", ".antigravity-langpack"); }
        }

        /// <summary>The offered language closest to the one Windows uses, English when there is none.</summary>
        public static string SystemLocale(IEnumerable<string> offered)
        {
            var codes = offered.Where(c => c != null).ToList();
            var culture = CultureInfo.CurrentUICulture;
            string language = culture.TwoLetterISOLanguageName;
            if (language == "zh") return culture.Parent.Name == "zh-Hant" || culture.Name == "zh-Hant" ? "zh-TW" : "zh-CN";
            if (language == "pt") return "pt-BR";
            if (language == "es") return culture.Name == "es-ES" || culture.Name == "es" ? "es" : "es-419";
            return codes.FirstOrDefault(c => c == language) ?? "en";
        }

        public AppState ReadState()
        {
            return ReadState(_asar);
        }

        private static AppState ReadState(string asar)
        {
            try
            {
                return ParseState(asar);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is InvalidCastException)
            {
                throw new InvalidDataException(Strings.Get("UnknownLayout"), ex);
            }
        }

        private static AppState ParseState(string asar)
        {
            var state = new AppState
            {
                MainJs = AsarPatcher.ReadFileText(asar, MainPath),
                PreloadJs = AsarPatcher.ReadFileText(asar, PreloadPath)
            };
            if (string.IsNullOrEmpty(state.MainJs) || string.IsNullOrEmpty(state.PreloadJs))
            {
                throw new InvalidDataException(Strings.Get("UnknownLayout"));
            }
            var package = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(AsarPatcher.ReadFileText(asar, "package.json") ?? "{}");
            object version;
            state.Version = package.TryGetValue("version", out version) ? Convert.ToString(version) : "";
            bool main = HookMarkers.HasMainHook(state.MainJs);
            bool preload = HookMarkers.HasPreloadHook(state.PreloadJs);
            state.IsInstalled = main && preload;
            state.IsTouched = main || preload;
            return state;
        }

        /// <param name="locale">Language to switch to once, "auto" for the system's; null keeps the current one.</param>
        public void Install(string locale, IProgress<InstallStep> progress)
        {
            progress.Report(new InstallStep("StepBackup", 20));
            var state = ReadState();
            // An untouched file is the current original: after an app update the
            // old backup belongs to another version and must be replaced.
            if (!state.IsTouched) ReplaceFile(_backup, tmp => File.Copy(_asar, tmp, true));

            progress.Report(new InstallStep("StepApply", 55));
            string install = locale == null ? "null" : new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "id", DateTime.UtcNow.Ticks.ToString() },
                { "locale", locale == "auto" ? null : locale }
            });
            string preloadHook = ReadResource("preload-hook.js").Replace("\"__AGY_LANGPACK_INSTALL__\"", install);
            Rewrite(
                HookMarkers.ApplyMainHook(state.MainJs, ReadResource("main-hook.js")),
                HookMarkers.ApplyPreloadHook(state.PreloadJs, preloadHook));

            progress.Report(new InstallStep("StepFinish", 90));
            RemoveLegacyData();
        }

        public void Restore(IProgress<InstallStep> progress)
        {
            progress.Report(new InstallStep("StepRestore", 40));
            var state = ReadState();
            if (state.IsTouched)
            {
                if (IsUsableBackup(state.Version))
                {
                    ReplaceFile(_asar, tmp => File.Copy(_backup, tmp, true));
                }
                else
                {
                    Rewrite(HookMarkers.RemoveMainHook(state.MainJs), HookMarkers.RemovePreloadHook(state.PreloadJs));
                }
            }
            // Untouched means the app was updated since: the backup is an older version.
            TryDelete(_backup);
            RemoveLegacyData();
            progress.Report(new InstallStep("StepFinish", 90));
        }

        private bool IsUsableBackup(string version)
        {
            if (!File.Exists(_backup)) return false;
            try
            {
                var backup = ReadState(_backup);
                return !backup.IsTouched && backup.Version == version && AsarPatcher.IsIntact(_backup);
            }
            catch (Exception ex)
            {
                // Unreadable in any way: the hooks are cut out instead.
                Trace.WriteLine("Backup not used: " + ex.Message);
                return false;
            }
        }

        /// <summary>Checks the new file before it replaces the app's own.</summary>
        private void Rewrite(string mainJs, string preloadJs)
        {
            ReplaceFile(_asar, tmp =>
            {
                AsarPatcher.RewriteAsar(_asar, tmp, new Dictionary<string, string>
                {
                    { MainPath, mainJs },
                    { PreloadPath, preloadJs }
                });
                var written = ReadState(tmp);
                if (written.MainJs != mainJs || written.PreloadJs != preloadJs)
                {
                    throw new InvalidDataException(Strings.Get("VerifyFailed"));
                }
            });
        }

        private static void TryDelete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException ex)
            {
                Trace.WriteLine("Left in place: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Trace.WriteLine("Left in place: " + ex.Message);
            }
        }

        /// <summary>Writes next to the target and swaps, so a failure never leaves half a file.</summary>
        private static void ReplaceFile(string target, Action<string> write)
        {
            string tmp = target + ".langpack.tmp";
            try
            {
                write(tmp);
                if (!AsarPatcher.IsIntact(tmp)) throw new InvalidDataException(Strings.Get("VerifyFailed"));
                // One step for Windows: the target is always either the old or the new file.
                if (!MoveFileEx(tmp, target, MoveReplaceExisting | MoveWriteThrough))
                {
                    int code = Marshal.GetLastWin32Error();
                    const int accessDenied = 5;
                    if (code == accessDenied)
                    {
                        // Windows says the same for a file in use: opening it tells which one it is.
                        using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        {
                            throw new UnauthorizedAccessException();
                        }
                    }
                    throw new IOException(new Win32Exception(code).Message, unchecked((int)0x80070000) | code);
                }
            }
            finally
            {
                TryDelete(tmp);
            }
        }

        /// <summary>Removes what v0.1.x left in the user's folder; anything else stays.</summary>
        private static void RemoveLegacyData()
        {
            string dir = LegacyDir;
            if (!Directory.Exists(dir)) return;
            try
            {
                foreach (string name in new[] { "app", "collected" })
                {
                    string sub = Path.Combine(dir, name);
                    if (Directory.Exists(sub)) Directory.Delete(sub, true);
                }
                File.Delete(Path.Combine(dir, "config.json"));
                File.Delete(Path.Combine(dir, "runtime.json"));
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
            catch (IOException ex)
            {
                Trace.WriteLine("Legacy data left in place: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Trace.WriteLine("Legacy data left in place: " + ex.Message);
            }
        }

        /// <summary>Processes started from this installation, including its helpers.</summary>
        private List<Process> RunningProcesses()
        {
            var found = new List<Process>();
            foreach (var process in Process.GetProcesses())
            {
                if (ImagePath(process.Id).StartsWith(AppDir + "\\", StringComparison.OrdinalIgnoreCase)) found.Add(process);
                else process.Dispose();
            }
            return found;
        }

        /// <summary>Also works for processes that run as administrator; empty for protected ones.</summary>
        private static string ImagePath(int processId)
        {
            const int queryLimitedInformation = 0x1000;
            IntPtr handle = OpenProcess(queryLimitedInformation, false, processId);
            if (handle == IntPtr.Zero) return "";
            try
            {
                var path = new StringBuilder(1024);
                int length = path.Capacity;
                return QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : "";
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        public bool IsRunning()
        {
            var running = RunningProcesses();
            running.ForEach(p => p.Dispose());
            return running.Count > 0;
        }

        public void Stop()
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var running = RunningProcesses();
                if (running.Count == 0) return;
                foreach (var process in running)
                {
                    using (process)
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (Win32Exception ex)
                        {
                            Trace.WriteLine("Still closing: " + ex.Message);
                        }
                        catch (InvalidOperationException ex)
                        {
                            Trace.WriteLine("Already closed: " + ex.Message);
                        }
                    }
                }
                Thread.Sleep(400);
            }
            throw new IOException(Strings.Get("StillRunning"));
        }

        /// <returns>False when Windows did not start it.</returns>
        public bool TryLaunch()
        {
            string exe = Path.Combine(AppDir, "Antigravity.exe");
            var start = new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = AppDir };
            using (var identity = WindowsIdentity.GetCurrent())
            {
                // The desktop starts it with the user's normal rights, not the installer's.
                bool isElevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                if (isElevated) start = new ProcessStartInfo("explorer.exe", "\"" + exe + "\"");
            }
            try
            {
                using (Process.Start(start))
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is InvalidOperationException)
            {
                Trace.WriteLine("Not started: " + ex.Message);
                return false;
            }
        }
    }
}
