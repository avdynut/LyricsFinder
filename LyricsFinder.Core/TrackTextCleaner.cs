using System;
using System.Text.RegularExpressions;

namespace LyricsFinder.Core
{
    /// <summary>
    /// Strips common YouTube / browser SMTC noise from track titles and artists
    /// (channel suffixes after "|", "Official Video" labels, " - Topic", the
    /// " - YouTube" document-title suffix, etc.) without removing parentheses
    /// that are part of a real song name.
    /// </summary>
    public static partial class TrackTextCleaner
    {
        private static readonly char[] PipeSeparators = { '|', '｜' };

        [GeneratedRegex(@"\s")]
        private static partial Regex UnicodeSpaceRegex();

        // Known promo/format labels in () [] {} or fullwidth brackets.
        [GeneratedRegex(
            @"\s*[\(\[\{（【]\s*(?:" +
            @"official\s*(?:music\s*)?(?:lyric\s*)?(?:video|audio)|" +
            @"(?:music\s*)?video|" +
            @"lyric\s*video|" +
            @"official\s*audio|" +
            @"audio(?:\s*only)?|" +
            @"with\s*lyrics?|" +
            @"lyrics?|" +
            @"visualizer|" +
            @"mv|" +
            @"hd|" +
            @"4k|" +
            @"remaster(?:ed)?" +
            @")[^\)\]\}）】]*[\)\]\}）】]",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex NoiseLabelRegex();

        [GeneratedRegex(
            @"\s+(?:official\s*(?:music\s*)?(?:lyric\s*)?(?:video|audio)|lyric\s*video|visualizer|audio\s*only)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TrailingNoiseRegex();

        [GeneratedRegex(@"\s*-\s*Topic\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TopicSuffixRegex();

        // Chrome now publishes YouTube's document title ("Artist - Song - YouTube") as the only SMTC line.
        [GeneratedRegex(
            @"\s*(?:[\-\u2010-\u2015\u2212\uFF0D]|--)\s*YouTube(?:\s+Music)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex YouTubeSuffixRegex();

        [GeneratedRegex(@"\s*VEVO\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex VevoSuffixRegex();

        // "PhilWickham" / "Maroon5" after a VEVO suffix — not "BTS".
        [GeneratedRegex(@"(?<=[\p{Ll}\p{N}])(?=\p{Lu})|(?<=\p{L})(?=\p{N})")]
        private static partial Regex CamelCaseSplitRegex();

        [GeneratedRegex(@"\s{2,}")]
        private static partial Regex MultiSpaceRegex();

        // Song names are often wrapped: Skillet - "The Resistance"
        [GeneratedRegex("[\"\u201C\u201D\u201E\u201F]")]
        private static partial Regex DoubleQuoteRegex();

        [GeneratedRegex(@"[\u200B-\u200D\uFEFF\u2060]")]
        private static partial Regex InvisibleCharsRegex();

        [GeneratedRegex(@"[^\p{L}\p{N}\s]+", RegexOptions.CultureInvariant)]
        private static partial Regex PunctuationRegex();

        // First "Artist - Title" split. Spaces around the dash are required so "X-Ray" stays intact.
        [GeneratedRegex(@"^(.*?)\s*(?:[\-\u2010-\u2015\u2212\uFF0D]|--)+\s+(.*)$")]
        private static partial Regex ArtistTitleSplitRegex();

        // Label and channel names YouTube puts in the artist field: "Ulterium Records".
        [GeneratedRegex(
            @"(?:^|\s)(?:records?|recordings|entertainment|music|official|media|tv|network|productions?|publishing|label|channel)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ChannelNameRegex();

        // Right-hand side of "Song - Remastered 2011" is a version, not a second artist/title.
        [GeneratedRegex(
            @"^(?:" +
            @"(?:feat|ft|featuring)\.?\s+\S.*|" +
            @"(?:\d{2}|\d{4})\s+remaster(?:ed)?|" +
            @"remaster(?:ed)?(?:\s+\d{2,4})?|" +
            @"\d{4}|" +
            @"(?:live|remix|radio\s+edit|extended(?:\s+(?:mix|version))?|instrumental|acoustic|deluxe(?:\s+edition)?|bonus(?:\s+track)?|mono|stereo|single\s+version|album\s+version|original\s+mix|club\s+mix|edit)(?:\s+.*)?|" +
            @".+\sremix" +
            @")$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex VersionSuffixRegex();

        /// <summary>
        /// Cleans track text for lyrics lookup. Returns the original value when cleaning
        /// would leave only whitespace.
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text;

            var original = text;
            text = NormalizeSpaces(text);

            var pipeIndex = text.IndexOfAny(PipeSeparators);
            if (pipeIndex > 0)
                text = text.Substring(0, pipeIndex);

            text = NoiseLabelRegex().Replace(text, string.Empty);
            text = TrailingNoiseRegex().Replace(text, string.Empty);
            text = YouTubeSuffixRegex().Replace(text, string.Empty);
            text = TopicSuffixRegex().Replace(text, string.Empty);
            var hadVevo = VevoSuffixRegex().IsMatch(text);
            text = VevoSuffixRegex().Replace(text, string.Empty);
            text = DoubleQuoteRegex().Replace(text, string.Empty);
            text = MultiSpaceRegex().Replace(text, " ").Trim();
            if (hadVevo && text.IndexOf(' ') < 0)
                text = CamelCaseSplitRegex().Replace(text, " ");

            return string.IsNullOrWhiteSpace(text) ? original.Trim() : text;
        }

        /// <summary>
        /// Cleans artist and title for lyrics lookup. Chrome's YouTube document title
        /// ("Artist - Song - YouTube") is split when no artist is provided. Other YouTube
        /// sessions put the channel name in the artist field ("Ulterium Records") and
        /// "Artist - Song" in the title; that channel name is dropped. A title of the form
        /// "Song | Artist | Channel" yields the middle segment as the artist.
        /// </summary>
        public static void CleanTrack(string artist, string title, out string cleanedArtist, out string cleanedTitle)
        {
            var uploadNoise = HasYouTubeUploadNoise(title);

            if (TryParsePipedArtistTitle(title, out var pipedArtist, out var pipedTitle, out var channel) &&
                ShouldUsePipedArtist(artist, title, pipedArtist, channel))
            {
                artist = pipedArtist;
                title = pipedTitle;
            }

            if (string.IsNullOrWhiteSpace(title) && HasYouTubeDocumentSuffix(artist))
            {
                title = artist;
                artist = null;
            }

            if (HasYouTubeDocumentSuffix(title) &&
                ArtistWasNotProvided(artist, title) &&
                TryParseYouTubeDocumentTitle(title, out var parsedArtist, out var parsedTitle))
            {
                artist = parsedArtist;
                title = parsedTitle;
            }

            cleanedArtist = Clean(artist);
            cleanedTitle = CleanTitle(title, cleanedArtist);

            if (TryIgnoreChannelArtist(cleanedArtist, cleanedTitle, uploadNoise, out var songArtist, out var songTitle))
            {
                cleanedArtist = songArtist;
                cleanedTitle = songTitle;
            }
        }

        /// <summary>
        /// Cleans a track title, then drops a duplicated <c>Artist - </c> prefix when the
        /// title already starts with the same artist (common in YouTube / SMTC metadata).
        /// </summary>
        public static string CleanTitle(string title, string artist)
        {
            title = Clean(title);
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
                return title;

            artist = Clean(artist);
            if (string.IsNullOrWhiteSpace(artist))
                return title;

            return StripRedundantArtistPrefix(title, artist);
        }

        private static string StripRedundantArtistPrefix(string title, string artist)
        {
            var match = ArtistTitleSplitRegex().Match(title);
            if (!match.Success || !NamesEqual(match.Groups[1].Value, artist))
                return title;

            var song = match.Groups[2].Value.Trim();
            return string.IsNullOrWhiteSpace(song) ? title : song;
        }

        private static string NormalizeSpaces(string text)
        {
            text = InvisibleCharsRegex().Replace(text, string.Empty);
            return UnicodeSpaceRegex().Replace(text, " ");
        }

        private static bool TryParsePipedArtistTitle(string title, out string artist, out string song, out string channel)
        {
            artist = null;
            song = null;
            channel = null;
            if (string.IsNullOrWhiteSpace(title))
                return false;

            var parts = NormalizeSpaces(title).Split(PipeSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length < 3)
                return false;

            song = parts[0];
            artist = parts[1];
            channel = parts[parts.Length - 1];
            return song.Length > 0 && artist.Length > 0 && !IsNoiseSegment(artist) && !LooksLikeChannelName(artist);
        }

        private static bool ShouldUsePipedArtist(string artist, string title, string pipedArtist, string channel)
        {
            if (ArtistWasNotProvided(artist, title) || NamesEqual(artist, pipedArtist))
                return true;

            var cleaned = Clean(artist);
            return NamesEqual(cleaned, channel) || LooksLikeChannelName(cleaned);
        }

        private static bool IsNoiseSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment) || LooksLikeVersionSuffix(segment))
                return true;

            var padded = " " + segment.Trim();
            return TrailingNoiseRegex().IsMatch(padded) ||
                   NoiseLabelRegex().IsMatch(padded) ||
                   NoiseLabelRegex().IsMatch("(" + segment.Trim() + ")");
        }

        private static bool HasYouTubeDocumentSuffix(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && YouTubeSuffixRegex().IsMatch(NormalizeSpaces(text));
        }

        private static bool HasYouTubeUploadNoise(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                return false;

            var text = NormalizeSpaces(title);
            return NoiseLabelRegex().IsMatch(text) || TrailingNoiseRegex().IsMatch(text);
        }

        private static bool TryIgnoreChannelArtist(string artist, string title, bool uploadNoise, out string songArtist, out string songTitle)
        {
            songArtist = null;
            songTitle = null;
            if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title))
                return false;

            var split = ArtistTitleSplitRegex().Match(title);
            if (!split.Success)
                return false;

            var left = split.Groups[1].Value.Trim();
            var right = split.Groups[2].Value.Trim();
            if (left.Length == 0 || right.Length == 0 || NamesEqual(left, artist) || LooksLikeVersionSuffix(right))
                return false;

            if (!uploadNoise && !LooksLikeChannelName(artist))
                return false;

            songArtist = Clean(left);
            songTitle = CleanTitle(right, songArtist);
            return !string.IsNullOrWhiteSpace(songArtist) && !string.IsNullOrWhiteSpace(songTitle);
        }

        private static bool LooksLikeChannelName(string artist)
        {
            return !string.IsNullOrWhiteSpace(artist) && ChannelNameRegex().IsMatch(artist);
        }

        private static bool LooksLikeVersionSuffix(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && VersionSuffixRegex().IsMatch(text);
        }

        private static bool ArtistWasNotProvided(string artist, string title)
        {
            if (string.IsNullOrWhiteSpace(artist))
                return true;

            if (NamesEqual(artist, title))
                return true;

            var cleaned = Clean(artist);
            return NamesEqual(cleaned, "YouTube") || NamesEqual(cleaned, "YouTube Music");
        }

        private static bool TryParseYouTubeDocumentTitle(string title, out string artist, out string song)
        {
            artist = null;
            song = null;

            var text = NormalizeSpaces(title);
            var suffix = YouTubeSuffixRegex().Match(text);
            if (!suffix.Success)
                return false;

            var body = text.Substring(0, suffix.Index).Trim();
            var split = ArtistTitleSplitRegex().Match(body);
            if (!split.Success)
                return false;

            artist = split.Groups[1].Value.Trim();
            song = split.Groups[2].Value.Trim();
            return artist.Length > 0 && song.Length > 0;
        }

        private static bool NamesEqual(string left, string right)
        {
            return string.Equals(NormalizeForCompare(left), NormalizeForCompare(right), StringComparison.Ordinal);
        }

        private static string NormalizeForCompare(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var text = value.Trim().ToLowerInvariant();
            text = PunctuationRegex().Replace(text, string.Empty);
            return MultiSpaceRegex().Replace(text, string.Empty).Trim();
        }
    }
}
