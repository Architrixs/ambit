namespace Ambit;

/// <summary>
/// Tracks an in-progress handle drag or body drag over one or more regions.
/// </summary>
internal sealed class DragSession
{
    private readonly List<IEditableRegion> _targets = [];
    private int _handleIndex;
    private bool _isHandleDrag;
    private NormalizedPoint _last;

    public bool Moved { get; private set; }

    /// <summary>Gets a value indicating whether the drag moves a single handle rather than whole bodies.</summary>
    public bool IsHandleDrag => _isHandleDrag && _targets.Count > 0;

    /// <summary>Gets the dragged handle index; meaningful only while <see cref="IsHandleDrag"/> is true.</summary>
    public int HandleIndex => _handleIndex;

    public IReadOnlyList<IEditableRegion> Targets => _targets;

    public void BeginHandle(IEditableRegion region, int handleIndex, NormalizedPoint start)
    {
        Reset(start);
        _isHandleDrag = true;
        _handleIndex = handleIndex;
        _targets.Add(region);
    }

    public void BeginBody(IEnumerable<IEditableRegion> regions, NormalizedPoint start)
    {
        Reset(start);
        _isHandleDrag = false;
        _targets.AddRange(regions);
    }

    public void Update(NormalizedPoint point)
    {
        if (_targets.Count == 0 || point == _last) return;

        if (_isHandleDrag)
        {
            _targets[0].MoveHandle(_handleIndex, point);
        }
        else
        {
            var delta = new NormalizedVector(point.X - _last.X, point.Y - _last.Y);
            foreach (var region in _targets) region.Translate(delta);
        }

        _last = point;
        Moved = true;
    }

    public void Clear()
    {
        _targets.Clear();
        Moved = false;
    }

    private void Reset(NormalizedPoint start)
    {
        _targets.Clear();
        _last = start;
        Moved = false;
    }
}
