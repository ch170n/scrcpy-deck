namespace ScrcpyDeck.Services;

/// <summary>
/// Thread-safe bounded circular log buffer (O(1) eviction) with optional coalesced UI flush scheduling
/// so high-rate stdout bursts do not spam WPF layout passes.
/// </summary>
public sealed class LogBufferService
{
    public const int DefaultMaxLines = 500;

    private readonly int _maxLines;
    private readonly object _sync = new();
    private readonly Queue<string> _lines;
    private readonly Action<Action>? _uiDispatcher;
    private readonly Action? _onFlush;
    private int _flushScheduled;

    public LogBufferService(
        int maxLines = DefaultMaxLines,
        Action<Action>? uiDispatcher = null,
        Action? onFlush = null)
    {
        _maxLines = Math.Max(1, maxLines);
        _lines = new Queue<string>(Math.Min(_maxLines, 64));
        _uiDispatcher = uiDispatcher;
        _onFlush = onFlush;
    }

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _lines.Count;
            }
        }
    }

    public void Append(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }

        lock (_sync)
        {
            _lines.Enqueue(line);
            while (_lines.Count > _maxLines)
            {
                _lines.Dequeue();
            }
        }

        ScheduleFlush();
    }

    public void Clear()
    {
        lock (_sync)
        {
            _lines.Clear();
        }
    }

    public IReadOnlyList<string> GetSnapshot(string? filter = null)
    {
        string cleanFilter = filter?.Trim() ?? string.Empty;

        lock (_sync)
        {
            if (string.IsNullOrEmpty(cleanFilter))
            {
                return [.. _lines];
            }

            var filtered = new List<string>(_lines.Count);
            foreach (string line in _lines)
            {
                if (line.Contains(cleanFilter, StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(line);
                }
            }
            return filtered;
        }
    }

    public string GetJoinedText(string? filter = null)
    {
        IReadOnlyList<string> snapshot = GetSnapshot(filter);
        return snapshot.Count == 0 ? string.Empty : string.Join(Environment.NewLine, snapshot);
    }

    private void ScheduleFlush()
    {
        if (_uiDispatcher is null || _onFlush is null)
        {
            return;
        }

        if (Interlocked.Exchange(ref _flushScheduled, 1) == 0)
        {
            _uiDispatcher(() =>
            {
                Interlocked.Exchange(ref _flushScheduled, 0);
                _onFlush();
            });
        }
    }
}
