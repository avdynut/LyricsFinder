using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace LyricsProviders.KuGou;

internal static class KuGouAPI
{
    private static readonly HttpClient _client = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    static KuGouAPI()
    {
        _client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
    }

    public static Task<JsonDocument> SearchAsync(string artist, string title, TimeSpan? duration) =>
        SearchAsync(artist, title, duration, CancellationToken.None);

    public static async Task<JsonDocument> SearchAsync(string artist, string title, TimeSpan? duration, CancellationToken cancellationToken)
    {
        var keyword = string.IsNullOrWhiteSpace(artist) ? title : $"{artist} - {title}";
        var url = "https://lyrics.kugou.com/search?ver=1&man=yes&client=pc&hash=" +
                  $"&keyword={HttpUtility.UrlEncode(keyword)}";
        if (duration is { } length && length > TimeSpan.Zero)
            url += $"&duration={(int)Math.Round(length.TotalMilliseconds)}";

        return await GetJsonAsync(url, cancellationToken);
    }

    public static Task<string> DownloadLrcAsync(string id, string accessKey) =>
        DownloadLrcAsync(id, accessKey, CancellationToken.None);

    public static async Task<string> DownloadLrcAsync(string id, string accessKey, CancellationToken cancellationToken)
    {
        var url = "https://lyrics.kugou.com/download?ver=1&client=pc&fmt=lrc&charset=utf8" +
                  $"&id={HttpUtility.UrlEncode(id)}&accesskey={HttpUtility.UrlEncode(accessKey)}";
        using var doc = await GetJsonAsync(url, cancellationToken);
        var root = doc.RootElement;
        if (!root.TryGetProperty("status", out var status) || status.GetInt32() != 200)
            return null;
        if (!root.TryGetProperty("content", out var contentProp) || contentProp.ValueKind != JsonValueKind.String)
            return null;

        var encoded = contentProp.GetString();
        if (string.IsNullOrWhiteSpace(encoded))
            return null;

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
        }
        catch (FormatException)
        {
            return encoded;
        }
    }

    private static async Task<JsonDocument> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        var doc = await ProviderHttp.GetJsonAsync(_client, url, cancellationToken);
        return doc ?? JsonDocument.Parse("{}");
    }
}
