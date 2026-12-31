using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.YouTubeCaptions;

public class YouTubeCaptionsTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "YouTube Captions";
    public string DisplayName => Name;

    public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
        FindTrackAsync(trackInfo, CancellationToken.None);

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        var track = new Track(trackInfo);
        try
        {
            _logger.Debug($"YouTube Captions checking player '{trackInfo?.PlayerId}', video id '{trackInfo?.YouTubeVideoId}', {trackInfo?.Artist} - {trackInfo?.Title}");
            if (!YouTubePlayback.IsPossibleYouTubeSource(trackInfo))
            {
                _logger.Debug("YouTube Captions skipped: not a YouTube source");
                track.Lyrics = new NoneLyric("YouTube captions are only used for YouTube tracks");
                return track;
            }

            var videoId = trackInfo.YouTubeVideoId;
            if (string.IsNullOrWhiteSpace(videoId))
            {
                _logger.Debug("YouTube Captions not found: no video id");
                track.Lyrics = new NoneLyric("No YouTube video id");
                return track;
            }

            _logger.Debug($"YouTube Captions using video id {videoId}");
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var lrc = await YouTubeCaptionsAPI.GetCaptionsLrcAsync(videoId, language, cancellationToken);
            if (string.IsNullOrWhiteSpace(lrc))
            {
                _logger.Debug($"YouTube Captions not found for {videoId}");
                track.Lyrics = new NoneLyric("No captions found");
                return track;
            }

            _logger.Debug($"YouTube Captions found lyrics for {videoId}");

            track.Lyrics = new SyncedLyric(lrc, SyncedLyricType.Lrc)
            {
                Source = new Uri("https://www.youtube.com/watch?v=" + videoId)
            };
        }
        catch (Exception ex)
        {
            ProviderLog.WriteFailure(_logger, DisplayName, ex);
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }
}
