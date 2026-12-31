using System;
using System.Collections.Generic;
using System.Linq;

namespace Lyrixound.Core.Lyrics;

public sealed class LyricsSourceResult
{
    public string Provider { get; init; }
    public string Text { get; init; }
    public bool IsSynced { get; init; }
    public bool IsInstrumental { get; init; }
    public bool IsCaptions { get; init; }
    public int LineCount { get; init; }
    public Uri Source { get; init; }
    public string MusixmatchCommonTrackId { get; init; }
    public string MusixmatchTrackId { get; init; }
    public string Title { get; init; }
    public string Artist { get; init; }
}

public sealed class LyricsSourceNavigator
{
    private readonly List<LyricsSourceResult> _results = new();
    private int _index = -1;
    private bool _userPicked;

    public IReadOnlyList<LyricsSourceResult> Results => _results;
    public int Count => _results.Count;
    public int Index => _index;
    public bool UserPicked => _userPicked;
    public bool CanMove => _results.Count > 1;
    public LyricsSourceResult Current => _index >= 0 && _index < _results.Count ? _results[_index] : null;

    public void Reset()
    {
        _results.Clear();
        _index = -1;
        _userPicked = false;
    }

    public bool Add(LyricsSourceResult result)
    {
        if (result == null || string.IsNullOrWhiteSpace(result.Provider) || string.IsNullOrWhiteSpace(result.Text))
            return false;

        if (_results.Any(existing => string.Equals(existing.Provider, result.Provider, StringComparison.OrdinalIgnoreCase)))
            return false;

        _results.Add(result);
        if (!_userPicked)
            _index = IndexOfAutomaticChoice();
        else if (_index < 0)
            _index = 0;

        return true;
    }

    public bool Move(int delta)
    {
        if (_results.Count == 0)
            return false;

        var next = _index < 0 ? 0 : (_index + delta) % _results.Count;
        if (next < 0)
            next += _results.Count;

        return Select(next);
    }

    public bool Select(int index)
    {
        if (index < 0 || index >= _results.Count)
            return false;

        _index = index;
        _userPicked = true;
        return true;
    }

    public bool RestoreProvider(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
            return false;

        var index = _results.FindIndex(result => string.Equals(result.Provider, provider, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && Select(index);
    }

    public string FormatTooltip(string syncedWord, string plainWord, string instrumentalWord)
    {
        if (Current == null)
            return string.Empty;

        var kind = Current.IsInstrumental ? instrumentalWord : Current.IsSynced ? syncedWord : plainWord;
        return $"{Current.Provider} ({_index + 1}/{_results.Count}) · {kind}";
    }

    private int IndexOfAutomaticChoice()
    {
        var synced = _results.FindIndex(result => result.IsSynced && !result.IsCaptions);
        if (synced >= 0)
            return synced;

        var lyrics = _results.FindIndex(result => !result.IsInstrumental && !result.IsCaptions);
        if (lyrics >= 0)
            return lyrics;

        var captions = _results.FindIndex(result => result.IsCaptions);
        if (captions >= 0)
            return captions;

        return 0;
    }
}
