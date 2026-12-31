using System;
using System.Collections.Concurrent;

namespace LyricsProviders;

internal sealed class ProviderBackoff
{
    private readonly ConcurrentDictionary<string, DateTime> _untilUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeSpan _cooldown;

    public ProviderBackoff(TimeSpan cooldown)
    {
        _cooldown = cooldown;
    }

    public bool IsCoolingDown(string provider) =>
        !string.IsNullOrWhiteSpace(provider)
        && _untilUtc.TryGetValue(provider, out var until)
        && DateTime.UtcNow < until;

    public void RecordFailure(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
            return;

        _untilUtc[provider] = DateTime.UtcNow.Add(_cooldown);
    }

    public void RecordSuccess(string provider)
    {
        if (!string.IsNullOrWhiteSpace(provider))
            _untilUtc.TryRemove(provider, out _);
    }
}
