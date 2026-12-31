using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace LyricsProviders.Limusic;

public class LimusicTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "Limusic";
    public string DisplayName => Name;

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo)
    {
        var track = new Track(trackInfo);
        try
        {
            if (!YouTubePlayback.IsPossibleYouTubeSource(trackInfo))
            {
                track.Lyrics = new NoneLyric("Limusic is only used for YouTube tracks");
                return track;
            }

            var videoId = trackInfo.YouTubeVideoId;
            if (string.IsNullOrWhiteSpace(videoId))
                videoId = await YouTubeCaptions.YouTubeCaptionsAPI.SearchVideoIdAsync(trackInfo);

            if (string.IsNullOrWhiteSpace(videoId))
            {
                track.Lyrics = new NoneLyric("No YouTube video id");
                return track;
            }

            var json = await LimusicAPI.GetLyricsJsonAsync(videoId);
            var lrc = TryConvertToLrc(json, videoId);
            if (string.Equals(lrc, InstrumentalLyric.Marker, StringComparison.Ordinal))
            {
                track.Lyrics = new InstrumentalLyric();
                return track;
            }

            if (string.IsNullOrWhiteSpace(lrc))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            track.Lyrics = new SyncedLyric(lrc, SyncedLyricType.Lrc);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error fetching lyrics from Limusic");
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }

    internal static string TryConvertToLrc(string json, string expectedVideoId)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("video_id", out var videoProp) &&
            !string.Equals(videoProp.GetString(), expectedVideoId, StringComparison.Ordinal))
        {
            return null;
        }

        if (root.TryGetProperty("instrumental", out var instrumental) && instrumental.ValueKind == JsonValueKind.True)
            return InstrumentalLyric.Marker;

        if (!root.TryGetProperty("lines", out var lines) || lines.ValueKind != JsonValueKind.Array)
            return null;

        var builder = new StringBuilder();
        var timed = 0;
        foreach (var line in lines.EnumerateArray())
        {
            var text = line.TryGetProperty("text", out var textProp) ? textProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            if (line.TryGetProperty("time_ms", out var timeProp) && timeProp.TryGetInt64(out var timeMs) && timeMs >= 0)
            {
                builder.AppendLine(LrcParser.FormatLine(TimeSpan.FromMilliseconds(timeMs), text.Trim()));
                timed++;
            }
        }

        return timed == 0 ? null : builder.ToString();
    }
}
