using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.KuGou;

public class KuGouTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "KuGou";
    public string DisplayName => Name;

    public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
        FindTrackAsync(trackInfo, CancellationToken.None);

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        var track = new Track(trackInfo);
        try
        {
            using var searchDoc = await KuGouAPI.SearchAsync(trackInfo.Artist, trackInfo.Title, trackInfo.Duration, cancellationToken);
            if (!TryPickCandidate(searchDoc.RootElement, trackInfo, out var id, out var accessKey, out var song, out var singer))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            var lrc = await KuGouAPI.DownloadLrcAsync(id, accessKey, cancellationToken);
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
                ? new SyncedLyric(lrc, SyncedLyricType.Lrc)
                : new UnsyncedLyric(lrc);
        }
        catch (Exception ex)
        {
            ProviderLog.WriteFailure(_logger, DisplayName, ex);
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

            if (SearchHitPicker.IsBetter(exactTitle, score, durationDelta, bestExactTitle, bestScore, bestDurationDelta, best != null))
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
}
