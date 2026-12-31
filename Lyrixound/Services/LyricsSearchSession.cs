using System;
using System.Threading;
using System.Threading.Tasks;

namespace Lyrixound.Services;

internal sealed class LyricsSearchSession : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private Task _collectTask = Task.CompletedTask;
    private bool _disposed;

    public string CacheKey { get; }
    public CancellationToken Token => _cts.Token;

    public LyricsSearchSession(string cacheKey)
    {
        CacheKey = cacheKey;
    }

    public void Attach(Task collectTask)
    {
        _collectTask = collectTask ?? Task.CompletedTask;
    }

    public void Cancel()
    {
        try
        {
            if (!_cts.IsCancellationRequested)
                _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public async Task CancelAndWaitAsync()
    {
        Cancel();
        try
        {
            await _collectTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Cancel();
        _cts.Dispose();
    }
}
