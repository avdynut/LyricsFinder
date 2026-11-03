using System;

namespace LyricsFinder.Core
{
    public class TrackInfo
    {
        public string Artist { get; set; }
        public string Title { get; set; }
        public string Album { get; set; }

        /// <summary>
        /// Media length reported by the player, when known.
        /// A long video can contain the looked-up song, so callers must not treat every value as the song length.
        /// </summary>
        public TimeSpan? Duration { get; set; }

        public override string ToString() => $"{Artist} - {Title}";
    }
}
