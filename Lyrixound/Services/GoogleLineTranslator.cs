using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public sealed class GoogleLineTranslator : ILineTranslator
{
    private const int MaxQueryLength = 1500;
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    private static readonly HttpClient Client = CreateClient();
    private readonly ConcurrentDictionary<string, string> _cache = new();
    private static DateTimeOffset _gtxUnavailableUntil;

    public async Task<IReadOnlyList<string>> TranslateAsync(
        IReadOnlyList<string> lines,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        lines ??= Array.Empty<string>();
        var language = NormalizeLanguage(targetLanguage);
        var results = new string[lines.Count];
        var pending = new List<int>();

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (_cache.TryGetValue(CacheKey(language, line), out var cached))
            {
                results[i] = cached;
                continue;
            }

            pending.Add(i);
        }

        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts && pending.Count > 0; attempt++)
        {
            try
            {
                await TranslatePendingAsync(lines, pending, results, language, cancellationToken).ConfigureAwait(false);
                break;
            }
            catch (TranslationRateLimitException ex) when (attempt < maxAttempts)
            {
                Logger.Debug("Lyric translation rate limited, retrying in {0:0}s", ex.RetryAfter.TotalSeconds);
                await Task.Delay(ex.RetryAfter, cancellationToken).ConfigureAwait(false);
                CollectPending(lines, language, results, pending);
            }
            catch (TranslationRateLimitException)
            {
                break;
            }
        }

        return results;
    }

    private async Task TranslatePendingAsync(
        IReadOnlyList<string> lines,
        List<int> pending,
        string[] results,
        string language,
        CancellationToken cancellationToken)
    {
        var batch = new List<int>();
        var batchLength = 0;
        foreach (var index in pending)
        {
            var length = (lines[index]?.Length ?? 0) + 1;
            if (batch.Count > 0 && batchLength + length > MaxQueryLength)
            {
                await TranslateBatchAsync(lines, batch, results, language, cancellationToken).ConfigureAwait(false);
                batch.Clear();
                batchLength = 0;
            }

            batch.Add(index);
            batchLength += length;
        }

        if (batch.Count > 0)
            await TranslateBatchAsync(lines, batch, results, language, cancellationToken).ConfigureAwait(false);
    }

    private void CollectPending(IReadOnlyList<string> lines, string language, string[] results, List<int> pending)
    {
        pending.Clear();
        for (var i = 0; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]) || !string.IsNullOrWhiteSpace(results[i]))
                continue;

            if (_cache.TryGetValue(CacheKey(language, lines[i]), out var cached))
            {
                results[i] = cached;
                continue;
            }

            pending.Add(i);
        }
    }

    private async Task TranslateBatchAsync(
        IReadOnlyList<string> lines,
        List<int> indexes,
        string[] results,
        string language,
        CancellationToken cancellationToken)
    {
        var joined = string.Join("\n", indexes.ConvertAll(index => lines[index]));
        var translated = await TranslateTextAsync(joined, language, cancellationToken).ConfigureAwait(false);
        var parts = translated == null ? null : LyricText.SplitLines(translated);
        if (parts != null && parts.Length == indexes.Count)
        {
            for (var i = 0; i < indexes.Count; i++)
                Store(results, lines[indexes[i]], indexes[i], parts[i], language);

            return;
        }

        if (indexes.Count == 1)
        {
            if (translated != null)
                Store(results, lines[indexes[0]], indexes[0], translated, language);

            return;
        }

        Logger.Debug("Batch translation did not match {0} lines, translating one by one", indexes.Count);
        foreach (var index in indexes)
        {
            var one = await TranslateTextAsync(lines[index], language, cancellationToken).ConfigureAwait(false);
            Store(results, lines[index], index, one, language);
        }
    }

    private void Store(string[] results, string source, int index, string translated, string language)
    {
        if (string.IsNullOrWhiteSpace(translated))
            return;

        var value = translated.Trim();
        results[index] = value;
        if (!string.IsNullOrWhiteSpace(source))
            _cache[CacheKey(language, source)] = value;
    }

    private static async Task<string> TranslateTextAsync(string text, string language, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            if (DateTimeOffset.UtcNow < _gtxUnavailableUntil)
                return await TranslateChromeAsync(text, language, cancellationToken).ConfigureAwait(false);

            try
            {
                return await TranslateGtxAsync(text, language, cancellationToken).ConfigureAwait(false);
            }
            catch (TranslationRateLimitException ex)
            {
                MarkGtxLimited(ex.RetryAfter);
                Logger.Debug("Google translate gtx rate limited, using chrome client");
                return await TranslateChromeAsync(text, language, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TranslationRateLimitException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Line translation failed");
            return null;
        }
    }

    private static Task<string> TranslateGtxAsync(string text, string language, CancellationToken cancellationToken)
    {
        var url =
            "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&dt=t" +
            $"&tl={Uri.EscapeDataString(language)}&q={Uri.EscapeDataString(text)}";
        return GetTranslationAsync(url, cancellationToken);
    }

    private static Task<string> TranslateChromeAsync(string text, string language, CancellationToken cancellationToken)
    {
        var url =
            "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=auto" +
            $"&tl={Uri.EscapeDataString(language)}&q={Uri.EscapeDataString(text)}";
        return GetTranslationAsync(url, cancellationToken);
    }

    private static async Task<string> GetTranslationAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await Client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new TranslationRateLimitException(GetRetryAfter(response));

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ReadTranslatedText(json);
    }

    private static void MarkGtxLimited(TimeSpan retryAfter)
    {
        var until = DateTimeOffset.UtcNow + retryAfter;
        if (until > _gtxUnavailableUntil)
            _gtxUnavailableUntil = until;
    }

    private static TimeSpan GetRetryAfter(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        TimeSpan? wait = null;
        if (retryAfter?.Delta is TimeSpan delta && delta > TimeSpan.Zero)
            wait = delta;
        else if (retryAfter?.Date is DateTimeOffset date)
        {
            var until = date - DateTimeOffset.UtcNow;
            if (until > TimeSpan.Zero)
                wait = until;
        }

        wait ??= TimeSpan.FromSeconds(15);
        if (wait < TimeSpan.FromSeconds(5))
            return TimeSpan.FromSeconds(5);
        if (wait > TimeSpan.FromSeconds(60))
            return TimeSpan.FromSeconds(60);

        return wait.Value;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
        return client;
    }

    private static string ReadTranslatedText(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
            return null;

        var sentences = doc.RootElement[0];
        if (sentences.ValueKind != JsonValueKind.Array || sentences.GetArrayLength() == 0)
            return null;

        // dict-chrome-ex returns ["translation", "detected-language"] instead of sentence pairs.
        if (sentences[0].ValueKind == JsonValueKind.String)
            return sentences[0].GetString();

        var builder = new StringBuilder();
        foreach (var sentence in sentences.EnumerateArray())
        {
            if (sentence.ValueKind == JsonValueKind.Array &&
                sentence.GetArrayLength() > 0 &&
                sentence[0].ValueKind == JsonValueKind.String)
            {
                builder.Append(sentence[0].GetString());
            }
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    private static string CacheKey(string language, string line) => language + "\u001f" + line;

    private static string NormalizeLanguage(string language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return "en";

        var trimmed = language.Trim().ToLowerInvariant();
        foreach (var ch in trimmed)
        {
            if (ch is (< 'a' or > 'z') and not '-')
                return "en";
        }

        return trimmed;
    }
}

internal sealed class TranslationRateLimitException : Exception
{
    public TranslationRateLimitException(TimeSpan retryAfter)
    {
        RetryAfter = retryAfter;
    }

    public TimeSpan RetryAfter { get; }
}
