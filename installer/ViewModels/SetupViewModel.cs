using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using LanguagePackSetup.Models;
using LanguagePackSetup.Services;

namespace LanguagePackSetup.ViewModels
{
    /// <summary>First screen: pick a language and install.</summary>
    public sealed class SetupViewModel : ScreenViewModel
    {
        private readonly IWindowService _window;
        private LanguagePackInstaller _installer;
        private AppState _state;
        private LanguageOption _selectedLanguage;
        private LanguageOption _greetingLanguage;
        private string _installText;
        private string _appDir;
        private bool _isFound;
        private bool _canRestore;

        internal SetupViewModel(IWindowService window, string appDir, Action install, Action restore)
        {
            _window = window;
            Languages = LanguagePackInstaller.ReadLanguages();
            string current = LanguagePackInstaller.CurrentLocale();
            _selectedLanguage = Languages.FirstOrDefault(l => l.Code == current) ?? Languages[0];
            _greetingLanguage = GreetingFor(_selectedLanguage);
            _installer = appDir == null ? null : new LanguagePackInstaller(appDir);

            Heading = Strings.Get("Title");
            InstallCommand = new RelayCommand(() => { if (IsFound) install(); else Browse(); }, () => !IsFound || _state != null);
            RestoreCommand = new RelayCommand(restore);
            BrowseCommand = new RelayCommand(Browse);
            Refresh();
        }

        internal LanguagePackInstaller Installer
        {
            get { return _installer; }
        }

        public IList<LanguageOption> Languages { get; private set; }
        public ICommand InstallCommand { get; private set; }
        public ICommand RestoreCommand { get; private set; }
        public ICommand BrowseCommand { get; private set; }

        public LanguageOption SelectedLanguage
        {
            get { return _selectedLanguage; }
            set
            {
                Set(ref _selectedLanguage, value);
                GreetingLanguage = GreetingFor(value);
            }
        }

        /// <summary>The picked language, or the one Windows uses while following the system.</summary>
        public LanguageOption GreetingLanguage
        {
            get { return _greetingLanguage; }
            private set { Set(ref _greetingLanguage, value); }
        }

        public string InstallText
        {
            get { return _installText; }
            private set { Set(ref _installText, value); }
        }

        public string AppDir
        {
            get { return _appDir; }
            private set { Set(ref _appDir, value); }
        }

        public bool IsFound
        {
            get { return _isFound; }
            private set { Set(ref _isFound, value); }
        }

        public bool CanRestore
        {
            get { return _canRestore; }
            private set { Set(ref _canRestore, value); }
        }

        /// <summary>Reads the app again, after an install, a restore or a new folder.</summary>
        public void Refresh()
        {
            _state = null;
            Detail = Strings.Get("StatusMissing");
            if (_installer != null)
            {
                try
                {
                    _state = _installer.ReadState();
                    Detail = Strings.Get(_state.IsInstalled ? "StatusInstalled" : "StatusNew", _state.Version);
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
                {
                    Detail = ex.Message;
                }
            }
            IsFound = _installer != null;
            AppDir = IsFound ? _installer.AppDir : null;
            CanRestore = _state != null && _state.IsTouched;
            InstallText = Strings.Get(!IsFound ? "Choose" : _state != null && _state.IsInstalled ? "Update" : "Install");
        }

        private LanguageOption GreetingFor(LanguageOption picked)
        {
            if (picked.Code != null) return picked;
            string code = LanguagePackInstaller.SystemLocale(Languages.Select(l => l.Code));
            return Languages.First(l => l.Code == code);
        }

        private void Browse()
        {
            string folder = _window.PickFolder(Strings.Get("BrowseTip"), AppDir);
            if (folder == null) return;
            if (LanguagePackInstaller.IsAppDir(folder))
            {
                _installer = new LanguagePackInstaller(folder);
                Refresh();
            }
            else
            {
                Detail = Strings.Get("NotAppDir");
            }
        }
    }
}
