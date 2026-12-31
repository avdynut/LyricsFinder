using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.YouTubeCaptions;

internal static class YouTubeCaptionsAPI
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    private static readonly HttpClient ClientHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(12),
    };

    private static readonly (string ClientName, string ClientVersion, string ClientNumber, string UserAgent)[] Clients =
    [
        ("VISIONOS", "1.02", "101", "Mozilla/5.0 (Macintosh; Intel Mac OS X 15_7_3) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Safari/605.1.15"),
        ("IOS", "20.10.38", "5", "com.google.ios.youtube/20.10.38 (iPhone16,2; U; CPU iOS 18_3_2 like Mac OS X;)"),
        ("ANDROID", "21.26.364", "3", "com.google.android.youtube/21.26.364 (Linux; U; Android 11) gzip"),
        ("ANDROID", "20.10.38", "3", "com.google.android.youtube/20.10.38 (Linux; U; Android 14) gzip"),
        ("TVHTML5", "7.20250319.16.00", "7", "Mozilla/5.0 (ChromiumStylePlatform) Cobalt/Version"),
    ];

    private static string _visitorData;

    public static Task<string> SearchVideoIdAsync(TrackInfo trackInfo) =>
        SearchVideoIdAsync(trackInfo, CancellationToken.None);

    public static async Task<string> SearchVideoIdAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        var query = $"{trackInfo?.Artist} {trackInfo?.Title}".Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            Logger.Debug("YouTube search skipped: empty artist and title");
            return null;
        }

        Logger.Debug($"YouTube search query '{query}', duration {trackInfo.Duration}");
        var body = JsonSerializer.Serialize(new
        {
            context = new { client = new { clientName = "ANDROID", clientVersion = "20.10.38", hl = "en", gl = "US" } },
            query
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/search?prettyPrint=false")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", Clients[3].UserAgent);
        request.Headers.TryAddWithoutValidation("X-Youtube-Client-Name", "3");
        request.Headers.TryAddWithoutValidation("X-Youtube-Client-Version", "20.10.38");

        using var response = await ClientHttp.SendAsync(request, cancellationToken);
        Logger.Debug($"YouTube search HTTP {(int)response.StatusCode}");
        if (!response.IsSuccessStatusCode)
            return null;

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var videoId = PickBestVideoId(json, trackInfo);
        Logger.Debug(string.IsNullOrWhiteSpace(videoId)
            ? "YouTube search found no matching video id"
            : $"YouTube search chose video id {videoId}");
        return videoId;
    }

    public static Task<string> GetCaptionsLrcAsync(string videoId, string preferredLanguage) =>
        GetCaptionsLrcAsync(videoId, preferredLanguage, CancellationToken.None);

    public static async Task<string> GetCaptionsLrcAsync(string videoId, string preferredLanguage, CancellationToken cancellationToken)
    {
        Logger.Debug($"YouTube captions start for {videoId}, language {preferredLanguage}");
        var visitor = await GetVisitorDataAsync(cancellationToken);

        foreach (var client in Clients)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var playerJson = await GetPlayerJsonAsync(videoId, client, visitor, cancellationToken);
            if (string.IsNullOrWhiteSpace(playerJson))
            {
                Logger.Debug($"YouTube player {client.ClientName} {client.ClientVersion} returned no body");
                continue;
            }

            var status = ReadPlayability(playerJson);
            Logger.Debug($"YouTube player {client.ClientName} {client.ClientVersion} playability {status}");

            var trackUrl = PickCaptionTrackUrl(playerJson, preferredLanguage);
            if (string.IsNullOrWhiteSpace(trackUrl))
            {
                Logger.Debug($"YouTube player {client.ClientName} listed no caption tracks");
                continue;
            }

            if (trackUrl.Contains("exp=xpe", StringComparison.OrdinalIgnoreCase))
                Logger.Debug($"YouTube caption URL from {client.ClientName} requires a PO token");

            var captions = await GetStringAsync(ForceJson3(trackUrl), client.UserAgent, cancellationToken);
            Logger.Debug($"YouTube timedtext from {client.ClientName} length {captions?.Length ?? 0}");
            var lrc = LyricTextConverter.CaptionJsonToLrc(captions);
            if (!string.IsNullOrWhiteSpace(lrc))
            {
                Logger.Debug($"YouTube captions parsed from {client.ClientName} timedtext");
                return lrc;
            }

            Logger.Debug($"YouTube timedtext from {client.ClientName} did not parse into lyrics");
        }

        var panel = await GetTranscriptPanelAsync(videoId, cancellationToken);
        var panelLrc = TranscriptPanelToLrc(panel);
        if (!string.IsNullOrWhiteSpace(panelLrc))
        {
            Logger.Debug("YouTube captions parsed from transcript panel");
            return panelLrc;
        }

        Logger.Debug($"YouTube captions not found for {videoId}");
        return null;
    }

    internal static string PickBestVideoId(string searchJson, TrackInfo trackInfo)
    {
        using var doc = JsonDocument.Parse(searchJson);
        var hits = new List<SearchHit>();
        CollectVideos(doc.RootElement, hits);
        Logger.Debug($"YouTube search parsed {hits.Count} video hits");

        SearchHit best = null;
        var bestScore = 0;
        foreach (var hit in hits)
        {
            var score = ScoreHit(hit, trackInfo);
            Logger.Debug($"YouTube hit {hit.VideoId} score {score} '{hit.Title}' length {hit.Length}");
            if (score > bestScore)
            {
                bestScore = score;
                best = hit;
            }
        }

        return bestScore >= 3 ? best?.VideoId : null;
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

    internal static string TranscriptPanelToLrc(string panelJson)
    {
        if (string.IsNullOrWhiteSpace(panelJson))
            return null;

        using var doc = JsonDocument.Parse(panelJson);
        var lines = new List<string>();
        CollectPanelSegments(doc.RootElement, lines);
        return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    internal static string BuildTranscriptPanelParams(string videoId)
    {
        var id = Encoding.ASCII.GetBytes(videoId ?? string.Empty);
        var inner = new List<byte> { 0x0A, (byte)id.Length };
        inner.AddRange(id);
        inner.Add(0x18);
        inner.Add(0x01);

        var outer = new List<byte> { 0xAA, 0x09, (byte)inner.Count };
        outer.AddRange(inner);
        return Convert.ToBase64String(outer.ToArray());
    }

    private static async Task<string> GetVisitorDataAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_visitorData))
            return _visitorData;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.youtube.com/sw.js_data");
            request.Headers.TryAddWithoutValidation("Accept", "application/json");
            request.Headers.TryAddWithoutValidation("User-Agent", "com.google.android.youtube/20.10.38 (Linux; U; Android 11) gzip");
            using var response = await ClientHttp.SendAsync(request, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (raw.StartsWith(")]}'", StringComparison.Ordinal))
                raw = raw[4..];

            using var doc = JsonDocument.Parse(raw);
            var visitor = doc.RootElement[0][2][0][0][13].GetString();
            _visitorData = visitor;
            Logger.Debug(string.IsNullOrWhiteSpace(visitor)
                ? "YouTube visitor data was empty"
                : "YouTube visitor data resolved");
            return visitor;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "YouTube visitor data lookup failed");
            return null;
        }
    }

    private static async Task<string> GetPlayerJsonAsync(
        string videoId,
        (string ClientName, string ClientVersion, string ClientNumber, string UserAgent) client,
        string visitorData,
        CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            videoId,
            contentCheckOk = true,
            racyCheckOk = true,
            context = new
            {
                client = new
                {
                    clientName = client.ClientName,
                    clientVersion = client.ClientVersion,
                    visitorData,
                    hl = "en",
                    gl = "US"
                }
            }
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/player?prettyPrint=false")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", client.UserAgent);
        request.Headers.TryAddWithoutValidation("X-Youtube-Client-Name", client.ClientNumber);
        request.Headers.TryAddWithoutValidation("X-Youtube-Client-Version", client.ClientVersion);

        using var response = await ClientHttp.SendAsync(request, cancellationToken);
        Logger.Debug($"YouTube player {client.ClientName} HTTP {(int)response.StatusCode}");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static async Task<string> GetTranscriptPanelAsync(string videoId, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            context = new { client = new { clientName = "WEB", clientVersion = "2.20251201.00.00", hl = "en", gl = "US" } },
            panelId = "PAmodern_transcript_view",
            @params = BuildTranscriptPanelParams(videoId)
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/get_panel?prettyPrint=false")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        request.Headers.TryAddWithoutValidation("X-Youtube-Client-Name", "1");
        request.Headers.TryAddWithoutValidation("X-Youtube-Client-Version", "2.20251201.00.00");

        using var response = await ClientHttp.SendAsync(request, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        Logger.Debug($"YouTube transcript panel HTTP {(int)response.StatusCode} length {json?.Length ?? 0}");
        return response.IsSuccessStatusCode ? json : null;
    }

    private static async Task<string> GetStringAsync(string url, string userAgent, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        using var response = await ClientHttp.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            Logger.Debug($"YouTube timedtext HTTP {(int)response.StatusCode}");
            return null;
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static string ForceJson3(string baseUrl)
    {
        if (Regex.IsMatch(baseUrl, @"[?&]fmt="))
            return Regex.Replace(baseUrl, @"([?&])fmt=[^&]*", "$1fmt=json3");
        return baseUrl + (baseUrl.Contains('?') ? "&" : "?") + "fmt=json3";
    }

    private static string ReadPlayability(string playerJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(playerJson);
            if (!doc.RootElement.TryGetProperty("playabilityStatus", out var status))
                return "missing";

            var state = status.TryGetProperty("status", out var stateProp) ? stateProp.GetString() : "unknown";
            var reason = status.TryGetProperty("reason", out var reasonProp) ? reasonProp.GetString() : null;
            return string.IsNullOrWhiteSpace(reason) ? state : state + ": " + reason;
        }
        catch (Exception ex)
        {
            return "unreadable: " + ex.Message;
        }
    }

    private static void CollectVideos(JsonElement element, List<SearchHit> hits)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("videoId", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                {
                    var id = idProp.GetString();
                    if (!string.IsNullOrWhiteSpace(id) && id.Length == 11 && hits.All(h => h.VideoId != id))
                    {
                        hits.Add(new SearchHit(
                            id,
                            ReadTitle(element),
                            ReadText(element, "ownerText") ?? ReadText(element, "longBylineText") ?? ReadText(element, "shortBylineText"),
                            ParseLength(ReadText(element, "lengthText"))));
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

    private static void CollectPanelSegments(JsonElement element, List<string> lines)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("transcriptSegmentViewModel", out var segment))
                {
                    var text = segment.TryGetProperty("simpleText", out var textProp) ? textProp.GetString() : null;
                    var stamp = segment.TryGetProperty("timestamp", out var stampProp) ? stampProp.GetString() : null;
                    if (TryParseTimestamp(stamp, out var time))
                    {
                        var cleaned = LyricTextConverter.CleanYouTubeCaptionLine(text);
                        if (cleaned != null)
                            lines.Add(LrcParser.FormatLine(time, cleaned));
                    }
                }

                foreach (var property in element.EnumerateObject())
                    CollectPanelSegments(property.Value, lines);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectPanelSegments(item, lines);
                break;
        }
    }

    private static string ReadTitle(JsonElement element) => ReadText(element, "title");

    private static string ReadText(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
            return null;
        if (value.ValueKind == JsonValueKind.String)
            return value.GetString();
        if (value.TryGetProperty("simpleText", out var simple))
            return simple.GetString();
        if (value.TryGetProperty("runs", out var runs) && runs.ValueKind == JsonValueKind.Array)
            return string.Concat(runs.EnumerateArray().Select(r => r.TryGetProperty("text", out var t) ? t.GetString() : null));
        return null;
    }

    private static TimeSpan? ParseLength(string text)
    {
        return TryParseTimestamp(text, out var time) ? time : null;
    }

    private static bool TryParseTimestamp(string text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Trim().Split(':');
        if (parts.Length is < 2 or > 3)
            return false;

        var values = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                return false;
        }

        time = parts.Length == 3
            ? new TimeSpan(values[0], values[1], values[2])
            : new TimeSpan(0, values[0], values[1]);
        return true;
    }

    private static int ScoreHit(SearchHit hit, TrackInfo trackInfo)
    {
        if (trackInfo == null)
            return 0;

        var title = TrackMatch.Normalize(trackInfo.Title);
        var artist = TrackMatch.Normalize(trackInfo.Artist);
        var video = TrackMatch.Normalize(hit.Title);
        var channel = TrackMatch.Normalize(hit.Channel);
        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(video))
            return 0;

        var titleMatch = video.Contains(title) || title.Contains(video);
        if (!titleMatch)
            return 0;

        var artistMatch = !string.IsNullOrEmpty(artist) && (video.Contains(artist) || channel.Contains(artist));
        var durationMatch = false;
        var durationFar = false;
        if (trackInfo.Duration is { } duration && hit.Length is { } length)
        {
            var delta = Math.Abs((duration - length).TotalSeconds);
            durationMatch = delta <= 8;
            durationFar = delta > 25;
        }

        if (!artistMatch && !durationMatch)
            return 0;
        if (durationFar && !artistMatch)
            return 0;

        var score = 3;
        if (artistMatch)
            score += 2;
        if (video.Contains("lyric"))
            score += 1;
        if (durationMatch)
            score += 4;

        return score;
    }

    private sealed record SearchHit(string VideoId, string Title, string Channel, TimeSpan? Length);
}
