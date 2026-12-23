using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using LanguagePackSetup.Models;
using LanguagePackSetup.Services;

namespace LanguagePackSetup.ViewModels
{
    /// <summary>Moves between the screens and runs the installer.</summary>
    public sealed class MainViewModel : ObservableObject
    {
        private readonly IWindowService _window;
        private readonly SetupViewModel _setup;
        private ScreenViewModel _screen;
        private bool _isBusy;

        internal MainViewModel(IWindowService window, string appDir)
        {
            _window = window;
            _setup = new SetupViewModel(window, appDir, Install, AskRestore);
            _screen = _setup;
            CloseCommand = new RelayCommand(window.Close, () => !IsBusy);
            MinimizeCommand = new RelayCommand(window.Minimize);
            BackCommand = new RelayCommand(Back, () => !IsBusy);
        }

        /// <summary>Stays the same on every screen; the left side greets in its language.</summary>
        public SetupViewModel Setup
        {
            get { return _setup; }
        }

        public ICommand CloseCommand { get; private set; }
        public ICommand MinimizeCommand { get; private set; }

        /// <summary>Escape: the second answer of a message, otherwise close.</summary>
        public ICommand BackCommand { get; private set; }

        public ScreenViewModel Screen
        {
            get { return _screen; }
            private set { Set(ref _screen, value); }
        }

        /// <summary>The window must stay open while the app's file is being changed.</summary>
        public bool IsBusy
        {
            get { return _isBusy; }
            private set { Set(ref _isBusy, value); }
        }

        private void Back()
        {
            var message = Screen as MessageViewModel;
            if (message != null) message.SecondaryCommand.Execute(null);
            else _window.Close();
        }

        private void ShowSetup()
        {
            _setup.Refresh();
            Screen = _setup;
        }

        private void Install()
        {
            if (_setup.Installer.IsRunning())
            {
                Screen = new MessageViewModel(
                    Strings.Get("CloseTitle"), Strings.Get("CloseDetail"),
                    Strings.Get("CloseYes"), () => RunInstall(true),
                    Strings.Get("Cancel"), ShowSetup, true);
            }
            else
            {
                RunInstall(false);
            }
        }

        private void AskRestore()
        {
            bool running = _setup.Installer.IsRunning();
            Screen = new MessageViewModel(
                Strings.Get("RestoreTitle"),
                Strings.Get("RestoreDetail") + (running ? "\n\n" + Strings.Get("CloseDetail") : ""),
                Strings.Get(running ? "CloseYes" : "RestoreYes"), () => RunRestore(running),
                Strings.Get("Cancel"), ShowSetup, true);
        }

        private async void RunInstall(bool mayClose)
        {
            var installer = _setup.Installer;
            string locale = _setup.SelectedLanguage.Code ?? "auto";
            await Run("Installing", "InstalledTitle", "InstalledDetail", mayClose, progress => installer.Install(locale, progress), Install);
        }

        private async void RunRestore(bool mayClose)
        {
            await Run("Restoring", "RestoredTitle", "RestoredDetail", mayClose, _setup.Installer.Restore, AskRestore);
        }

        /// <param name="mayClose">The user agreed to close Antigravity; it is opened again afterwards.</param>
        private async Task Run(string heading, string doneTitle, string doneDetail, bool mayClose, Action<IProgress<InstallStep>> work, Action retry)
        {
            var installer = _setup.Installer;
            var progress = new ProgressViewModel(Strings.Get(heading));
            bool wasClosed = false;
            IsBusy = true;
            Screen = progress;
            try
            {
                await Task.Run(() =>
                {
                    if (installer.IsRunning())
                    {
                        // Opened after the check, so nobody agreed to close it.
                        if (!mayClose) throw new IOException(Strings.Get("StillRunning"));
                        wasClosed = true;
                        installer.Stop();
                    }
                    work(progress);
                });
                ((IProgress<InstallStep>)progress).Report(new InstallStep("StepFinish", 100));
                await Task.Delay(400);
                Screen = Done(doneTitle, Strings.Get(doneDetail), wasClosed);
            }
            catch (Exception ex)
            {
                // Last stop for any failure: the installer never leaves a half-written file.
                if (wasClosed) installer.TryLaunch();
                Screen = new MessageViewModel(
                    Strings.Get("FailedTitle"),
                    Explain(ex),
                    Strings.Get("Retry"), retry,
                    Strings.Get("Back"), ShowSetup);
            }
            finally
            {
                IsBusy = false;
                CommandManager.InvalidateRequerySuggested();
            }
        }

        private static string Explain(Exception ex)
        {
            const int sharingViolation = unchecked((int)0x80070020);
            if (ex is UnauthorizedAccessException) return Strings.Get("FailedAccess");
            if (ex.HResult == sharingViolation) return Strings.Get("FailedInUse");
            return Strings.Get("FailedOther", ex.Message);
        }

        private MessageViewModel Done(string title, string detail, bool wasClosed)
        {
            if (!wasClosed)
            {
                return new MessageViewModel(Strings.Get(title), detail, Strings.Get("Open"), OpenApp, Strings.Get("Done"), _window.Close);
            }
            if (!_setup.Installer.TryLaunch()) detail += "\n" + Strings.Get("OpenByHand");
            return new MessageViewModel(Strings.Get(title), detail, Strings.Get("Done"), _window.Close, Strings.Get("Back"), ShowSetup);
        }

        private void OpenApp()
        {
            if (_setup.Installer.TryLaunch()) _window.Close();
            else Screen.Detail = Strings.Get("OpenByHand");
        }
    }
}
