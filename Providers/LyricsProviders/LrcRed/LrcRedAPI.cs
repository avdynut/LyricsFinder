using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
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

    public static async Task<JsonDocument> SearchAsync(string query)
    {
        var url = "https://lrc.red/search.json?q=" + HttpUtility.UrlEncode(query);
        var response = await _client.GetStringAsync(url);
        return JsonDocument.Parse(response);
    }

    public static async Task<string> GetLrcAsync(string isrc)
    {
        var url = "https://lrc.red/s/" + Uri.EscapeDataString(isrc) + ".lrc";
        using var response = await _client.GetAsync(url);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
