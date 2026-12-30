using LyricsFinder.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LyricsProviders.YouTubeCaptions;

internal static class YouTubeCaptionsAPI
{
    private static readonly HttpClient _client = new()
    {
        Timeout = TimeSpan.FromSeconds(12),
    };

    private static readonly (string ClientName, string ClientVersion, string UserAgent)[] Clients =
    [
        ("ANDROID", "20.10.38", "com.google.android.youtube/20.10.38 (Linux; U; Android 14) gzip"),
        ("IOS", "20.10.4", "com.google.ios.youtube/20.10.4 (iPhone16,2; U; CPU iOS 18_3_2 like Mac OS X;)"),
        ("WEB", "2.20250320.01.00", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36"),
    ];

    public static async Task<string> SearchVideoIdAsync(TrackInfo trackInfo)
    {
        var query = $"{trackInfo.Artist} {trackInfo.Title}".Trim();
        if (string.IsNullOrWhiteSpace(query))
            return null;

        var body = JsonSerializer.Serialize(new
        {
            context = new { client = new { clientName = "ANDROID", clientVersion = "20.10.38", hl = "en", gl = "US" } },
            query
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/search?prettyPrint=false")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", Clients[0].UserAgent);

        using var response = await _client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return null;

        var json = await response.Content.ReadAsStringAsync();
        return PickBestVideoId(json, trackInfo);
    }

    public static async Task<string> GetCaptionsLrcAsync(string videoId, string preferredLanguage)
    {
        foreach (var client in Clients)
        {
            var playerJson = await GetPlayerJsonAsync(videoId, client);
            if (string.IsNullOrWhiteSpace(playerJson))
                continue;

            var trackUrl = PickCaptionTrackUrl(playerJson, preferredLanguage);
            if (string.IsNullOrWhiteSpace(trackUrl))
                continue;

            var captions = await GetStringAsync(ForceJson3(trackUrl), client.UserAgent);
            var lrc = LyricTextConverter.CaptionJsonToLrc(captions);
            if (!string.IsNullOrWhiteSpace(lrc))
                return lrc;
        }

        return null;
    }

    internal static string PickBestVideoId(string searchJson, TrackInfo trackInfo)
    {
        using var doc = JsonDocument.Parse(searchJson);
        var hits = new List<(string VideoId, string Title, int Score)>();
        CollectVideos(doc.RootElement, hits);

        string bestId = null;
        var bestScore = 0;
        foreach (var hit in hits)
        {
            var score = ScoreVideoTitle(hit.Title, trackInfo);
            if (score > bestScore)
            {
                bestScore = score;
                bestId = hit.VideoId;
            }
        }

        return bestScore > 0 ? bestId : hits.FirstOrDefault().VideoId;
    }

    internal static string PickCaptionTrackUrl(string playerJson, string preferredLanguage)
    {
        using var doc = JsonDocument.Parse(playerJson);
        if (!doc.RootElement.TryGetProperty("captions", out var captions) ||
            !captions.TryGetProperty("playerCaptionsTracklistRenderer", out var renderer) ||
            !renderer.TryGetProperty("captionTracks", out var tracks) ||
            tracks.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        JsonElement? best = null;
        var bestRank = int.MaxValue;
        var preferred = (preferredLanguage ?? "en").Split('-')[0];

        foreach (var track in tracks.EnumerateArray())
        {
            var lang = track.TryGetProperty("languageCode", out var langProp) ? langProp.GetString() : null;
            var kind = track.TryGetProperty("kind", out var kindProp) ? kindProp.GetString() : null;
            var isAsr = string.Equals(kind, "asr", StringComparison.OrdinalIgnoreCase);
            var langMatch = !string.IsNullOrWhiteSpace(lang) &&
                            (lang.Equals(preferredLanguage, StringComparison.OrdinalIgnoreCase) ||
                             lang.StartsWith(preferred, StringComparison.OrdinalIgnoreCase));

            var rank = (isAsr ? 2 : 0) + (langMatch ? 0 : 1);
            if (rank < bestRank)
            {
                bestRank = rank;
                best = track;
            }
        }

        return best is JsonElement chosen && chosen.TryGetProperty("baseUrl", out var urlProp)
            ? urlProp.GetString()
            : null;
    }

    private static async Task<string> GetPlayerJsonAsync(string videoId, (string ClientName, string ClientVersion, string UserAgent) client)
    {
        var body = JsonSerializer.Serialize(new
        {
            context = new { client = new { clientName = client.ClientName, clientVersion = client.ClientVersion, hl = "en", gl = "US" } },
            videoId
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/player?prettyPrint=false")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", client.UserAgent);

        using var response = await _client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadAsStringAsync();
    }

    private static async Task<string> GetStringAsync(string url, string userAgent)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        using var response = await _client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadAsStringAsync();
    }

    private static string ForceJson3(string baseUrl)
    {
        if (Regex.IsMatch(baseUrl, @"[?&]fmt="))
            return Regex.Replace(baseUrl, @"([?&])fmt=[^&]*", "$1fmt=json3");
        return baseUrl + (baseUrl.Contains('?') ? "&" : "?") + "fmt=json3";
    }

    private static void CollectVideos(JsonElement element, List<(string VideoId, string Title, int Score)> hits)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("videoId", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                {
                    var id = idProp.GetString();
                    if (!string.IsNullOrWhiteSpace(id) && id.Length == 11)
                    {
                        var title = ReadTitle(element);
                        if (!hits.Any(h => h.VideoId == id))
                            hits.Add((id, title, 0));
                    }
                }

                foreach (var property in element.EnumerateObject())
                    CollectVideos(property.Value, hits);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectVideos(item, hits);
                break;
        }
    }

    private static string ReadTitle(JsonElement element)
    {
        if (!element.TryGetProperty("title", out var title))
            return null;
        if (title.ValueKind == JsonValueKind.String)
            return title.GetString();
        if (title.TryGetProperty("simpleText", out var simple))
            return simple.GetString();
        if (title.TryGetProperty("runs", out var runs) && runs.ValueKind == JsonValueKind.Array)
            return string.Concat(runs.EnumerateArray().Select(r => r.TryGetProperty("text", out var t) ? t.GetString() : null));
        return null;
    }

    private static int ScoreVideoTitle(string videoTitle, TrackInfo trackInfo)
    {
        if (string.IsNullOrWhiteSpace(videoTitle) || trackInfo == null)
            return 0;

        var title = TrackMatch.Normalize(trackInfo.Title);
        var artist = TrackMatch.Normalize(trackInfo.Artist);
        var video = TrackMatch.Normalize(videoTitle);
        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(video))
            return 0;

        var score = 0;
        if (video.Contains(title))
            score += 3;
        if (!string.IsNullOrEmpty(artist) && video.Contains(artist))
            score += 2;
        if (video.Contains("lyric"))
            score += 1;
        return score;
    }
}
