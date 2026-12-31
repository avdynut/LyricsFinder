using LyricsFinder.Core.LyricTypes;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.MusixMatch;

// Mobile identity still issues tokens: apic-appmobile.musixmatch.com + mac-ios-v2.0
// https://github.com/spicetify/spicetify-cli/pull/3790
// https://github.com/sydlexius/canticle/blob/v1.51.6/internal/musixmatch/token.go
// Desktop apic-desktop / web-desktop-app-v1.0 was retired in 2026 and now returns decoy payloads.
public static class MusixmatchAPI
{
    private static readonly HttpClient _client;
    private static readonly SemaphoreSlim _tokenLock = new(1, 1);
    private static string _userToken;
    private static DateTime _tokenExpiresUtc;
    private static DateTime _captchaUntilUtc;

    private const string BaseUrl = "https://apic-appmobile.musixmatch.com/ws/1.1/";
    private const string AppId = "mac-ios-v2.0";
    private const string UserAgent = "Musixmatch/2025120901 CFNetwork/3860.300.31 Darwin/25.2.0";
    private static readonly TimeSpan TokenTtl = TimeSpan.FromHours(6);
    private static readonly TimeSpan CaptchaCooldown = TimeSpan.FromMinutes(20);

    static MusixmatchAPI()
    {
        var handler = new HttpClientHandler { UseCookies = false };
        _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        _client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        _client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        _client.DefaultRequestHeaders.TryAddWithoutValidation("x-mxm-app-version", "10.1.1");
        _client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        _client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", $"x-mxm-token-guid={Guid.NewGuid()}");
        TryLoadCachedToken();
    }

    internal static bool IsCaptchaCoolingDown => DateTime.UtcNow < _captchaUntilUtc;

    internal static void ResetForTests()
    {
        _userToken = null;
        _tokenExpiresUtc = DateTime.MinValue;
        _captchaUntilUtc = DateTime.MinValue;
    }

    internal static bool IsDegenerateToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return true;
        if (token.StartsWith("UpgradeOnly", StringComparison.OrdinalIgnoreCase))
            return true;

        var first = token[0];
        for (var i = 1; i < token.Length; i++)
        {
            if (token[i] != first)
                return false;
        }

        return token.Length >= 16;
    }

    internal static bool IsCaptchaHint(string hint) =>
        string.Equals(hint, "captcha", StringComparison.OrdinalIgnoreCase);

    private static Task<string> EnsureUserTokenAsync(bool forceRefresh = false) =>
        EnsureUserTokenAsync(forceRefresh, CancellationToken.None);

    private static async Task<string> EnsureUserTokenAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        ThrowIfCoolingDown();

        if (!forceRefresh && HasFreshToken())
            return _userToken;

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            ThrowIfCoolingDown();

            if (!forceRefresh && HasFreshToken())
                return _userToken;

            using var doc = await FetchJsonAsync($"token.get?app_id={AppId}", appendUserToken: false, cancellationToken);
            var header = doc.RootElement.GetProperty("message").GetProperty("header");
            var statusCode = header.GetProperty("status_code").GetInt32();
            var hint = header.TryGetProperty("hint", out var hintProp) ? hintProp.GetString() : null;
            if (statusCode != (int)HttpStatusCode.OK)
            {
                if (statusCode == (int)HttpStatusCode.Unauthorized && IsCaptchaHint(hint))
                    BeginCaptchaCooldown();

                throw new Exception($"Musixmatch token.get failed with status {statusCode}" +
                                    (hint != null ? $" ({hint})" : string.Empty));
            }

            var body = doc.RootElement.GetProperty("message").GetProperty("body");
            var token = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("user_token", out var tokenProp)
                ? tokenProp.GetString()
                : null;

            if (IsDegenerateToken(token))
                throw new Exception("Musixmatch token.get returned an unusable user_token.");

            _userToken = token;
            _tokenExpiresUtc = DateTime.UtcNow.Add(TokenTtl);
            TrySaveCachedToken();
            return _userToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static bool HasFreshToken() =>
        !string.IsNullOrEmpty(_userToken) && DateTime.UtcNow < _tokenExpiresUtc;

    private static void ThrowIfCoolingDown()
    {
        if (IsCaptchaCoolingDown)
            throw new LyricsNotFoundException("Musixmatch is cooling down after a captcha challenge.");
    }

    private static void BeginCaptchaCooldown()
    {
        _captchaUntilUtc = DateTime.UtcNow.Add(CaptchaCooldown);
        _userToken = null;
        _tokenExpiresUtc = DateTime.MinValue;
        TryDeleteCachedToken();
    }

    private static Task<JsonDocument> FetchJsonAsync(string endpointQuery, bool appendUserToken) =>
        FetchJsonAsync(endpointQuery, appendUserToken, CancellationToken.None);

    private static async Task<JsonDocument> FetchJsonAsync(string endpointQuery, bool appendUserToken, CancellationToken cancellationToken)
    {
        var url = BaseUrl + endpointQuery;
        if (appendUserToken)
        {
            var token = await EnsureUserTokenAsync(false, cancellationToken);
            url += $"&usertoken={WebUtility.UrlEncode(token)}";
        }

        using var response = await _client.GetAsync(url, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload))
            throw new HttpRequestException($"Musixmatch returned HTTP {(int)response.StatusCode} with an empty body.");

        return JsonDocument.Parse(payload);
    }

    private static bool TryReadUnauthorizedHint(JsonDocument doc, out string hint)
    {
        hint = null;
        if (!doc.RootElement.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("header", out var header) ||
            !header.TryGetProperty("status_code", out var statusProp) ||
            statusProp.GetInt32() != (int)HttpStatusCode.Unauthorized)
        {
            return false;
        }

        if (header.TryGetProperty("hint", out var hintProp))
            hint = hintProp.GetString();
        return true;
    }

    private static Task<JsonDocument> MakeRequestAsync(string endpointQuery) =>
        MakeRequestAsync(endpointQuery, CancellationToken.None);

    private static async Task<JsonDocument> MakeRequestAsync(string endpointQuery, CancellationToken cancellationToken)
    {
        var doc = await FetchJsonAsync(endpointQuery, appendUserToken: true, cancellationToken);
        if (!TryReadUnauthorizedHint(doc, out var hint))
            return doc;

        if (IsCaptchaHint(hint))
        {
            doc.Dispose();
            BeginCaptchaCooldown();
            throw new LyricsNotFoundException("Musixmatch is cooling down after a captcha challenge.");
        }

        doc.Dispose();
        _userToken = null;
        _tokenExpiresUtc = DateTime.MinValue;
        await EnsureUserTokenAsync(true, cancellationToken);
        return await FetchJsonAsync(endpointQuery, appendUserToken: true, cancellationToken);
    }

    private static string _cacheDirectory;

    public static void SetCacheDirectory(string directory)
    {
        _cacheDirectory = directory;
    }

    private static string TokenCachePath()
    {
        var folder = !string.IsNullOrWhiteSpace(_cacheDirectory)
            ? _cacheDirectory
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lyrixound");
        return Path.Combine(folder, "musixmatch_token.json");
    }

    private static void TryLoadCachedToken()
    {
        try
        {
            var path = TokenCachePath();
            if (!File.Exists(path))
                return;

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var token = root.TryGetProperty("userToken", out var tokenProp) ? tokenProp.GetString() : null;
            var expires = root.TryGetProperty("expiresUtc", out var expProp) && expProp.TryGetDateTime(out var expiresUtc)
                ? expiresUtc
                : DateTime.MinValue;
            if (IsDegenerateToken(token) || DateTime.UtcNow >= expires)
                return;

            _userToken = token;
            _tokenExpiresUtc = expires.ToUniversalTime();
        }
        catch
        {
        }
    }

    private static void TrySaveCachedToken()
    {
        try
        {
            var path = TokenCachePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var json = JsonSerializer.Serialize(new { userToken = _userToken, expiresUtc = _tokenExpiresUtc });
            File.WriteAllText(path, json);
        }
        catch
        {
        }
    }

    private static void TryDeleteCachedToken()
    {
        try
        {
            var path = TokenCachePath();
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
        }
    }

    public static Task<JsonDocument> GetMacroSubtitlesAsync(string artist, string title) =>
        GetMacroSubtitlesAsync(artist, title, CancellationToken.None);

    public static async Task<JsonDocument> GetMacroSubtitlesAsync(string artist, string title, CancellationToken cancellationToken)
    {
        string url =
            $"macro.subtitles.get?format=json&namespace=lyrics_richsynched&subtitle_format=lrc&app_id={AppId}" +
            $"&q_artist={WebUtility.UrlEncode(artist)}&q_track={WebUtility.UrlEncode(title)}";
        return await MakeRequestAsync(url, cancellationToken);
    }

    public static Task<JsonDocument> SearchTracksAsync(string query, int page = 1) =>
        SearchTracksAsync(query, page, CancellationToken.None);

    public static async Task<JsonDocument> SearchTracksAsync(string query, int page, CancellationToken cancellationToken)
    {
        string url = $"track.search?app_id={AppId}&format=json&q={WebUtility.UrlEncode(query)}&f_has_lyrics=true&page_size=5&page={page}";
        return await MakeRequestAsync(url, cancellationToken);
    }

    public static async Task<JsonDocument> GetTrackLyricsAsync(
        string commontrackId = null,
        string trackIsrc = null,
        string trackId = null)
    {
        if (commontrackId == null && trackIsrc == null && trackId == null)
            throw new ArgumentException("Either commontrackId, trackId, or trackIsrc must be provided.");

        string param = commontrackId != null ? $"commontrack_id={commontrackId}"
            : trackId != null ? $"track_id={trackId}"
            : $"track_isrc={trackIsrc}";
        string url = $"track.lyrics.get?app_id={AppId}&format=json&{param}";
        return await MakeRequestAsync(url);
    }

    public static Task<JsonDocument> GetTrackLyricsAsync(string commontrackId, string trackIsrc, string trackId, CancellationToken cancellationToken) =>
        GetTrackLyricsAsync(commontrackId, trackIsrc, trackId);

    public static async Task<JsonDocument> GetTrackSubtitleAsync(
        string commontrackId = null,
        string trackId = null,
        string trackIsrc = null)
    {
        if (commontrackId == null && trackId == null && trackIsrc == null)
            throw new ArgumentException("Either commontrackId, trackId, or trackIsrc must be provided.");

        var url = new StringBuilder($"track.subtitle.get?app_id={AppId}&format=json&subtitle_format=lrc");
        if (!string.IsNullOrEmpty(commontrackId))
            url.Append($"&commontrack_id={commontrackId}");
        if (!string.IsNullOrEmpty(trackId))
            url.Append($"&track_id={trackId}");
        if (!string.IsNullOrEmpty(trackIsrc))
            url.Append($"&track_isrc={trackIsrc}");

        return await MakeRequestAsync(url.ToString());
    }

    public static Task<JsonDocument> GetTrackLyricsTranslationAsync(
        string selectedLanguage,
        string commontrackId = null,
        string trackId = null)
    {
        return GetTranslationAsync("track.lyrics.translation.get", selectedLanguage, commontrackId, trackId, subtitleFormatLrc: false);
    }

    public static Task<JsonDocument> GetTrackSubtitleTranslationAsync(
        string selectedLanguage,
        string commontrackId = null,
        string trackId = null)
    {
        return GetTranslationAsync("track.subtitle.translation.get", selectedLanguage, commontrackId, trackId, subtitleFormatLrc: true);
    }

    public static async Task<JsonDocument> GetTrackRichsyncAsync(string commontrackId)
    {
        var url = $"track.richsync.get?app_id={AppId}&format=json&commontrack_id={commontrackId}";
        return await MakeRequestAsync(url);
    }

    private static async Task<JsonDocument> GetTranslationAsync(
        string endpoint,
        string selectedLanguage,
        string commontrackId,
        string trackId,
        bool subtitleFormatLrc)
    {
        if (commontrackId == null && trackId == null)
            throw new ArgumentException("Either commontrackId or trackId must be provided.");

        var url = new StringBuilder($"{endpoint}?app_id={AppId}&format=json&selected_language={WebUtility.UrlEncode(selectedLanguage)}");
        if (subtitleFormatLrc)
            url.Append("&subtitle_format=lrc");
        if (!string.IsNullOrEmpty(commontrackId))
            url.Append($"&commontrack_id={commontrackId}");
        if (!string.IsNullOrEmpty(trackId))
            url.Append($"&track_id={trackId}");

        return await MakeRequestAsync(url.ToString());
    }
}
