using LyricsFinder.Core;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace SmtcWatcher
{
    /// <summary>
    /// Fetches media info from system media transport controls in cycle.
    /// The watcher will be removed when Microsoft fixes a bug with SMTC events.
    /// </summary>
    public class CyclicalSmtcWatcher : MusicWatcher
    {
        private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(3);

        private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
        private readonly CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();

        private GlobalSystemMediaTransportControlsSession _currentSession;

        public TimeSpan Interval { get; }

        public CyclicalSmtcWatcher(TimeSpan interval)
        {
            Interval = interval;

            Task.Run(Process, _cancellationTokenSource.Token);
        }

        private async Task Process()
        {
            _logger.Debug($"Initialize music watcher with timer {Interval}");

            // Request the session manager once, not per iteration: each request creates an
            // out-of-process COM proxy into NPSMSvc that is never released. Re-request only
            // after a failed or hung read, since a broken proxy never recovers.
            GlobalSystemMediaTransportControlsSessionManager sessionManager = null;
            var token = _cancellationTokenSource.Token;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    sessionManager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

                    _currentSession = sessionManager.GetCurrentSession();

                    PlayerId = _currentSession?.SourceAppUserModelId;

                    if (_currentSession != null)
                    {
                        await GetMediaPropertiesAsync(token);
                        GetPlaybackInfo();
                        GetTimeline();
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "SMTC read failed, requesting a new session manager");
                    sessionManager = null;
                }

                try
                {
                    await Task.Delay(Interval, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            _logger.Debug("Music watcher loop stopped");
        }

        private async Task GetMediaPropertiesAsync(CancellationToken token)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(ReadTimeout);

            if (await _currentSession.TryGetMediaPropertiesAsync().AsTask(timeout.Token) is GlobalSystemMediaTransportControlsSessionMediaProperties mp)
            {
                TrackTextCleaner.CleanTrack(mp.Artist, mp.Title, out var artist, out var title);
                var next = new Track
                {
                    Artist = artist,
                    Title = title,
                    Album = mp.AlbumTitle,
                    Genres = mp.Genres,
                    Thumbnail = mp.Thumbnail,
                    Duration = TryGetTrackDuration(),
                    PlayerId = PlayerId,
                    YouTubeVideoId = YouTubePlayback.TryExtractVideoId(mp.Title)
                                     ?? YouTubePlayback.TryExtractVideoId(mp.AlbumTitle)
                                     ?? YouTubePlayback.TryExtractVideoId(mp.Artist)
                };

                if (Track != null && Track.Equals(next))
                {
                    if (next.Duration is { } duration)
                    {
                        Track.Duration = duration;
                    }

                    RaiseThumbnailChanged(mp.Thumbnail);
                }
                else
                {
                    Track = next;
                    RaiseTrackProgress();
                }
                //_logger.Debug($"Artist: {mp.Artist}, Title: {mp.Title}, Album: {mp.AlbumTitle}, Genres: {string.Join(";", mp.Genres)}, Type: {mp.PlaybackType}, Thumbnail: {mp.Thumbnail}");
            }
        }

        private void GetPlaybackInfo()
        {
            if (_currentSession?.GetPlaybackInfo() is GlobalSystemMediaTransportControlsSessionPlaybackInfo playback)
            {
                PlayerState = GetPlayerState(playback.PlaybackStatus);
                //_logger.Debug($"PlaybackType: {playback.PlaybackType}, PlaybackStatus: {playback.PlaybackStatus}, Rate: {playback.PlaybackRate}");
            }
        }

        private void GetTimeline()
        {
            if (_currentSession?.GetTimelineProperties() is GlobalSystemMediaTransportControlsSessionTimelineProperties timeline)
            {
                if (Track != null && TryGetTrackDuration(timeline) is { } duration)
                {
                    Track.Duration = duration;
                }

                UpdateTimeline(timeline.Position, timeline.LastUpdatedTime);
                //_logger.Debug($"Position: {timeline.Position}, StartTime: {timeline.StartTime}, EndTime: {timeline.EndTime}, LastUpdatedTime: {timeline.LastUpdatedTime}");
            }
        }

        private TimeSpan? TryGetTrackDuration()
        {
            return _currentSession?.GetTimelineProperties() is GlobalSystemMediaTransportControlsSessionTimelineProperties timeline
                ? TryGetTrackDuration(timeline)
                : null;
        }

        private static TimeSpan? TryGetTrackDuration(GlobalSystemMediaTransportControlsSessionTimelineProperties timeline)
        {
            var duration = timeline.EndTime - timeline.StartTime;
            if (duration <= TimeSpan.Zero || duration > TimeSpan.FromHours(24))
                return null;

            return duration;
        }

        public override void Dispose()
        {
            _cancellationTokenSource.Cancel();
            _cancellationTokenSource.Dispose();
        }

        private static PlayerState GetPlayerState(GlobalSystemMediaTransportControlsSessionPlaybackStatus playbackStatus) =>
            playbackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => PlayerState.Stopped,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => PlayerState.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => PlayerState.Paused,
                _ => PlayerState.Unknown
            };
    }
}
