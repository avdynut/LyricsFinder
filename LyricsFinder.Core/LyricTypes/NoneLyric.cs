using LyricsFinder.Core;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;

namespace LyricsFinder.Core.LyricTypes
{
    public class NoneLyric : ILyric
    {
        public string Text { get; set; }
        public IEnumerable<Uri> Links { get; set; }
        public Uri Source { get; set; }

        public string Error { get; }

        public bool IsProviderFailure { get; }

        public NoneLyric(string error)
            : this(error, isProviderFailure: false)
        {
        }

        public NoneLyric(string error, bool isProviderFailure)
        {
            Error = error ?? throw new ArgumentNullException(nameof(error));
            IsProviderFailure = isProviderFailure;
        }

        public static NoneLyric FromException(Exception ex) =>
            new NoneLyric(ex.Message, IsProviderFailureException(ex));

        private static bool IsProviderFailureException(Exception ex) => ex switch
        {
            LyricsNotFoundException => false,
            HttpRequestException http => http.StatusCode != HttpStatusCode.NotFound,
            _ => true
        };
    }
}
