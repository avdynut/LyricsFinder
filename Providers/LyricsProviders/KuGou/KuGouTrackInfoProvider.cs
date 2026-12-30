using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace LyricsProviders.KuGou;

public class KuGouTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "KuGou";
    public string DisplayName => Name;

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo)
    {
        var track = new Track(trackInfo);
        try
        {
            using var searchDoc = await KuGouAPI.SearchAsync(trackInfo.Artist, trackInfo.Title, trackInfo.Duration);
            if (!TryPickCandidate(searchDoc.RootElement, trackInfo, out var id, out var accessKey, out var song, out var singer))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            var lrc = await KuGouAPI.DownloadLrcAsync(id, accessKey);
            lrc = LyricTextConverter.ToLineLrc(lrc);
            if (string.IsNullOrWhiteSpace(lrc))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            if (!string.IsNullOrWhiteSpace(song))
                track.Title = song;
            if (!string.IsNullOrWhiteSpace(singer))
                track.Artist = singer;

            track.Lyrics = LyricTextConverter.HasLineTimestamps(lrc)
                ? new SyncedLyric(lrc, SyncedLyricType.Lrc) { Source = new Uri("https://www.kugou.com/") }
                : new UnsyncedLyric(lrc) { Source = new Uri("https://www.kugou.com/") };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error fetching lyrics from KuGou");
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }

    internal static bool TryPickCandidate(
        JsonElement root,
        TrackInfo trackInfo,
        out string id,
        out string accessKey,
        out string song,
        out string singer)
    {
        id = null;
        accessKey = null;
        song = null;
        singer = null;

        if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array)
            return false;

        JsonElement? best = null;
        var bestScore = 0;
        var bestExactTitle = false;
        double? bestDurationDelta = null;
        var queryMs = trackInfo.Duration is { } duration && duration > TimeSpan.Zero
            ? duration.TotalMilliseconds
            : (double?)null;

        foreach (var candidate in candidates.EnumerateArray())
        {
            var resultTitle = candidate.TryGetProperty("song", out var songProp) ? songProp.GetString() : null;
            var resultArtist = candidate.TryGetProperty("singer", out var singerProp) ? singerProp.GetString() : null;
            var score = TrackMatch.Score(resultTitle, resultArtist, trackInfo);
            if (!TrackMatch.IsAcceptable(score) || !TrackMatch.ArtistsCompatible(resultArtist, trackInfo.Artist))
                continue;

            var exactTitle = string.Equals(resultTitle?.Trim(), trackInfo.Title?.Trim(), StringComparison.OrdinalIgnoreCase);
            double? durationDelta = null;
            if (queryMs is { } expected && candidate.TryGetProperty("duration", out var durationProp) && durationProp.TryGetDouble(out var candidateMs) && candidateMs > 0)
                durationDelta = Math.Abs(candidateMs - expected);

            if (best == null ||
                (exactTitle && !bestExactTitle) ||
                (exactTitle == bestExactTitle && score > bestScore) ||
                (exactTitle == bestExactTitle && score == bestScore && IsCloser(durationDelta, bestDurationDelta)))
            {
                best = candidate;
                bestScore = score;
                bestExactTitle = exactTitle;
                bestDurationDelta = durationDelta;
            }
        }

        if (best is not JsonElement chosen)
            return false;

        id = chosen.TryGetProperty("id", out var idProp) ? idProp.ToString() : null;
        accessKey = chosen.TryGetProperty("accesskey", out var keyProp) ? keyProp.GetString() : null;
        song = chosen.TryGetProperty("song", out var chosenSong) ? chosenSong.GetString() : null;
        singer = chosen.TryGetProperty("singer", out var chosenSinger) ? chosenSinger.GetString() : null;
        return !string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(accessKey);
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
