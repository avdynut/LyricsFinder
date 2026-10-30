using NLog;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LyricsProviders.MusixMatch;

public static class MusixmatchLyricTranslation
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public static async Task<IReadOnlyList<string>> TryGetLineTranslationsAsync(
        string commonTrackId,
        string trackId,
        bool synced,
        string language)
    {
        if (string.IsNullOrEmpty(commonTrackId) && string.IsNullOrEmpty(trackId))
            return null;

        try
        {
            if (synced)
            {
                using var subtitleDoc = await MusixmatchAPI.GetTrackSubtitleTranslationAsync(language, commonTrackId, trackId);
                var lrc = MusixmatchTranslationReader.TryReadSubtitleTranslationBody(subtitleDoc.RootElement);
                return lrc == null ? null : MusixmatchTranslationReader.LinesFromSubtitle(lrc);
            }

            using var lyricsDoc = await MusixmatchAPI.GetTrackLyricsTranslationAsync(language, commonTrackId, trackId);
            var body = MusixmatchTranslationReader.TryReadLyricsTranslationBody(lyricsDoc.RootElement);
            return body == null ? null : MusixmatchTranslationReader.LinesFromLyrics(body);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Musixmatch translation was not available");
            return null;
        }
    }
}
