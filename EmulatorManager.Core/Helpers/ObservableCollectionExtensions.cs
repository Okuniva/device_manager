using System.Collections.ObjectModel;

namespace EmulatorManager.Core.Helpers;

public static class ObservableCollectionExtensions
{
    /// <summary>
    /// Replaces collection contents only if the new items differ.
    /// Returns true if the collection was updated.
    /// </summary>
    public static bool ReplaceIfChanged<T>(
        this ObservableCollection<T> collection,
        IReadOnlyList<T> newItems,
        Func<T, T, bool> equals)
    {
        if (collection.Count == newItems.Count)
        {
            var same = true;
            for (var i = 0; i < newItems.Count; i++)
            {
                if (!equals(collection[i], newItems[i]))
                {
                    same = false;
                    break;
                }
            }

            if (same) return false;
        }

        collection.Clear();
        foreach (var item in newItems)
            collection.Add(item);
        return true;
    }
}
