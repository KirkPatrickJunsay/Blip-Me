using System.Collections.ObjectModel;
using System.Collections.Specialized;
using BlipMe.App.Services;
using BlipMe.Shared;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BlipMe.App.ViewModels;

/// <summary>A day's worth of events, shown as a section in the History list.</summary>
public sealed class HistoryGroup : List<StatusEvent>
{
    public string Title { get; }
    public HistoryGroup(string title, IEnumerable<StatusEvent> items) : base(items) => Title = title;
}

public partial class HistoryViewModel : ObservableObject
{
    private readonly IHistoryStore _history;

    [ObservableProperty] private ObservableCollection<HistoryGroup> _groups = new();
    [ObservableProperty] private string _summary = "No activity today";
    [ObservableProperty] private bool _hasEvents;

    public HistoryViewModel(IHistoryStore history)
    {
        _history = history;
        ((INotifyCollectionChanged)history.Items).CollectionChanged +=
            (_, _) => MainThread.BeginInvokeOnMainThread(Rebuild);
        Rebuild();
    }

    public void Rebuild()
    {
        var items = _history.Items.ToList();
        HasEvents = items.Count > 0;

        var groups = items
            .GroupBy(e => e.TimestampUtc.ToLocalTime().Date)
            .OrderByDescending(g => g.Key)
            .Select(g => new HistoryGroup(DayTitle(g.Key), g.OrderByDescending(e => e.TimestampUtc)));
        Groups = new ObservableCollection<HistoryGroup>(groups);

        var today = DateTime.Today;
        var todays = items.Where(e => e.TimestampUtc.ToLocalTime().Date == today).ToList();
        int done = todays.Count(e => e.State == ClaudeState.Done);
        int needed = todays.Count(e => e.State == ClaudeState.Waiting);
        Summary = todays.Count == 0
            ? "No activity today"
            : $"Today · {done} done · {needed} needed you · {todays.Count} updates";
    }

    private static string DayTitle(DateTime date)
    {
        var today = DateTime.Today;
        if (date == today) return "Today";
        if (date == today.AddDays(-1)) return "Yesterday";
        return date.ToString("dddd, MMM d");
    }
}
