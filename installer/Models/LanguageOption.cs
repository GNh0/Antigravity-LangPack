namespace LanguagePackSetup.Models
{
    public sealed class LanguageOption
    {
        public LanguageOption(string code, string name, string greeting)
        {
            Code = code;
            Name = name;
            Greeting = greeting;
        }

        /// <summary>Null follows the system language.</summary>
        public string Code { get; private set; }

        public string Name { get; private set; }

        /// <summary>"Hello" in this language.</summary>
        public string Greeting { get; private set; }

        public override string ToString()
        {
            return Name;
        }
    }
}
