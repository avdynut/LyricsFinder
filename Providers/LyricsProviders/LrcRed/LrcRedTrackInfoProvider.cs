using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace LyricsProviders.LrcRed;

public class LrcRedTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "lrc.red";
    public string DisplayName => Name;

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo)
    {
        var track = new Track(trackInfo);
        try
        {
            var query = $"{trackInfo.Title} {trackInfo.Artist}".Trim();
            using var searchDoc = await LrcRedAPI.SearchAsync(query);
            if (!TryPickHit(searchDoc.RootElement, trackInfo, out var isrc, out var title, out var artist))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            var lrc = LyricTextConverter.ToLineLrc(await LrcRedAPI.GetLrcAsync(isrc));
            if (string.IsNullOrWhiteSpace(lrc))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            if (!string.IsNullOrWhiteSpace(title))
                track.Title = title;
            if (!string.IsNullOrWhiteSpace(artist))
                track.Artist = artist;

            var source = new Uri("https://lrc.red/s/" + isrc);
            track.Lyrics = LyricTextConverter.HasLineTimestamps(lrc)
                ? new SyncedLyric(lrc, SyncedLyricType.Lrc) { Source = source }
                : new UnsyncedLyric(lrc) { Source = source };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error fetching lyrics from lrc.red");
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }

    internal static bool TryPickHit(
        JsonElement root,
        TrackInfo trackInfo,
        out string isrc,
        out string title,
        out string artist)
    {
        isrc = null;
        title = null;
        artist = null;

        if (!root.TryGetProperty("hits", out var hits) || hits.ValueKind != JsonValueKind.Array)
            return false;

        JsonElement? best = null;
        var bestScore = 0;
        var bestExactTitle = false;
        double? bestDurationDelta = null;
        var querySeconds = trackInfo.Duration is { } duration && duration > TimeSpan.Zero
            ? duration.TotalSeconds
            : (double?)null;

        foreach (var hit in hits.EnumerateArray())
        {
            var resultTitle = hit.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
            var resultArtist = hit.TryGetProperty("artist", out var artistProp) ? artistProp.GetString() : null;
            var score = TrackMatch.Score(resultTitle, resultArtist, trackInfo);
            if (!TrackMatch.IsAcceptable(score) || !TrackMatch.ArtistsCompatible(resultArtist, trackInfo.Artist))
                continue;

            var exactTitle = string.Equals(resultTitle?.Trim(), trackInfo.Title?.Trim(), StringComparison.OrdinalIgnoreCase);
            double? durationDelta = null;
            if (querySeconds is { } expected && hit.TryGetProperty("duration", out var durationProp) && durationProp.TryGetDouble(out var seconds) && seconds > 0)
                durationDelta = Math.Abs(seconds - expected);

            if (best == null ||
                (exactTitle && !bestExactTitle) ||
                (exactTitle == bestExactTitle && score > bestScore) ||
                (exactTitle == bestExactTitle && score == bestScore && IsCloser(durationDelta, bestDurationDelta)))
            {
                best = hit;
                bestScore = score;
                bestExactTitle = exactTitle;
                bestDurationDelta = durationDelta;
            }
        }

        if (best is not JsonElement chosen)
            return false;

        isrc = chosen.TryGetProperty("isrc", out var isrcProp) ? isrcProp.GetString() : null;
        title = chosen.TryGetProperty("title", out var chosenTitle) ? chosenTitle.GetString() : null;
        artist = chosen.TryGetProperty("artist", out var chosenArtist) ? chosenArtist.GetString() : null;
        return !string.IsNullOrWhiteSpace(isrc);
    }

    private static bool IsCloser(double? candidate, double? currentBest)
    {
        if (candidate is null)
            return false;
        if (currentBest is null)
            return true;
        return candidate.Value < currentBest.Value;
    }
}
