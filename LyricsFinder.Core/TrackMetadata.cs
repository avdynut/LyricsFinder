using System;

namespace LyricsFinder.Core
{
    /// <summary>
    /// Detects SMTC placeholder metadata that should not trigger a lyrics search.
    /// </summary>
    public static class TrackMetadata
    {
        public static bool IsPlaceholderTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                return true;

            var text = title.Trim();
            return text.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                   || text.Equals("Unknown title", StringComparison.OrdinalIgnoreCase)
                   || text.Equals("Unknown track", StringComparison.OrdinalIgnoreCase)
                   || text.Equals("Unknown song", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSearchable(string title) => !IsPlaceholderTitle(title);
    }
}
