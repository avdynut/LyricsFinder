using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.Tests;

[TestClass]
public class MultiTrackInfoCollectTests
{
    [TestMethod]
    public async Task CollectAllAsyncStopsWhenCanceled()
    {
        var first = new SlowProvider("First");
        var second = new SlowProvider("Second");
        var multi = new MultiTrackInfoProvider([first, second]);
        using var cts = new CancellationTokenSource();
        var seen = new List<string>();

        var collect = multi.CollectAllAsync(
            new TrackInfo { Artist = "A", Title = "B", PlayerId = "Spotify" },
            (provider, track) =>
            {
                seen.Add(provider.DisplayName);
                cts.Cancel();
                return Task.CompletedTask;
            },
            cts.Token,
            resolveYouTubeId: false);

        try
        {
            await collect;
            Assert.Fail("Expected cancellation");
        }
        catch (OperationCanceledException)
        {
        }
        CollectionAssert.AreEqual(new[] { "First" }, seen);
        Assert.IsFalse(second.WasCalled);
    }

    private sealed class SlowProvider : ITrackInfoProvider
    {
        public string DisplayName { get; }
        public bool WasCalled { get; private set; }

        public SlowProvider(string displayName)
        {
            DisplayName = displayName;
        }

        public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
            FindTrackAsync(trackInfo, CancellationToken.None);

        public Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
        {
            WasCalled = true;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new Track(trackInfo) { Lyrics = new UnsyncedLyric(DisplayName) });
        }
    }
}
