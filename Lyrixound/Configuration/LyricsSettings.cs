using Newtonsoft.Json;
using Nucs.JsonSettings;
using Nucs.JsonSettings.Autosave;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Lyrixound.Configuration
{
    [Autosave]
    public class LyricsSettings : JsonSettings
    {
        public override string FileName { get; set; }

        public virtual string PresetName { get; set; } = "Classic";

        public virtual double FontSize { get; set; } = 18;
        public virtual bool IsItalic { get; set; }
        public virtual bool IsBold { get; set; } = true;
        public virtual FontFamily FontFamily { get; set; } = new FontFamily("Segoe UI");
        public virtual TextAlignment TextAlignment { get; set; } = TextAlignment.Center;

        public virtual Color TextColor { get; set; } = Colors.Black;
        public virtual Color ShadowColor { get; set; }
        public virtual Color ActiveLineBackgroundColor { get; set; }

        public virtual double ShadowDepth { get; set; } = 0;
        public virtual double BlurRadius { get; set; } = 0;

        public virtual double TimeOffsetSeconds { get; set; } = 0.5;

        // for backward compatibility with old settings files
        [JsonProperty(nameof(TimeOffsetMilliseconds))]
        private double TimeOffsetMilliseconds { set => TimeOffsetSeconds = value / 1000.0; }

        public virtual double FloatingBackgroundOpacity { get; set; } = 0.4;

        public virtual TranslationDisplayMode TranslationDisplay { get; set; } = TranslationDisplayMode.Off;

        public virtual string TranslationLanguage { get; set; } = DefaultTranslationLanguage();

        public static string DefaultTranslationLanguage()
        {
            var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (string.IsNullOrWhiteSpace(code) || code.Length != 2 || code.Equals("iv", StringComparison.OrdinalIgnoreCase))
                return "en";

            return code.ToLowerInvariant();
        }
    }
}
