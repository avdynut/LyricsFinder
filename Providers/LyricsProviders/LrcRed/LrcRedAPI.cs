using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace LyricsProviders.LrcRed;

internal static class LrcRedAPI
{
    // lrc.red requires an identifying User-Agent with a link and contact address.
    internal const string UserAgent = "Lyrixound/2.1.0 (https://lyrixound.app/; a.arekhva@gmail.com)";

    private static readonly HttpClient _client = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    static LrcRedAPI()
    {
        _client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
    }

    public static Task<JsonDocument> SearchAsync(string query) =>
        SearchAsync(query, CancellationToken.None);

    public static async Task<JsonDocument> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var url = "https://lrc.red/search.json?q=" + HttpUtility.UrlEncode(query);
        var doc = await ProviderHttp.GetJsonAsync(_client, url, cancellationToken);
        return doc ?? JsonDocument.Parse("{\"hits\":[]}");
    }

    public static Task<string> GetLrcAsync(string isrc) =>
        GetLrcAsync(isrc, CancellationToken.None);

    public static async Task<string> GetLrcAsync(string isrc, CancellationToken cancellationToken)
    {
        var url = "https://lrc.red/s/" + Uri.EscapeDataString(isrc) + ".lrc";
        return await ProviderHttp.GetStringAsync(_client, url, cancellationToken);
    }
}
