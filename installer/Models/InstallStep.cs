namespace LanguagePackSetup.Models
{
    public sealed class InstallStep
    {
        public InstallStep(string textKey, int percent)
        {
            TextKey = textKey;
            Percent = percent;
        }

        public string TextKey { get; private set; }
        public int Percent { get; private set; }
    }
}
