using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using LanguagePackSetup.Models;
using LanguagePackSetup.Services;
using LanguagePackSetup.ViewModels;
using LanguagePackSetup.Views;

namespace LanguagePackSetup
{
    /// <summary>
    /// Opens the window. With --install [language|auto], --restore or --status it
    /// works without one. --app "folder" picks the Antigravity folder in both cases.
    /// </summary>
    public partial class App : Application
    {
        private sealed class ConsoleProgress : IProgress<InstallStep>
        {
            public void Report(InstallStep step)
            {
                Console.WriteLine(Strings.Get(step.TextKey));
            }
        }

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int processId);

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            int at = Array.IndexOf(e.Args, "--app");
            string appDir = at >= 0 && at + 1 < e.Args.Length ? e.Args[at + 1].Trim('"') : LanguagePackInstaller.FindAppDir();
            string action = e.Args.FirstOrDefault(a => a == "--install" || a == "--restore" || a == "--status");
            if (action != null)
            {
                Shutdown(RunWithoutWindow(action, e.Args, appDir));
                return;
            }
            var window = new MainWindow();
            window.DataContext = new MainViewModel(window, LanguagePackInstaller.IsAppDir(appDir) ? appDir : null);
            window.Show();
        }

        private static int RunWithoutWindow(string action, string[] args, string appDir)
        {
            AttachConsole(-1);
            try
            {
                if (!LanguagePackInstaller.IsAppDir(appDir)) throw new IOException(Strings.Get("StatusMissing"));
                var installer = new LanguagePackInstaller(appDir);
                if (action == "--install")
                {
                    string locale = args.SkipWhile(a => a != "--install").Skip(1).FirstOrDefault();
                    if (locale == null || locale.StartsWith("--")) locale = LanguagePackInstaller.CurrentLocale();
                    else if (locale != "auto" && LanguagePackInstaller.ReadLanguages().All(l => l.Code != locale)) throw new ArgumentException("Unknown language: " + locale);
                    installer.Install(locale, new ConsoleProgress());
                }
                else if (action == "--restore")
                {
                    installer.Restore(new ConsoleProgress());
                }
                var state = installer.ReadState();
                Console.WriteLine(Strings.Get(state.IsInstalled ? "StatusInstalled" : "StatusNew", state.Version));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }
    }
}
