using System;
using System.Threading;
using System.Threading.Tasks;

namespace Lyrixound.Core.Licensing;

/// <summary>
/// Serializes license refreshes so a slower, older check cannot overwrite a newer result.
/// </summary>
public sealed class LicenseRefreshGate
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _generation;

    public int CurrentGeneration => Volatile.Read(ref _generation);

    public async Task<T> RunAsync<T>(Func<int, Task<T>> refresh, CancellationToken cancellationToken = default)
    {
        var generation = Interlocked.Increment(ref _generation);
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await refresh(generation).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task RunAsync(Func<int, Task> refresh, CancellationToken cancellationToken = default) =>
        RunAsync(async generation =>
        {
            await refresh(generation).ConfigureAwait(false);
            return true;
        }, cancellationToken);

    public bool IsCurrent(int generation) => generation == CurrentGeneration;
}
