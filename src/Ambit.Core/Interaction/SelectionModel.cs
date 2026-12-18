namespace Ambit;

/// <summary>
/// Ordered multi-selection of region identifiers. The last entry is the primary selection.
/// </summary>
internal sealed class SelectionModel
{
    private readonly List<Guid> _ids = [];

    public IReadOnlyList<Guid> Ids => _ids;

    public Guid? Primary => _ids.Count > 0 ? _ids[^1] : null;

    public bool Contains(Guid id) => _ids.Contains(id);

    /// <summary>Selects an id; returns true if the selection or primary changed.</summary>
    public bool Select(Guid id, bool additive)
    {
        if (!additive)
        {
            if (_ids.Count == 1 && _ids[0] == id) return false;
            _ids.Clear();
            _ids.Add(id);
            return true;
        }

        if (_ids.Count > 0 && _ids[^1] == id) return false;
        _ids.Remove(id);
        _ids.Add(id);
        return true;
    }

    /// <summary>Adds an id as primary when it is missing, or moves it to the end when present.</summary>
    public void Add(Guid id)
    {
        _ids.Remove(id);
        _ids.Add(id);
    }

    public bool Remove(Guid id) => _ids.Remove(id);

    public void Toggle(Guid id)
    {
        if (!_ids.Remove(id)) _ids.Add(id);
    }

    public bool Clear()
    {
        if (_ids.Count == 0) return false;
        _ids.Clear();
        return true;
    }

    /// <summary>Removes ids that no longer satisfy <paramref name="exists"/>; returns true if any were removed.</summary>
    public bool Prune(Func<Guid, bool> exists) => _ids.RemoveAll(id => !exists(id)) > 0;
}
