using System;

namespace LyricsFinder.Core
{
    /// <summary>
    /// Decides when a player timeline is the song itself.
    /// Manual search and audio recognition can name a song that is only a section of a long video,
    /// and that video length must not choose the lyrics.
    /// </summary>
    public static class TrackDuration
    {
        public static readonly TimeSpan MinSongLength = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan MaxSongLength = TimeSpan.FromMinutes(15);

        public static bool IsSongLength(TimeSpan? duration) =>
            duration is { } value && value >= MinSongLength && value <= MaxSongLength;
    }
}