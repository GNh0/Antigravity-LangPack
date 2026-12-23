using System;
using LanguagePackSetup.Models;
using LanguagePackSetup.Services;

namespace LanguagePackSetup.ViewModels
{
    public sealed class ProgressViewModel : ScreenViewModel, IProgress<InstallStep>
    {
        private readonly IProgress<InstallStep> _toUi;
        private int _percent;

        public ProgressViewModel(string heading)
        {
            Heading = heading;
            Detail = Strings.Get("StepClose");
            _toUi = new Progress<InstallStep>(Show);
        }

        public int Percent
        {
            get { return _percent; }
            private set { Set(ref _percent, value); }
        }

        void IProgress<InstallStep>.Report(InstallStep step)
        {
            _toUi.Report(step);
        }

        private void Show(InstallStep step)
        {
            Detail = Strings.Get(step.TextKey);
            Percent = step.Percent;
        }
    }
}
