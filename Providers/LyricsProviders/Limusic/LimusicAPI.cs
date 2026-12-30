using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace LyricsProviders.Limusic;

internal static class LimusicAPI
{
    private static readonly HttpClient _client = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    static LimusicAPI()
    {
        _client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Lyrixound/2.1.0 (https://lyrixound.app/)");
    }

    public static async Task<string> GetLyricsJsonAsync(string videoId)
    {
        var url = "https://lyrics.limusic.app/v1/lyrics/" + Uri.EscapeDataString(videoId);
        using var response = await _client.GetAsync(url);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
