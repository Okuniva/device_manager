using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace EmulatorManager.Utils;

/// <summary>
/// ObservableCollection that supports batch Add via AddRange (fires a single Reset notification).
/// </summary>
public class RangeObservableCollection<T> : ObservableCollection<T>
{
    public void AddRange(IList<T> items)
    {
        if (items.Count == 0) return;

        foreach (var item in items)
            Items.Add(item);

        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    public void ReplaceAll(IList<T> items)
    {
        Items.Clear();

        foreach (var item in items)
            Items.Add(item);

        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
