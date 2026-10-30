using System.Collections.Generic;

namespace LyricsFinder.Core.LyricTypes;

public static class LyricTranslationAligner
{
    /// <summary>
    /// Lines up a provider translation with the lyrics on screen.
    /// Returns null when the counts differ so those texts are not mixed.
    /// An empty provider line is null so the caller can fill that slot.
    /// </summary>
    public static string[] TryZip(IReadOnlyList<string> displayedLines, IReadOnlyList<string> providerLines)
    {
        if (displayedLines == null || providerLines == null || displayedLines.Count != providerLines.Count)
            return null;

        var result = new string[displayedLines.Count];
        for (var i = 0; i < displayedLines.Count; i++)
        {
            var translated = providerLines[i];
            result[i] = string.IsNullOrWhiteSpace(translated) ? null : translated.Trim();
        }

        return result;
    }
}
