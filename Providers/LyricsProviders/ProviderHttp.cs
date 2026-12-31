using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders;

internal static class ProviderHttp
{
    public static HttpClient CreateClient(TimeSpan timeout, string userAgent = null)
    {
        var client = new HttpClient { Timeout = timeout };
        if (!string.IsNullOrWhiteSpace(userAgent))
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", userAgent);
        return client;
    }

    public static async Task<string> GetStringAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        var payload = await GetStringAsync(client, url, cancellationToken).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(payload) ? null : JsonDocument.Parse(payload);
    }

    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
