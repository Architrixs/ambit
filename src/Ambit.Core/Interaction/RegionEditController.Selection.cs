namespace Ambit;

public sealed partial class RegionEditController
{
    private const double MarqueeDragThresholdPixels = 3.0;

    private bool _marqueeActive;
    private bool _marqueeMoved;
    private bool _marqueeAdditive;
    private ControlPoint _marqueeStartControl;
    private NormalizedPoint _marqueeStart;
    private NormalizedPoint _marqueeEnd;

    /// <summary>
    /// Gets the rubber-band rectangle while the user is dragging one, otherwise <see langword="null"/>.
    /// </summary>
    public NormalizedBounds? MarqueeBounds => _marqueeActive && _marqueeMoved
        ? new NormalizedBounds(
            Math.Min(_marqueeStart.X, _marqueeEnd.X),
            Math.Min(_marqueeStart.Y, _marqueeEnd.Y),
            Math.Max(_marqueeStart.X, _marqueeEnd.X),
            Math.Max(_marqueeStart.Y, _marqueeEnd.Y))
        : null;

    /// <summary>
    /// Groups the selected regions under one new <see cref="IRegion.GroupId"/>.
    /// </summary>
    /// <returns><see langword="true"/> when anything changed.</returns>
    public bool GroupSelected()
    {
        var targets = SelectedRegions();
        if (targets.Length < 2) return false;

        var group = Guid.NewGuid();
        foreach (var region in targets) region.GroupId = group;
        OnRegionsChanged(RegionsChangeKind.Modified, targets.Select(r => r.Id).ToArray());
        return true;
    }

    /// <summary>
    /// Removes the selected regions (and their whole groups) from their groups.
    /// </summary>
    /// <returns><see langword="true"/> when anything changed.</returns>
    public bool UngroupSelected()
    {
        var groups = SelectedRegions().Where(r => r.GroupId is not null).Select(r => r.GroupId).ToHashSet();
        if (groups.Count == 0) return false;

        var changed = _regions.Where(r => r.GroupId is not null && groups.Contains(r.GroupId)).ToArray();
        foreach (var region in changed) region.GroupId = null;
        OnRegionsChanged(RegionsChangeKind.Modified, changed.Select(r => r.Id).ToArray());
        return true;
    }

    /// <summary>
    /// Selects every visible region.
    /// </summary>
    public void SelectAll()
    {
        var visible = _regions.Where(r => IsVisibleId(r.Id)).Select(r => r.Id).ToArray();
        if (visible.Length == 0) return;

        _selection.Clear();
        foreach (var id in visible) _selection.Add(id);
        OnRenderStateChanged();
    }

    private IEditableRegion[] SelectedRegions() => _regions.Where(r => _selection.Contains(r.Id)).ToArray();

    // The region plus every visible member of its group; the region itself is always last so it becomes primary.
    private List<Guid> GroupOf(Guid id)
    {
        var ids = new List<Guid>();
        var region = _regions.Find(r => r.Id == id);
        if (region?.GroupId is { } group)
        {
            foreach (var other in _regions)
            {
                if (other.Id != id && other.GroupId == group && IsVisibleId(other.Id)) ids.Add(other.Id);
            }
        }

        ids.Add(id);
        return ids;
    }

    // Selection change without raising events; callers raise RenderStateChanged themselves.
    private bool SelectGroup(Guid id, bool additive)
    {
        var ids = GroupOf(id);
        var before = _selection.Ids.ToArray();
        if (!additive) _selection.Clear();
        foreach (var member in ids) _selection.Add(member);
        return !before.SequenceEqual(_selection.Ids);
    }

    private void ToggleGroup(Guid id)
    {
        var ids = GroupOf(id);
        if (_selection.Contains(id))
        {
            foreach (var member in ids) _selection.Remove(member);
        }
        else
        {
            foreach (var member in ids) _selection.Add(member);
        }
    }

    private static bool IsToggleModifier(InputModifiers modifiers) =>
        (modifiers & (InputModifiers.Shift | InputModifiers.Ctrl)) != 0;

    private void BeginMarquee(ControlPoint controlPoint, NormalizedPoint point, InputModifiers modifiers)
    {
        _marqueeActive = true;
        _marqueeMoved = false;
        _marqueeAdditive = IsToggleModifier(modifiers);
        _marqueeStartControl = controlPoint;
        _marqueeStart = point;
        _marqueeEnd = point;
        // A plain click on empty canvas still clears the selection right away.
        if (!_marqueeAdditive) ClearSelection();
        OnRenderStateChanged();
    }

    private void UpdateMarquee(ControlPoint controlPoint, NormalizedPoint point)
    {
        if (!_marqueeMoved)
        {
            var dx = controlPoint.X - _marqueeStartControl.X;
            var dy = controlPoint.Y - _marqueeStartControl.Y;
            if (dx * dx + dy * dy < MarqueeDragThresholdPixels * MarqueeDragThresholdPixels) return;
            _marqueeMoved = true;
            State = RegionEditState.MarqueeSelecting;
        }

        _marqueeEnd = point;
        OnRenderStateChanged();
    }

    private void CommitMarquee(ControlPoint controlPoint)
    {
        if (CoordinateTransform is { } transform) UpdateMarquee(controlPoint, transform.ToNormalizedSpace(controlPoint));
        var bounds = MarqueeBounds;
        _marqueeActive = false;
        _marqueeMoved = false;
        State = RegionEditState.Idle;

        if (bounds is { } rect)
        {
            if (!_marqueeAdditive) _selection.Clear();
            foreach (var region in _regions)
            {
                if (!IsVisibleId(region.Id) || !Intersects(region.Bounds, rect)) continue;
                foreach (var id in GroupOf(region.Id)) _selection.Add(id);
            }
        }

        OnRenderStateChanged();
    }

    private void ClearMarquee()
    {
        _marqueeActive = false;
        _marqueeMoved = false;
    }

    private static bool Intersects(NormalizedBounds a, NormalizedBounds b) =>
        a.Left <= b.Right && a.Right >= b.Left && a.Top <= b.Bottom && a.Bottom >= b.Top;
}
