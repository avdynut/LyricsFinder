using System;

namespace LyricsFinder.Core.LyricTypes;

public static class LyricText
{
    public static string[] SplitLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();

        return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    }
}
