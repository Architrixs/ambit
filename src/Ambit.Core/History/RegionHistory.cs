using System.Text.Json;

namespace Ambit;

/// <summary>
/// Optional undo/redo for a <see cref="RegionEditController"/>. It snapshots the whole region list (as <see cref="RegionDto"/>s)
/// after every change the controller reports, and restores a snapshot on <see cref="Undo"/> / <see cref="Redo"/>.
/// Assign it to <see cref="RegionEditController.History"/> to make Ctrl+Z and Ctrl+Y work.
/// </summary>
/// <remarks>
/// Added, Removed and Modified changes each become one step. A <see cref="RegionsChangeKind.Reset"/> that the history did not
/// cause itself (the host called <see cref="RegionEditController.SetRegions"/>) starts over: both stacks are cleared and the new
/// regions become the baseline. Two snapshots that serialize to the same JSON are treated as equal, so no-op events add no step.
/// <para>
/// A step costs time and memory roughly in proportion to what changed. Each region's serialized form is cached against the
/// region instance and its <see cref="IRegion.Revision"/>, so only regions whose revision moved, regions that are new
/// instances, and regions named in the reported <see cref="RegionsChangedEventArgs.RegionIds"/> are serialized again; every
/// other region reuses the DTO and JSON of the previous step.
/// </para>
/// <para>
/// The ids in the event matter for state that changes without bumping <see cref="IRegion.Revision"/>, such as an
/// <see cref="IToggleDecoration"/> flipped by a click (the controller reports it as <see cref="RegionsChangeKind.Modified"/>).
/// If you mutate a region from outside the controller without bumping its revision, report it the same way, or call
/// <see cref="Clear"/>; a host <see cref="RegionEditController.SetRegions"/> always re-serializes everything.
/// </para>
/// </remarks>
public sealed class RegionHistory : IDisposable
{
    private readonly RegionEditController _controller;
    private readonly IRegionTypeRegistry _registry;
    private readonly List<Snapshot> _undo = [];
    private readonly Stack<Snapshot> _redo = new();
    // Ids the controller reported since the last capture; they are serialized again even if their revision did not move.
    private readonly HashSet<Guid> _dirty = [];
    // The serialized form of each region in the current snapshot, keyed by instance (never by id: undo restores new
    // instances with the same ids and a fresh revision counter).
    private Dictionary<IEditableRegion, CacheEntry> _cache = new(ReferenceEqualityComparer.Instance);
    private Snapshot _current;
    private bool _restoring;
    private bool _disposed;
    private int _batchDepth;
    private bool _batchDirty;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegionHistory"/> class and takes the baseline snapshot.
    /// </summary>
    /// <param name="controller">The controller to watch.</param>
    /// <param name="registry">The registry used to turn regions into DTOs and back.</param>
    /// <param name="capacity">The most undo steps to keep; the oldest is dropped first.</param>
    public RegionHistory(RegionEditController controller, IRegionTypeRegistry registry, int capacity = 100)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _controller = controller;
        _registry = registry;
        Capacity = capacity;
        _current = Capture(useCache: false);
        _controller.RegionsChanged += OnRegionsChanged;
    }

    /// <summary>
    /// Raised when <see cref="CanUndo"/> or <see cref="CanRedo"/> may have changed.
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Gets the most undo steps kept.
    /// </summary>
    public int Capacity { get; }

    /// <summary>
    /// Gets a value indicating whether there is something to undo.
    /// </summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>
    /// Gets a value indicating whether there is something to redo.
    /// </summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>
    /// Goes back one step.
    /// </summary>
    /// <returns><see langword="true"/> if the regions were restored; <see langword="false"/> if there was nothing to undo or a drag is in progress.</returns>
    public bool Undo()
    {
        if (_disposed || _undo.Count == 0 || !CanRestore()) return false;

        var target = _undo[^1];
        Restore(target);
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Push(_current);
        _current = target;
        OnChanged();
        return true;
    }

    /// <summary>
    /// Goes forward one step.
    /// </summary>
    /// <returns><see langword="true"/> if the regions were restored; <see langword="false"/> if there was nothing to redo or a drag is in progress.</returns>
    public bool Redo()
    {
        if (_disposed || _redo.Count == 0 || !CanRestore()) return false;

        var target = _redo.Peek();
        Restore(target);
        _redo.Pop();
        _undo.Add(_current);
        _current = target;
        OnChanged();
        return true;
    }

    /// <summary>
    /// Forgets all history and takes the current regions as the new baseline.
    /// </summary>
    public void Clear()
    {
        if (_disposed) return;
        Rebase();
    }

    /// <summary>
    /// Stops listening to the controller. If this instance is the controller's <see cref="RegionEditController.History"/>, it is unset.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _controller.RegionsChanged -= OnRegionsChanged;
        if (ReferenceEquals(_controller.History, this)) _controller.History = null;
    }

    // The controller groups the several events of one user action (delete + detached arrows, text + arrow follow) into one step.
    internal void BeginBatch() => _batchDepth++;

    internal void EndBatch()
    {
        if (--_batchDepth > 0 || !_batchDirty) return;
        _batchDirty = false;
        Record();
    }

    private bool CanRestore() =>
        _controller.State is RegionEditState.Idle or RegionEditState.Hover;

    private void OnRegionsChanged(object? sender, RegionsChangedEventArgs e)
    {
        if (_restoring) return;

        if (e.Kind == RegionsChangeKind.Reset)
        {
            Rebase();
            return;
        }

        foreach (var id in e.RegionIds) _dirty.Add(id);

        if (_batchDepth > 0)
        {
            _batchDirty = true;
            return;
        }

        Record();
    }

    private void Rebase()
    {
        _undo.Clear();
        _redo.Clear();
        _current = Capture(useCache: false);
        OnChanged();
    }

    private void Record()
    {
        var next = Capture(useCache: true);
        if (next.SameAs(_current)) return;

        _undo.Add(_current);
        if (_undo.Count > Capacity) _undo.RemoveAt(0);
        _redo.Clear();
        _current = next;
        OnChanged();
    }

    private void Restore(Snapshot snapshot)
    {
        // Build everything first so a missing factory throws before the controller is touched.
        var regions = new List<IEditableRegion>(snapshot.Dtos.Length);
        foreach (var dto in snapshot.Dtos) regions.Add(_registry.CreateRegion(dto));

        // Seed the cache so the first edit after an undo or redo doesn't re-serialize everything. Revisions are read before
        // SetRegions, so a region the controller changes while loading (an arrow snapping, a note re-measuring) misses.
        var cache = new Dictionary<IEditableRegion, CacheEntry>(regions.Count, ReferenceEqualityComparer.Instance);
        for (var i = 0; i < regions.Count; i++)
        {
            cache.TryAdd(regions[i], new CacheEntry(regions[i].Revision, snapshot.Dtos[i], snapshot.Keys[i]));
        }

        _restoring = true;
        try
        {
            _controller.SetRegions(regions);
        }
        finally
        {
            _restoring = false;
        }

        _cache = cache;
        _dirty.Clear();
    }

    private Snapshot Capture(bool useCache)
    {
        var regions = _controller.Regions;
        var dtos = new RegionDto[regions.Count];
        var keys = new string[regions.Count];
        var cache = new Dictionary<IEditableRegion, CacheEntry>(regions.Count, ReferenceEqualityComparer.Instance);
        for (var i = 0; i < regions.Count; i++)
        {
            var region = regions[i];
            var revision = region.Revision;
            CacheEntry entry;
            if (useCache && _cache.TryGetValue(region, out var cached) && cached.Revision == revision && !_dirty.Contains(region.Id))
            {
                entry = cached;
            }
            else
            {
                var dto = _registry.ToDto(region);
                var key = JsonSerializer.Serialize(dto, AmbitJsonContext.Default.RegionDto);
                // Keep sharing the previous DTO when a reported region turns out unchanged.
                entry = useCache && _cache.TryGetValue(region, out cached) && string.Equals(cached.Key, key, StringComparison.Ordinal)
                    ? cached with { Revision = revision }
                    : new CacheEntry(revision, dto, key);
            }

            dtos[i] = entry.Dto;
            keys[i] = entry.Key;
            cache.TryAdd(region, entry);
        }

        _cache = cache;
        _dirty.Clear();
        return new Snapshot(dtos, keys);
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private readonly record struct CacheEntry(int Revision, RegionDto Dto, string Key);

    private sealed class Snapshot(RegionDto[] dtos, string[] keys)
    {
        public RegionDto[] Dtos { get; } = dtos;

        public string[] Keys { get; } = keys;

        public bool SameAs(Snapshot other) => Keys.AsSpan().SequenceEqual(other.Keys);
    }
}
