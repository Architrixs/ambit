namespace Ambit;

public sealed partial class RegionEditController
{
    // Arrows (and anything else implementing IAttachingRegion) that were re-snapped or detached since the last
    // RegionsChanged event; drained into the Modified event raised when the gesture commits.
    private readonly HashSet<Guid> _attachmentDirty = [];

    // Id -> region lookup, rebuilt lazily after the list itself changes (SetRegions, a committed drawing, a delete).
    // The first region wins for duplicate ids, matching List.Find.
    private readonly Dictionary<Guid, IEditableRegion> _regionsById = [];
    private bool _regionsByIdStale = true;

    // The attached regions a drag in progress can move: dragged arrows and arrows whose target is dragged.
    // Collected on the first move of a gesture so each pointer move re-snaps only those.
    private List<IAttachingRegion>? _dragAttachments;

    /// <summary>
    /// Re-snaps every attached tail to its target and raises <see cref="RegionsChanged"/> (<see cref="RegionsChangeKind.Modified"/>)
    /// for the regions that moved. The controller does this itself after its own edits; call it after changing a target
    /// from outside, for example when a text region grows because its text or font changed.
    /// </summary>
    /// <returns><see langword="true"/> if at least one attached region changed.</returns>
    public bool RefreshAttachments()
    {
        ResolveAttachments();
        return FlushAttachmentChanges();
    }

    /// <summary>
    /// Snaps each attached region's tail onto its target. A missing target, the region itself, or a target that is
    /// itself an <see cref="IAttachingRegion"/> (which would allow chains and cycles) detaches the region and leaves
    /// it where it is. Changed ids are collected in <see cref="_attachmentDirty"/>.
    /// </summary>
    private void ResolveAttachments()
    {
        var tailDragged = TailDraggedRegion();
        foreach (var region in _regions)
        {
            if (region is IAttachingRegion attaching) ResolveAttachment(attaching, tailDragged);
        }
    }

    /// <summary>
    /// The per-move counterpart of <see cref="ResolveAttachments"/>: only re-snaps attached regions that the current
    /// drag can affect. Nothing else moved, so the result matches a full resolve; commit still runs the full one.
    /// </summary>
    private void ResolveDragAttachments()
    {
        _dragAttachments ??= CollectDragAttachments();
        if (_dragAttachments.Count == 0) return;

        var tailDragged = TailDraggedRegion();
        foreach (var attaching in _dragAttachments) ResolveAttachment(attaching, tailDragged);
    }

    private List<IAttachingRegion> CollectDragAttachments()
    {
        var result = new List<IAttachingRegion>();
        var targets = _drag.Targets;
        if (targets.Count == 0) return result;

        var moved = new HashSet<Guid>(targets.Count);
        foreach (var target in targets) moved.Add(target.Id);

        foreach (var region in _regions)
        {
            if (region is IAttachingRegion { TailAttachedRegionId: { } targetId } attaching
                && (moved.Contains(region.Id) || moved.Contains(targetId)))
            {
                result.Add(attaching);
            }
        }

        return result;
    }

    // While the tail handle is being dragged the pointer decides where the tail is; it is attached or
    // detached on release (see CommitDrag), so don't pull it back to the old target meanwhile.
    private IEditableRegion? TailDraggedRegion() =>
        _drag.IsHandleDrag && _drag.HandleIndex == 0 ? _drag.Targets[0] : null;

    private void ResolveAttachment(IAttachingRegion attaching, IEditableRegion? tailDragged)
    {
        if (attaching.TailAttachedRegionId is not { } targetId || ReferenceEquals(attaching, tailDragged)) return;

        var target = targetId == attaching.Id ? null : FindRegion(targetId);
        if (target is null || target is IAttachingRegion)
        {
            attaching.TailAttachedRegionId = null;
            _attachmentDirty.Add(attaching.Id);
            return;
        }

        // Translating the arrow body on its own keeps it attached: the other points move with it, the tail
        // simply snaps back onto the target edge. Detach by dragging the tail handle away instead.
        if (attaching.SnapTailTo(target.Bounds)) _attachmentDirty.Add(attaching.Id);
    }

    /// <summary>
    /// Finds a region by id through a lookup that is rebuilt after the region list changes.
    /// </summary>
    private IEditableRegion? FindRegion(Guid id)
    {
        if (_regionsByIdStale)
        {
            _regionsById.Clear();
            foreach (var region in _regions) _regionsById.TryAdd(region.Id, region);
            _regionsByIdStale = false;
        }

        return _regionsById.GetValueOrDefault(id);
    }

    // Call after every change to the membership of _regions.
    private void InvalidateRegionLookup() => _regionsByIdStale = true;

    /// <summary>
    /// Detaches regions whose target is in <paramref name="removedIds"/>.
    /// </summary>
    /// <returns>The detached region ids.</returns>
    private Guid[] DetachFrom(HashSet<Guid> removedIds)
    {
        var detached = new List<Guid>();
        foreach (var region in _regions)
        {
            if (region is IAttachingRegion { TailAttachedRegionId: { } targetId } attaching && removedIds.Contains(targetId))
            {
                attaching.TailAttachedRegionId = null;
                detached.Add(region.Id);
            }
        }

        return detached.ToArray();
    }

    private Guid[] TakeAttachmentChanges()
    {
        if (_attachmentDirty.Count == 0) return [];
        var ids = _attachmentDirty.ToArray();
        _attachmentDirty.Clear();
        return ids;
    }

    private bool FlushAttachmentChanges()
    {
        var ids = TakeAttachmentChanges();
        if (ids.Length == 0) return false;
        OnRegionsChanged(RegionsChangeKind.Modified, ids);
        OnRenderStateChanged();
        return true;
    }

    /// <summary>
    /// Finds the region body under a normalized point that an arrow tail may attach to. Handles and decorations are
    /// ignored; arrows (<see cref="IAttachingRegion"/>) and <paramref name="exclude"/> are never targets.
    /// </summary>
    private IEditableRegion? FindAttachTarget(NormalizedPoint point, Guid? exclude)
    {
        var transform = CoordinateTransform;
        if (transform is null) return null;

        var candidates = _regions.Where(r => r is not IAttachingRegion && r.Id != exclude).ToList();
        if (candidates.Count == 0) return null;

        // A NaN grab radius never matches, which switches handle and decoration hits off and leaves bodies only.
        var hit = _hitTester.HitTest(candidates, transform, transform.ToControlSpace(point), double.NaN, _isRegionVisible);
        return hit.Kind == HitTestKind.Body ? hit.Region : null;
    }
}
