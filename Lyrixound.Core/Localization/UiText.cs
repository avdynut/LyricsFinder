using System;
using System.Globalization;

namespace Lyrixound.Core.Localization;

public static class UiText
{
    public static bool IsRussian =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);

    public static string PreviousLyricsSource => IsRussian ? "Предыдущий источник текста" : "Previous lyrics source";
    public static string NextLyricsSource => IsRussian ? "Следующий источник текста" : "Next lyrics source";
    public static string ChooseLyricsSource => IsRussian ? "Выбрать источник текста" : "Choose lyrics source";
    public static string Synced => IsRussian ? "синхр." : "synced";
    public static string Plain => IsRussian ? "текст" : "plain";
    public static string Lines => IsRussian ? "строк" : "lines";
    public static string SearchingOtherSources => IsRussian ? "Ищем другие источники" : "Looking up other sources";
    public static string SwitchHint => IsRussian
        ? "Ctrl+← / Ctrl+→ — другой источник"
        : "Ctrl+Left / Ctrl+Right switches source";
}
