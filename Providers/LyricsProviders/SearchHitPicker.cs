using System;

namespace LyricsProviders;

internal static class SearchHitPicker
{
    public static bool IsBetter(
        bool exactTitle,
        int score,
        double? durationDelta,
        bool bestExactTitle,
        int bestScore,
        double? bestDurationDelta,
        bool hasBest)
    {
        if (!hasBest)
            return true;
        if (exactTitle && !bestExactTitle)
            return true;
        if (exactTitle != bestExactTitle)
            return false;
        if (score != bestScore)
            return score > bestScore;
        return IsCloser(durationDelta, bestDurationDelta);
    }

    public static bool IsCloser(double? candidate, double? currentBest)
    {
        if (candidate is null)
            return false;
        if (currentBest is null)
            return true;
        return candidate.Value < currentBest.Value;
    }
}
