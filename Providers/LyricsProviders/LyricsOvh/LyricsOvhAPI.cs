using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace LyricsProviders.LyricsOvh;

public static class LyricsOvhApi
{
    private static readonly HttpClient _client = new()
    {
        BaseAddress = new Uri("https://api.lyrics.ovh/"),
        Timeout = TimeSpan.FromSeconds(10),
    };

    public static Task<JsonDocument> SuggestSongs(string query) =>
        SuggestSongs(query, CancellationToken.None);

    public static async Task<JsonDocument> SuggestSongs(string query, CancellationToken cancellationToken)
    {
        var url = $"suggest/{HttpUtility.UrlEncode(query)}";
        return await MakeRequestAsync(url, cancellationToken);
    }

    public static Task<JsonDocument> GetLyrics(string artist, string title) =>
        GetLyrics(artist, title, CancellationToken.None);

    public static async Task<JsonDocument> GetLyrics(string artist, string title, CancellationToken cancellationToken)
    {
        var url = $"v1/{HttpUtility.UrlEncode(artist)}/{HttpUtility.UrlEncode(title)}";
        return await MakeRequestAsync(url, cancellationToken);
    }

    public static Task<JsonDocument> MatchLyrics(string artist, string title) =>
        MatchLyrics(artist, title, CancellationToken.None);

    public static async Task<JsonDocument> MatchLyrics(string artist, string title, CancellationToken cancellationToken)
    {
        var suggested = await SuggestSongs($"{artist} {title}", cancellationToken);
        var count = suggested.RootElement.GetProperty("total").GetInt32();

        if (count > 0)
        {
            var track = suggested.RootElement.GetProperty("data")[0];
            artist = track.GetProperty("artist").GetProperty("name").GetString();
            title = track.GetProperty("title").GetString();
            return await GetLyrics(artist, title, cancellationToken);
        }
        else
        {
            return await GetLyrics(artist, title, cancellationToken);
        }
    }

    private static async Task<JsonDocument> MakeRequestAsync(string url, CancellationToken cancellationToken)
    {
        var response = await ProviderHttp.GetStringAsync(_client, new Uri(_client.BaseAddress, url).ToString(), cancellationToken);
        if (string.IsNullOrWhiteSpace(response))
            throw new HttpRequestException("lyrics.ovh returned no lyrics.", null, System.Net.HttpStatusCode.NotFound);
        return JsonDocument.Parse(response);
    }
}
