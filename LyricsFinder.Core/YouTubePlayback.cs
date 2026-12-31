using System;
using System.Text.RegularExpressions;

namespace LyricsFinder.Core
{
    /// <summary>
    /// Detects YouTube playback from SMTC player ids and extracts video ids.
    /// Browser sessions do not include the site, so those players stay eligible
    /// and the video is resolved later by a stricter search.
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

            if (IsYouTubePlayer(trackInfo.PlayerId))
                return true;

            if (!string.IsNullOrWhiteSpace(TryExtractVideoId(trackInfo.Title))
                || !string.IsNullOrWhiteSpace(TryExtractVideoId(trackInfo.Album))
                || !string.IsNullOrWhiteSpace(TryExtractVideoId(trackInfo.Artist)))
            {
                return true;
            }

            if (Contains(trackInfo.Album, "youtube"))
                return true;

            // Chrome/Edge YouTube sessions usually have no URL, so browsers stay eligible.
            // Search later requires a stronger title/artist/duration match.
            return IsBrowserPlayer(trackInfo.PlayerId);
        }

        public static string TryExtractVideoId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var match = VideoIdRegex().Match(value.Trim());
            return match.Success ? match.Groups[1].Value : null;
        }

        public static string TryExtractBareVideoId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmed = value.Trim();
            return VideoIdOnlyRegex().IsMatch(trimmed) ? trimmed : null;
        }

        public static string TryExtractVideoIdFromTrack(TrackInfo trackInfo)
        {
            if (trackInfo == null)
                return null;

            if (!string.IsNullOrWhiteSpace(trackInfo.YouTubeVideoId))
                return trackInfo.YouTubeVideoId;

            return TryExtractVideoId(trackInfo.Title)
                   ?? TryExtractVideoId(trackInfo.Album)
                   ?? TryExtractVideoId(trackInfo.Artist);
        }

        private static bool Contains(string value, string fragment)
        {
            return !string.IsNullOrWhiteSpace(value)
                   && value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
