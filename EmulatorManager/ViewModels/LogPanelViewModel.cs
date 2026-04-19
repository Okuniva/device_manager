using System.Collections.Concurrent;
using System.Text;
using EmulatorManager.Services;
using Microsoft.Maui.ApplicationModel;

namespace EmulatorManager.ViewModels;

/// <summary>
/// Manages multi-source filtering for the log panel.
/// Subscribes to LogStore events for real-time updates.
/// Buffers incoming entries and flushes to the UI in batches (every 50ms)
/// to avoid per-line UI thread dispatches that cause jank on large adb output.
/// Maintains a StringBuilder buffer so the view receives a single string on each update
/// instead of re-joining the entire collection.
/// </summary>
public class LogPanelViewModel : IDisposable
{
    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(50);

    private readonly IUiDispatcher _dispatcher;
    private readonly HashSet<string> _activeFilters = new();
    private readonly List<(string Source, string Message)> _orderedEntries = new();
    private readonly ConcurrentQueue<(string Source, string Message)> _pending = new();
    private readonly Timer _flushTimer;
    private readonly StringBuilder _logBuffer = new();

    private string _logText = string.Empty;
    public string LogText => _logText;
    public event Action? LogTextChanged;

    public IReadOnlySet<string> ActiveFilters => _activeFilters;

    public bool IsAllActive => _activeFilters.Count == 0;

    /// <summary>
    /// True only when the source is explicitly selected (not in "show-all" mode).
    /// Used by the chip bar so individual chips don't all light up in All-mode.
    /// </summary>
    public bool IsSourceExplicitlyActive(string source) => _activeFilters.Contains(source);

    public static string GetDisplayName(string source) =>
        source == LogSources.Global ? "Global ADB" : LogStore.Instance.GetDisplayName(source);

    public LogPanelViewModel(IUiDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        LogStore.Instance.EntryAdded += OnEntryAdded;
        LogStore.Instance.EntriesAdded += OnEntriesAdded;
        LogStore.Instance.SourceAdded += OnSourceAdded;
        LogStore.Instance.Cleared += OnCleared;

        _flushTimer = new Timer(_ => FlushPending(), null, FlushInterval, FlushInterval);

        RebuildAll();
    }

    private void OnEntryAdded(string source, string message)
    {
        if (_disposed || string.IsNullOrEmpty(source)) return;
        _pending.Enqueue((source, message));
    }

    private void OnEntriesAdded(string source, IReadOnlyList<string> messages)
    {
        if (_disposed || string.IsNullOrEmpty(source)) return;
        foreach (var m in messages)
            _pending.Enqueue((source, m));
    }

    private void FlushPending()
    {
        if (_disposed || _pending.IsEmpty) return;
        _dispatcher.Run(ApplyPendingToModel);
    }

    private void ApplyPendingToModel()
    {
        if (_disposed || _pending.IsEmpty) return;

        bool showAll = _activeFilters.Count == 0;
        bool changed = false;
        while (_pending.TryDequeue(out var entry))
        {
            _orderedEntries.Add(entry);
            if (showAll || _activeFilters.Contains(entry.Source))
            {
                if (_logBuffer.Length > 0) _logBuffer.Append('\n');
                _logBuffer.Append(entry.Message);
                changed = true;
            }
        }

        if (changed)
            PublishLogText();
    }

    private void OnSourceAdded(string source)
    {
        // The LogPanel view subscribes to SourceAdded independently for chip creation.
    }

    private void OnCleared()
    {
        if (_disposed) return;
        void Apply()
        {
            while (_pending.TryDequeue(out _)) { }
            _orderedEntries.Clear();
            _logBuffer.Clear();
            PublishLogText();
        }

        if (MainThread.IsMainThread)
            Apply();
        else
            _dispatcher.Run(Apply);
    }

    public void ToggleSource(string source)
    {
        if (_activeFilters.Contains(source))
            _activeFilters.Remove(source);
        else
            _activeFilters.Add(source);

        RebuildAll();
    }

    public void ClearActiveFilters()
    {
        _activeFilters.Clear();
        RebuildAll();
    }

    private void RebuildAll()
    {
        void Apply()
        {
            if (_disposed) return;
            while (_pending.TryDequeue(out var entry))
                _orderedEntries.Add(entry);

            bool showAll = _activeFilters.Count == 0;
            _logBuffer.Clear();
            foreach (var e in _orderedEntries)
            {
                if (!showAll && !_activeFilters.Contains(e.Source)) continue;
                if (_logBuffer.Length > 0) _logBuffer.Append('\n');
                _logBuffer.Append(e.Message);
            }

            PublishLogText();
        }

        if (MainThread.IsMainThread)
            Apply();
        else
            _dispatcher.Run(Apply);
    }

    private void PublishLogText()
    {
        _logText = _logBuffer.ToString();
        LogTextChanged?.Invoke();
    }

    private bool _disposed;

    public void Dispose()
    {
        _disposed = true;
        _flushTimer.Dispose();
        LogStore.Instance.EntryAdded -= OnEntryAdded;
        LogStore.Instance.EntriesAdded -= OnEntriesAdded;
        LogStore.Instance.SourceAdded -= OnSourceAdded;
        LogStore.Instance.Cleared -= OnCleared;
    }
}
