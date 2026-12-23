namespace LanguagePackSetup.Models
{
    /// <summary>What is inside an app.asar right now.</summary>
    internal sealed class AppState
    {
        public string Version { get; set; }
        public string MainJs { get; set; }
        public string PreloadJs { get; set; }

        /// <summary>Both hooks are present.</summary>
        public bool IsInstalled { get; set; }

        /// <summary>At least one hook is present.</summary>
        public bool IsTouched { get; set; }
    }
}
