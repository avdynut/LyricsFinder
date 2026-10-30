using Lyrixound.Configuration;
using System.Collections.Generic;

namespace Lyrixound.ViewModels;

public sealed class TranslationDisplayOption
{
    public TranslationDisplayOption(TranslationDisplayMode mode, string label, string toolTip = null)
    {
        Mode = mode;
        Label = label;
        ToolTip = toolTip;
    }

    public TranslationDisplayMode Mode { get; }
    public string Label { get; }
    public string ToolTip { get; }
}

public sealed class TranslationLanguageOption
{
    public TranslationLanguageOption(string code, string name)
    {
        Code = code;
        Name = name;
    }

    public string Code { get; }
    public string Name { get; }

    public static IReadOnlyList<TranslationLanguageOption> Common { get; } =
    [
        new("af", "Afrikaans"),
        new("sq", "Albanian"),
        new("am", "Amharic"),
        new("ar", "Arabic"),
        new("hy", "Armenian"),
        new("az", "Azerbaijani"),
        new("eu", "Basque"),
        new("be", "Belarusian"),
        new("bn", "Bengali"),
        new("bs", "Bosnian"),
        new("bg", "Bulgarian"),
        new("ca", "Catalan"),
        new("ceb", "Cebuano"),
        new("zh-CN", "Chinese (Simplified)"),
        new("zh-TW", "Chinese (Traditional)"),
        new("co", "Corsican"),
        new("hr", "Croatian"),
        new("cs", "Czech"),
        new("da", "Danish"),
        new("nl", "Dutch"),
        new("en", "English"),
        new("eo", "Esperanto"),
        new("et", "Estonian"),
        new("fi", "Finnish"),
        new("fr", "French"),
        new("fy", "Frisian"),
        new("gl", "Galician"),
        new("ka", "Georgian"),
        new("de", "German"),
        new("el", "Greek"),
        new("gu", "Gujarati"),
        new("ht", "Haitian Creole"),
        new("ha", "Hausa"),
        new("haw", "Hawaiian"),
        new("he", "Hebrew"),
        new("hi", "Hindi"),
        new("hmn", "Hmong"),
        new("hu", "Hungarian"),
        new("is", "Icelandic"),
        new("ig", "Igbo"),
        new("id", "Indonesian"),
        new("ga", "Irish"),
        new("it", "Italian"),
        new("ja", "Japanese"),
        new("jv", "Javanese"),
        new("kn", "Kannada"),
        new("kk", "Kazakh"),
        new("km", "Khmer"),
        new("ko", "Korean"),
        new("ku", "Kurdish"),
        new("ky", "Kyrgyz"),
        new("lo", "Lao"),
        new("la", "Latin"),
        new("lv", "Latvian"),
        new("lt", "Lithuanian"),
        new("lb", "Luxembourgish"),
        new("mk", "Macedonian"),
        new("mg", "Malagasy"),
        new("ms", "Malay"),
        new("ml", "Malayalam"),
        new("mt", "Maltese"),
        new("mi", "Maori"),
        new("mr", "Marathi"),
        new("mn", "Mongolian"),
        new("my", "Myanmar"),
        new("ne", "Nepali"),
        new("no", "Norwegian"),
        new("ny", "Nyanja"),
        new("or", "Odia"),
        new("ps", "Pashto"),
        new("fa", "Persian"),
        new("pl", "Polish"),
        new("pt", "Portuguese"),
        new("pa", "Punjabi"),
        new("ro", "Romanian"),
        new("ru", "Russian"),
        new("sm", "Samoan"),
        new("gd", "Scots Gaelic"),
        new("sr", "Serbian"),
        new("st", "Sesotho"),
        new("sn", "Shona"),
        new("sd", "Sindhi"),
        new("si", "Sinhala"),
        new("sk", "Slovak"),
        new("sl", "Slovenian"),
        new("so", "Somali"),
        new("es", "Spanish"),
        new("su", "Sundanese"),
        new("sw", "Swahili"),
        new("sv", "Swedish"),
        new("tl", "Tagalog"),
        new("tg", "Tajik"),
        new("ta", "Tamil"),
        new("tt", "Tatar"),
        new("te", "Telugu"),
        new("th", "Thai"),
        new("tr", "Turkish"),
        new("tk", "Turkmen"),
        new("uk", "Ukrainian"),
        new("ur", "Urdu"),
        new("ug", "Uyghur"),
        new("uz", "Uzbek"),
        new("vi", "Vietnamese"),
        new("cy", "Welsh"),
        new("xh", "Xhosa"),
        new("yi", "Yiddish"),
        new("yo", "Yoruba"),
        new("zu", "Zulu"),
    ];
}
