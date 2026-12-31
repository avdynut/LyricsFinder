using System;
using System.Text.RegularExpressions;

namespace LyricsFinder.Core
{
    /// <summary>
    /// Detects YouTube playback from SMTC player ids and extracts video ids.
    /// Browser sessions do not include the site, so those players are treated as
    /// possible YouTube sources and resolved later by search.
    /// </summary>
    public static partial class YouTubePlayback
    {
        [GeneratedRegex(@"(?:youtube\.com\/(?:watch\?v=|embed\/|shorts\/)|youtu\.be\/)([A-Za-z0-9_-]{11})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex VideoIdRegex();

        [GeneratedRegex(@"^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant)]
        private static partial Regex VideoIdOnlyRegex();

        public static bool IsYouTubePlayer(string playerId)
        {
            return Contains(playerId, "youtube");
        }

        public static bool IsBrowserPlayer(string playerId)
        {
            return Contains(playerId, "chrome")
                   || Contains(playerId, "msedge")
                   || Contains(playerId, "edge")
                   || Contains(playerId, "firefox")
                   || Contains(playerId, "opera")
                   || Contains(playerId, "brave")
                   || Contains(playerId, "vivaldi")
                   || Contains(playerId, "chromium");
        }

        public static bool IsPossibleYouTubeSource(TrackInfo trackInfo)
        {
            if (trackInfo == null)
                return false;

            if (!string.IsNullOrWhiteSpace(trackInfo.YouTubeVideoId))
                return true;

            if (IsYouTubePlayer(trackInfo.PlayerId) || IsBrowserPlayer(trackInfo.PlayerId))
                return true;

            return Contains(trackInfo.Album, "youtube")
                   || !string.IsNullOrWhiteSpace(TryExtractVideoId(trackInfo.Title))
                   || !string.IsNullOrWhiteSpace(TryExtractVideoId(trackInfo.Album));
        }

        public static string TryExtractVideoId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            if (VideoIdOnlyRegex().IsMatch(trimmed))
                return trimmed;

            var match = VideoIdRegex().Match(trimmed);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static bool Contains(string value, string fragment)
        {
            return !string.IsNullOrWhiteSpace(value)
                   && value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
