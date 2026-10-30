using LyricsFinder.Core.LyricTypes;
using LyricsProviders.MusixMatch;
using NLog;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Lyrixound.Services;

public interface ILyricTranslationService
{
    Task<IReadOnlyList<string>> TranslateAsync(
        string musixmatchCommonTrackId,
        string musixmatchTrackId,
        bool synced,
        IReadOnlyList<string> displayedLines,
        string targetLanguage,
        CancellationToken cancellationToken = default);
}

    public sealed class LyricTranslationService : ILyricTranslationService
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly LyricTranslationCoordinator _coordinator;
        private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _providerCache = new();

    public LyricTranslationService(ILineTranslator translator)
    {
        _coordinator = new LyricTranslationCoordinator(translator);
    }

    public async Task<IReadOnlyList<string>> TranslateAsync(
        string musixmatchCommonTrackId,
        string musixmatchTrackId,
        bool synced,
        IReadOnlyList<string> displayedLines,
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var providerLines = await GetProviderLinesAsync(
            musixmatchCommonTrackId,
            musixmatchTrackId,
            synced,
            targetLanguage,
            cancellationToken).ConfigureAwait(false);

        return await _coordinator.TranslateAsync(displayedLines, providerLines, targetLanguage, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<string>> GetProviderLinesAsync(
        string commonTrackId,
        string trackId,
        bool synced,
        string language,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(commonTrackId) && string.IsNullOrEmpty(trackId))
            return null;

        cancellationToken.ThrowIfCancellationRequested();
        var key = $"{commonTrackId}|{trackId}|{synced}|{language}";
        if (_providerCache.TryGetValue(key, out var cached))
            return cached.Count == 0 ? null : cached;

            var lines = await MusixmatchLyricTranslation.TryGetLineTranslationsAsync(
                commonTrackId,
                trackId,
                synced,
                language).ConfigureAwait(false);

            if (lines == null)
                Logger.Debug("Musixmatch has no line translation for {0}", language);

            _providerCache[key] = lines ?? [];
            return lines;
    }
}
