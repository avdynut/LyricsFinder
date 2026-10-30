using LyricsFinder.Core.LyricTypes;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;

namespace LyricsProviders.MusixMatch;

public static class MusixmatchTranslationReader
{
    public static string TryReadSubtitleTranslationBody(JsonElement root) =>
        TryReadTranslatedText(root, "subtitle", "subtitle_translated", "subtitle_body");

    public static string TryReadLyricsTranslationBody(JsonElement root) =>
        TryReadTranslatedText(root, "lyrics", "lyrics_translated", "lyrics_body");

    public static IReadOnlyList<string> LinesFromSubtitle(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        if (LrcParser.IsLrcFormat(body))
            return LrcParser.Parse(body).Select(line => line.Text).ToArray();

        return LyricText.SplitLines(body);
    }

    public static IReadOnlyList<string> LinesFromLyrics(string body)
    {
        if (body == null)
            return null;

        return LyricText.SplitLines(body);
    }

    private static string TryReadTranslatedText(JsonElement root, string parentName, string translatedName, string textName)
    {
        if (!TryReadBody(root, out var body) ||
            !body.TryGetProperty(parentName, out var parent) ||
            parent.ValueKind != JsonValueKind.Object ||
            !parent.TryGetProperty(translatedName, out var translated) ||
            translated.ValueKind != JsonValueKind.Object ||
            !translated.TryGetProperty(textName, out var textElement) ||
            textElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var text = textElement.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static bool TryReadBody(JsonElement root, out JsonElement body)
    {
        body = default;
        if (!root.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("header", out var header) ||
            !header.TryGetProperty("status_code", out var statusProp) ||
            statusProp.GetInt32() != (int)HttpStatusCode.OK)
        {
            return false;
        }

        if (!message.TryGetProperty("body", out body) || body.ValueKind != JsonValueKind.Object)
            return false;

        return true;
    }
}
