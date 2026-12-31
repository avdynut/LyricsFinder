using LyricsFinder.Core;
using System;

namespace SmtcWatcher
{
    /// <summary>
    /// Observes current playing song.
    /// </summary>
    public abstract class MusicWatcher : IDisposable
    {
        private string _playerId;
        private PlayerState _playerState;
        private Track _track;
        private TimeSpan _trackProgress;

        /// <summary>
        /// The UTC time at which the timeline properties were last updated.
        /// </summary>
        public DateTimeOffset LastUpdatedTime { get; protected set; }

        /// <summary>
        /// Current player ID.
        /// </summary>
        public string PlayerId
        {
            get => _playerId;
            protected set
            {
                if (value != _playerId)
                {
                    _playerId = value;
                    PlayerChanged?.Invoke(this, _playerId);
                }
            }
        }

        /// <summary>
        /// Current player state.
        /// </summary>
        public PlayerState PlayerState
        {
            get => _playerState;
            protected set
            {
                if (value != _playerState)
                {
                    _playerState = value;
                    PlayerStateChanged?.Invoke(this, _playerState);
                }
            }
        }

        /// <summary>
        /// Current track.
        /// </summary>
        public Track Track
        {
            get => _track;
            protected set
            {
                if (value != _track)
                {
                    _track = value;
                    TrackChanged?.Invoke(this, _track);
                }
            }
        }

        /// <summary>
        /// Time progress of the current track.
        /// </summary>
        public TimeSpan TrackProgress
        {
            get => _trackProgress;
            protected set => UpdateTimeline(value, LastUpdatedTime);
        }

        protected void UpdateTimeline(TimeSpan position, DateTimeOffset lastUpdatedTime)
        {
            var positionChanged = position != _trackProgress;
            var timeChanged = lastUpdatedTime != LastUpdatedTime;
            LastUpdatedTime = lastUpdatedTime;
            _trackProgress = position;
            if (positionChanged || timeChanged)
                TrackProgressChanged?.Invoke(_trackProgress, LastUpdatedTime);
        }

        protected void RaiseTrackProgress()
        {
            TrackProgressChanged?.Invoke(_trackProgress, LastUpdatedTime);
        }

        /// <summary>
        /// Occurs when current player changed.
        /// </summary>
        public event EventHandler<string> PlayerChanged;

        /// <summary>
        /// Occurs when player state changed.
        /// </summary>
        public event EventHandler<PlayerState> PlayerStateChanged;

        /// <summary>
        /// Occurs when current track changed.
        /// </summary>
        public event EventHandler<Track> TrackChanged;

        /// <summary>
        /// Occurs when the same track reports a new thumbnail.
        /// </summary>
        public event Action<object> ThumbnailChanged;

        protected void RaiseThumbnailChanged(object thumbnail)
        {
            ThumbnailChanged?.Invoke(thumbnail);
        }

        /// <summary>
        /// Occurs when time progress changed.
        /// </summary>
        public event Action<TimeSpan, DateTimeOffset> TrackProgressChanged;

        public abstract void Dispose();
    }
}
