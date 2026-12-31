using System;
using System.Collections.Generic;

namespace LyricsFinder.Core.LyricTypes
{
    /// <summary>
    /// A provider confirmed the track has no sung lyrics.
    /// </summary>
    public sealed class InstrumentalLyric : ILyric
    {
        public const string Marker = "[INSTRUMENTAL]";

        public string Text { get; set; } = Marker;
        public IEnumerable<Uri> Links { get; set; }
        public Uri Source { get; set; }
    }
}
