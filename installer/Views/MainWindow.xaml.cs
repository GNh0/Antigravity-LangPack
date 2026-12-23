using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using LanguagePackSetup.Services;
using LanguagePackSetup.ViewModels;
using Forms = System.Windows.Forms;

namespace LanguagePackSetup.Views
{
    /// <summary>Only what a window itself has to do: drag, minimize, close, pick a folder.</summary>
    public partial class MainWindow : Window, IWindowService
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        string IWindowService.PickFolder(string description, string start)
        {
            using (var dialog = new Forms.FolderBrowserDialog())
            {
                dialog.Description = description;
                dialog.ShowNewFolderButton = false;
                dialog.SelectedPath = start ?? "";
                return dialog.ShowDialog() == Forms.DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        void IWindowService.Minimize()
        {
            WindowState = WindowState.Minimized;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            var model = DataContext as MainViewModel;
            e.Cancel = model != null && model.IsBusy;
            base.OnClosing(e);
        }
    }
}
