using System;
using System.Windows.Input;

namespace LanguagePackSetup.ViewModels
{
    /// <summary>A question or a result with two answers.</summary>
    public sealed class MessageViewModel : ScreenViewModel
    {
        public MessageViewModel(string heading, string detail, string primaryText, Action primary, string secondaryText, Action secondary, bool isQuestion = false)
        {
            Heading = heading;
            Detail = detail;
            IsQuestion = isQuestion;
            PrimaryText = primaryText;
            SecondaryText = secondaryText;
            PrimaryCommand = new RelayCommand(primary);
            SecondaryCommand = new RelayCommand(secondary);
        }

        /// <summary>Asks before something happens: Enter alone must not agree.</summary>
        public bool IsQuestion { get; private set; }

        public string PrimaryText { get; private set; }
        public string SecondaryText { get; private set; }
        public ICommand PrimaryCommand { get; private set; }
        public ICommand SecondaryCommand { get; private set; }
    }
}
