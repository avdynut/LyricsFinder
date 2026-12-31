using System;
using System.Net;
using System.Net.Http;
using System.Threading;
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

    public static Task<string> GetLyricsJsonAsync(string videoId) =>
        GetLyricsJsonAsync(videoId, CancellationToken.None);

    public static async Task<string> GetLyricsJsonAsync(string videoId, CancellationToken cancellationToken)
    {
        var url = "https://lyrics.limusic.app/v1/lyrics/" + Uri.EscapeDataString(videoId);
        return await ProviderHttp.GetStringAsync(_client, url, cancellationToken);
    }
}
