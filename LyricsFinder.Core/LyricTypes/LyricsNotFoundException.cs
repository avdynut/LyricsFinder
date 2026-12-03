using System;

namespace LyricsFinder.Core.LyricTypes
{
    /// <summary>
    /// Thrown by a provider when it works correctly but has no lyrics for the track.
    /// </summary>
    public sealed class LyricsNotFoundException : Exception
    {
        public LyricsNotFoundException(string message)
            : base(message)
        {
        }
    }
}
