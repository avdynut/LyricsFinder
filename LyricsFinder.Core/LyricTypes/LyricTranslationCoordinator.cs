using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsFinder.Core.LyricTypes;

public sealed class LyricTranslationCoordinator
{
    private readonly ILineTranslator _translator;

    public LyricTranslationCoordinator(ILineTranslator translator)
    {
        _translator = translator ?? throw new ArgumentNullException(nameof(translator));
    }

    public async Task<IReadOnlyList<string>> TranslateAsync(
        IReadOnlyList<string> displayedLines,
        IReadOnlyList<string> providerLines,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        displayedLines ??= Array.Empty<string>();
        var result = new string[displayedLines.Count];
        var zipped = LyricTranslationAligner.TryZip(displayedLines, providerLines);

        var pendingIndexes = new List<int>();
        var pendingText = new List<string>();
        for (var i = 0; i < displayedLines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(displayedLines[i]))
                continue;

            if (zipped != null && !string.IsNullOrWhiteSpace(zipped[i]))
            {
                result[i] = SameAsOriginal(displayedLines[i], zipped[i]) ? null : zipped[i];
                continue;
            }

            pendingIndexes.Add(i);
            pendingText.Add(displayedLines[i]);
        }

        if (pendingText.Count == 0)
            return result;

        var machine = await _translator.TranslateAsync(pendingText, targetLanguage, cancellationToken).ConfigureAwait(false);
        var count = Math.Min(pendingIndexes.Count, machine?.Count ?? 0);
        for (var j = 0; j < count; j++)
        {
            var text = machine[j];
            if (string.IsNullOrWhiteSpace(text) || SameAsOriginal(pendingText[j], text))
                continue;

            result[pendingIndexes[j]] = text.Trim();
        }

        return result;
    }

    private static bool SameAsOriginal(string original, string translated) =>
        string.Equals(original.Trim(), translated.Trim(), StringComparison.OrdinalIgnoreCase);
}
