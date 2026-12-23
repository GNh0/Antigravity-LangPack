namespace LanguagePackSetup.Services
{
    /// <summary>What a view model needs from the window it is shown in.</summary>
    internal interface IWindowService
    {
        /// <returns>The chosen folder, or null when cancelled.</returns>
        string PickFolder(string description, string start);

        void Minimize();

        void Close();
    }
}
