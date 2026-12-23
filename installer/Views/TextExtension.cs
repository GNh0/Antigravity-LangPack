using System;
using System.Windows.Markup;
using LanguagePackSetup.Services;

namespace LanguagePackSetup.Views
{
    /// <summary>{v:Text Key} shows an installer string.</summary>
    [MarkupExtensionReturnType(typeof(string))]
    public sealed class TextExtension : MarkupExtension
    {
        private readonly string _key;

        public TextExtension(string key)
        {
            _key = key;
        }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return Strings.Get(_key);
        }
    }
}
