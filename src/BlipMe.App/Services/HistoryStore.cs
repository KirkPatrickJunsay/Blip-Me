using System.Collections.ObjectModel;
using System.Text.Json;
using BlipMe.Shared;
using Microsoft.Maui.Storage;

namespace BlipMe.App.Services;

/// <summary>
/// In-memory ring buffer of recent events (newest first), persisted to Preferences so the
/// History tab survives app restarts. Bounded to <see cref="MaxItems"/>.
/// </summary>
public interface IHistoryStore
{
    ReadOnlyObservableCollection<StatusEvent> Items { get; }
    void Add(StatusEvent ev);
}

public sealed class HistoryStore : IHistoryStore
{
    private const int MaxItems = 50;
    private const string Key = "history_json";

    private readonly ObservableCollection<StatusEvent> _items = new();
    public ReadOnlyObservableCollection<StatusEvent> Items { get; }

    public HistoryStore()
    {
        Items = new ReadOnlyObservableCollection<StatusEvent>(_items);
        foreach (var ev in Load())
            _items.Add(ev);
    }

    public void Add(StatusEvent ev)
    {
        // Mutate on the UI thread so bound collection views stay consistent.
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _items.Insert(0, ev);
            while (_items.Count > MaxItems)
                _items.RemoveAt(_items.Count - 1);
            Persist();
        });
    }

    private void Persist()
    {
        try { Preferences.Set(Key, JsonSerializer.Serialize(_items)); }
        catch { /* best-effort persistence */ }
    }

    private static List<StatusEvent> Load()
    {
        var json = Preferences.Get(Key, string.Empty);
        if (string.IsNullOrEmpty(json)) return new List<StatusEvent>();
        try { return JsonSerializer.Deserialize<List<StatusEvent>>(json) ?? new List<StatusEvent>(); }
        catch { return new List<StatusEvent>(); }
    }
}
