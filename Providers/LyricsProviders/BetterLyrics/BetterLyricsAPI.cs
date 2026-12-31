using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace LyricsProviders.BetterLyrics;

internal static class BetterLyricsAPI
{
    private static readonly HttpClient _client = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    static BetterLyricsAPI()
    {
        _client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Lyrixound/2.1.0 (https://lyrixound.app/)");
    }

    public static Task<string> GetTtmlAsync(string title, string artist, string album, TimeSpan? duration) =>
        GetTtmlAsync(title, artist, album, duration, CancellationToken.None);

    public static async Task<string> GetTtmlAsync(string title, string artist, string album, TimeSpan? duration, CancellationToken cancellationToken)
    {
        var url = "https://api.betterlyrics.org/getLyrics?s=" + HttpUtility.UrlEncode(title ?? string.Empty) +
                  "&a=" + HttpUtility.UrlEncode(artist ?? string.Empty);
        if (!string.IsNullOrWhiteSpace(album))
            url += "&al=" + HttpUtility.UrlEncode(album);
        if (duration is { } length && length > TimeSpan.Zero)
            url += "&d=" + (int)Math.Round(length.TotalSeconds);

        using var response = await _client.GetAsync(url, cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized)
            return null;

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(payload);
        return doc.RootElement.TryGetProperty("ttml", out var ttml) ? ttml.GetString() : null;
    }
}
