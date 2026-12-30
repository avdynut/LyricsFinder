using System;
using System.Collections.Generic;
using System.Linq;

namespace Lyrixound.Core.Rating;

public static class RatingPromptPolicy
{
    public const int RequiredLyricDays = 3;
    public const int LaunchModulo = 5;

    public static bool ShouldShow(
        bool dontShowAgain,
        int launchCount,
        IEnumerable<string> lyricDays,
        int requiredLyricDays = RequiredLyricDays,
        int launchModulo = LaunchModulo)
    {
        if (dontShowAgain)
            return false;

        if (launchCount <= 0 || launchModulo <= 0 || launchCount % launchModulo != 0)
            return false;

        return CountDistinctDays(lyricDays) >= requiredLyricDays;
    }

    public static int CountDistinctDays(IEnumerable<string> lyricDays)
    {
        if (lyricDays == null)
            return 0;

        return lyricDays
            .Where(day => !string.IsNullOrWhiteSpace(day))
            .Distinct(StringComparer.Ordinal)
            .Count();
    }

    public static IReadOnlyList<string> RecordLyricDay(IEnumerable<string> lyricDays, DateTime localDate)
    {
        var day = localDate.ToString("yyyy-MM-dd");
        var next = (lyricDays ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (!next.Contains(day, StringComparer.Ordinal))
            next.Add(day);

        return next;
    }
}
