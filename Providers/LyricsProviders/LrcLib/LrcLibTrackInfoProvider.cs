using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.LrcLib;

public class LrcLibTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "LrcLib";
    public string DisplayName => Name;

    public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
        FindTrackAsync(trackInfo, CancellationToken.None);

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        var track = new Track(trackInfo);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await TryGetBySignatureAsync(track, trackInfo, cancellationToken))
                return track;

            using var searchDoc = await LrcLibAPI.SearchLyricsByFields(trackInfo.Title, trackInfo.Artist, null, cancellationToken);
            var lyrics = PickBestLyrics(searchDoc.RootElement, trackInfo, out var matchedTitle, out var matchedArtist);
            if (lyrics != null)
            {
                ApplyMatchedIdentity(track, matchedTitle, matchedArtist);
                track.Lyrics = lyrics;
                return track;
            }

            var combinedQuery = $"{trackInfo.Artist} {trackInfo.Title}";
            using var generalDoc = await LrcLibAPI.SearchLyrics(combinedQuery, cancellationToken);
            lyrics = PickBestLyrics(generalDoc.RootElement, trackInfo, out matchedTitle, out matchedArtist);
            if (lyrics != null)
            {
                ApplyMatchedIdentity(track, matchedTitle, matchedArtist);
                track.Lyrics = lyrics;
                return track;
            }

            track.Lyrics = new NoneLyric("No lyrics found");
        }
        catch (Exception ex)
        {
            ProviderLog.WriteFailure(_logger, DisplayName, ex);
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }

    private async Task<bool> TryGetBySignatureAsync(Track track, TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        if (!TrackDuration.IsSongLength(trackInfo.Duration))
            return false;

        var seconds = (int)Math.Round(trackInfo.Duration.Value.TotalSeconds, MidpointRounding.AwayFromZero);
        using var direct = await LrcLibAPI.GetLyricsBySignature(trackInfo.Title, trackInfo.Artist, trackInfo.Album, seconds, cancellationToken);
        if (direct == null)
            return false;

        var lyrics = ExtractLyricsFromResult(direct.RootElement);
        if (lyrics == null)
            return false;

        var result = direct.RootElement;
        ApplyMatchedIdentity(
            track,
            result.TryGetProperty("trackName", out var title) ? title.GetString() : null,
            result.TryGetProperty("artistName", out var artist) ? artist.GetString() : null);
        track.Lyrics = lyrics;
        return true;
    }

    internal static ILyric PickBestLyrics(JsonElement searchResults, TrackInfo trackInfo)
    {
        return PickBestLyrics(searchResults, trackInfo, out _, out _);
    }

    internal static ILyric PickBestLyrics(
        JsonElement searchResults,
        TrackInfo trackInfo,
        out string matchedTitle,
        out string matchedArtist)
    {
        matchedTitle = null;
        matchedArtist = null;

        if (searchResults.ValueKind != JsonValueKind.Array)
            return null;

        ILyric best = null;
        var bestScore = 0;
        var bestIsSynced = false;
        var bestIsInstrumental = false;
        double? bestDurationDelta = null;
        var querySeconds = TrackDuration.IsSongLength(trackInfo.Duration)
            ? trackInfo.Duration.Value.TotalSeconds
            : (double?)null;

        foreach (var result in searchResults.EnumerateArray())
        {
            var resultTitle = result.TryGetProperty("trackName", out var titleProp) ? titleProp.GetString() : null;
            var resultArtist = result.TryGetProperty("artistName", out var artistProp) ? artistProp.GetString() : null;
            var score = TrackMatch.Score(resultTitle, resultArtist, trackInfo);
            if (!TrackMatch.IsAcceptable(score))
                continue;

            var lyrics = ExtractLyricsFromResult(result);
            if (lyrics is null or NoneLyric)
                continue;

            var isSynced = lyrics is SyncedLyric;
            var isInstrumental = lyrics is InstrumentalLyric;
            var durationDelta = DurationDelta(result, querySeconds);
            if (best == null || IsBetterMatch(score, isSynced, isInstrumental, durationDelta, bestScore, bestIsSynced, bestIsInstrumental, bestDurationDelta))
            {
                best = lyrics;
                bestScore = score;
                bestIsSynced = isSynced;
                bestIsInstrumental = isInstrumental;
                bestDurationDelta = durationDelta;
                matchedTitle = resultTitle;
                matchedArtist = resultArtist;
            }
        }

        return best;
    }

    private static bool IsBetterMatch(
        int score,
        bool isSynced,
        bool isInstrumental,
        double? durationDelta,
        int bestScore,
        bool bestIsSynced,
        bool bestIsInstrumental,
        double? bestDurationDelta)
    {
        if (score != bestScore)
            return score > bestScore;

        var durationCompare = CompareDurationDelta(durationDelta, bestDurationDelta);
        if (durationCompare != 0)
            return durationCompare < 0;

        if (isSynced != bestIsSynced)
            return isSynced;

        return bestIsInstrumental && !isInstrumental;
    }

    private static int CompareDurationDelta(double? candidate, double? currentBest)
    {
        if (candidate is null && currentBest is null)
            return 0;
        if (candidate is null)
            return 1;
        if (currentBest is null)
            return -1;
        return candidate.Value.CompareTo(currentBest.Value);
    }

    private static double? DurationDelta(JsonElement result, double? querySeconds)
    {
        if (querySeconds is not { } expected || !TryGetDurationSeconds(result, out var seconds))
            return null;

        return Math.Abs(seconds - expected);
    }

    private static bool TryGetDurationSeconds(JsonElement result, out double seconds)
    {
        seconds = 0;
        if (!result.TryGetProperty("duration", out var duration) || duration.ValueKind != JsonValueKind.Number)
            return false;

        return duration.TryGetDouble(out seconds) && seconds > 0;
    }

    private static void ApplyMatchedIdentity(Track track, string title, string artist)
    {
        if (!string.IsNullOrWhiteSpace(title))
            track.Title = title;
        if (!string.IsNullOrWhiteSpace(artist))
            track.Artist = artist;
    }

    private static ILyric ExtractLyricsFromResult(JsonElement result)
    {
        if (result.TryGetProperty("instrumental", out var instrumentalProperty) &&
            instrumentalProperty.GetBoolean())
        {
            return new InstrumentalLyric();
        }

        if (result.TryGetProperty("syncedLyrics", out var syncedLyricsProperty) &&
            syncedLyricsProperty.ValueKind != JsonValueKind.Null &&
            !string.IsNullOrEmpty(syncedLyricsProperty.GetString()))
        {
            var syncedLyrics = syncedLyricsProperty.GetString();
            return new SyncedLyric(syncedLyrics, SyncedLyricType.Lrc);
        }

        if (result.TryGetProperty("plainLyrics", out var plainLyricsProperty) &&
            plainLyricsProperty.ValueKind != JsonValueKind.Null &&
            !string.IsNullOrEmpty(plainLyricsProperty.GetString()))
        {
            var plainLyrics = plainLyricsProperty.GetString();
            return new UnsyncedLyric(plainLyrics);
        }

        return null;
    }
}
