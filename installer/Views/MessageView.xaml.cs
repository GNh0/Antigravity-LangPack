using System.Windows;
using System.Windows.Controls;
using LanguagePackSetup.ViewModels;

namespace LanguagePackSetup.Views
{
    public partial class MessageView : UserControl
    {
        public MessageView()
        {
            InitializeComponent();
            Loaded += MessageView_Loaded;
        }

        private void MessageView_Loaded(object sender, RoutedEventArgs e)
        {
            var message = (MessageViewModel)DataContext;
            (message.IsQuestion ? Secondary : Primary).Focus();
        }
    }
}
