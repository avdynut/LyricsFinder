using LyricsFinder.Core.LyricTypes;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LyricsProviders;

internal static partial class LyricTextConverter
{
    [GeneratedRegex(@"<\d{1,3}:\d{2}(?:\.\d{1,3})?>", RegexOptions.CultureInvariant)]
    private static partial Regex WordTimestampRegex();

    [GeneratedRegex(@"\[(\d{1,2}):(\d{2})(?:\.(\d{1,3}))?\]", RegexOptions.CultureInvariant)]
    private static partial Regex LineTimestampRegex();

    [GeneratedRegex(@"\[[^\]]*\]", RegexOptions.CultureInvariant)]
    private static partial Regex CaptionAnnotationRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex CaptionWhitespaceRegex();

    public static string ToLineLrc(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return text;

        var trimmed = text.TrimStart();
        if (trimmed.StartsWith("<", StringComparison.Ordinal) && trimmed.IndexOf("<tt", StringComparison.OrdinalIgnoreCase) >= 0)
            return TtmlToLrc(text);

        return StripWordTimings(text);
    }

    public static string StripWordTimings(string lrcText)
    {
        if (string.IsNullOrEmpty(lrcText))
            return lrcText;

        var builder = new StringBuilder();
        foreach (var rawLine in lrcText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None))
        {
            var line = WordTimestampRegex().Replace(rawLine, string.Empty);
            line = Regex.Replace(line, @"[ \t]{2,}", " ").TrimEnd();
            builder.AppendLine(line);
        }

        return builder.ToString();
    }

    public static string TtmlToLrc(string ttml)
    {
        if (string.IsNullOrWhiteSpace(ttml))
            return null;

        XDocument doc;
        try
        {
            doc = XDocument.Parse(ttml, LoadOptions.PreserveWhitespace);
        }
        catch (Exception)
        {
            return null;
        }

        var lines = new List<string>();
        foreach (var p in doc.Descendants().Where(e => e.Name.LocalName == "p"))
        {
            var begin = (string)p.Attribute("begin") ?? (string)p.Attributes().FirstOrDefault(a => a.Name.LocalName == "begin");
            if (!TryParseTtmlTime(begin, out var timestamp))
                continue;

            var text = string.Concat(p.Nodes().Select(NodeText)).Trim();
            if (string.IsNullOrWhiteSpace(text))
                continue;

            lines.Add(LrcParser.FormatLine(timestamp, text));
        }

        return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    public static string CaptionJsonToLrc(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("events", out var events) || events.ValueKind != JsonValueKind.Array)
            return null;

        var lines = new List<string>();
        foreach (var ev in events.EnumerateArray())
        {
            if (!ev.TryGetProperty("tStartMs", out var startProp) || !startProp.TryGetInt32(out var startMs))
                continue;
            if (!ev.TryGetProperty("segs", out var segs) || segs.ValueKind != JsonValueKind.Array)
                continue;

            var text = new StringBuilder();
            foreach (var seg in segs.EnumerateArray())
            {
                if (seg.TryGetProperty("utf8", out var utf8) && utf8.ValueKind == JsonValueKind.String)
                    text.Append(utf8.GetString());
            }

            var line = CleanYouTubeCaptionLine(WebUtility.HtmlDecode(text.ToString()));
            if (line == null)
                continue;

            lines.Add(LrcParser.FormatLine(TimeSpan.FromMilliseconds(startMs), line));
        }

        return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    public static bool HasLineTimestamps(string text) =>
        !string.IsNullOrWhiteSpace(text) && (LrcParser.IsLrcFormat(text) || LineTimestampRegex().IsMatch(text));

    private static string NodeText(XNode node)
    {
        if (node is XText text)
            return text.Value;
        if (node is XElement element)
            return string.Concat(element.Nodes().Select(NodeText));
        return string.Empty;
    }

    private static bool TryParseTtmlTime(string value, out TimeSpan timestamp)
    {
        timestamp = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        value = value.Trim();
        if (value.EndsWith("s", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(value.Substring(0, value.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
        {
            timestamp = TimeSpan.FromSeconds(seconds);
            return true;
        }

        var parts = value.Split(':');
        if (parts.Length == 3 &&
            int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var hours) &&
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) &&
            double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
        {
            timestamp = new TimeSpan(0, hours, minutes, 0) + TimeSpan.FromSeconds(secs);
            return true;
        }

        if (parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out secs))
        {
            timestamp = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(secs);
            return true;
        }

        return false;
    }

    internal static string CleanYouTubeCaptionLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        var cleaned = CaptionAnnotationRegex().Replace(line.Replace('\n', ' '), " ");
        cleaned = CaptionWhitespaceRegex().Replace(cleaned, " ").Trim();
        if (cleaned.Length == 0)
            return null;

        var withoutMusic = cleaned.Replace("♪", string.Empty).Replace("♫", string.Empty).Trim();
        return withoutMusic.Length == 0 ? null : cleaned;
    }
}
