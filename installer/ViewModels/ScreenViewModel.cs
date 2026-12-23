namespace LanguagePackSetup.ViewModels
{
    /// <summary>One state of the window. Views/*View.xaml shows each kind.</summary>
    public abstract class ScreenViewModel : ObservableObject
    {
        private string _heading;
        private string _detail;

        public string Heading
        {
            get { return _heading; }
            set { Set(ref _heading, value); }
        }

        public string Detail
        {
            get { return _detail; }
            set { Set(ref _detail, value); }
        }
    }
}
