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
/// Unchanged regions share their snapshot between steps, so a step costs memory roughly in proportion to what changed.
/// </remarks>
public sealed class RegionHistory : IDisposable
{
    private readonly RegionEditController _controller;
    private readonly IRegionTypeRegistry _registry;
    private readonly List<Snapshot> _undo = [];
    private readonly Stack<Snapshot> _redo = new();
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
        _current = Capture(null);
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
        _current = Capture(null);
        OnChanged();
    }

    private void Record()
    {
        var next = Capture(_current);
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

        _restoring = true;
        try
        {
            _controller.SetRegions(regions);
        }
        finally
        {
            _restoring = false;
        }
    }

    private Snapshot Capture(Snapshot? previous)
    {
        var regions = _controller.Regions;
        var dtos = new RegionDto[regions.Count];
        var keys = new string[regions.Count];
        for (var i = 0; i < regions.Count; i++)
        {
            var dto = _registry.ToDto(regions[i]);
            var key = JsonSerializer.Serialize(dto);
            if (previous is not null && previous.TryFind(dto.Id, key, out var shared)) dto = shared;
            dtos[i] = dto;
            keys[i] = key;
        }

        return new Snapshot(dtos, keys);
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private sealed class Snapshot(RegionDto[] dtos, string[] keys)
    {
        public RegionDto[] Dtos { get; } = dtos;

        private string[] Keys { get; } = keys;

        public bool SameAs(Snapshot other) => Keys.AsSpan().SequenceEqual(other.Keys);

        public bool TryFind(Guid id, string key, out RegionDto dto)
        {
            for (var i = 0; i < Dtos.Length; i++)
            {
                if (Dtos[i].Id == id && string.Equals(Keys[i], key, StringComparison.Ordinal))
                {
                    dto = Dtos[i];
                    return true;
                }
            }

            dto = null!;
            return false;
        }
    }
}
