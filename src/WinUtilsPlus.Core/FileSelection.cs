using System.Collections.ObjectModel;

namespace WinUtilsPlus.Core;

/// <summary>The files someone has chosen to work on. Removing one only takes it off this list.</summary>
public sealed class FileSelection
{
    private readonly ObservableCollection<SelectedFile> _items = [];

    public FileSelection()
    {
        Items = new ReadOnlyObservableCollection<SelectedFile>(_items);
    }

    public ReadOnlyObservableCollection<SelectedFile> Items { get; }

    public long TotalSize => _items.Sum(file => file.Size ?? 0);

    /// <summary>Adds to the end of the list and skips files that are already in it.</summary>
    public void Add(IEnumerable<SelectedFile> files)
    {
        HashSet<string> known = new(_items.Select(file => file.FullPath), StringComparer.OrdinalIgnoreCase);
        foreach (SelectedFile file in files)
        {
            if (known.Add(file.FullPath))
            {
                _items.Add(file);
            }
        }
    }

    public void Remove(SelectedFile file)
    {
        _items.Remove(file);
    }

    public void Clear()
    {
        _items.Clear();
    }
}
