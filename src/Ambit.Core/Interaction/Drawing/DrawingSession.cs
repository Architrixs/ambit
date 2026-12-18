namespace Ambit;

/// <summary>
/// Tracks one in-progress drawing: the tool, captured style, gesture points and the live draft.
/// </summary>
internal sealed class DrawingSession
{
    private const double MinDragPixels = 8.0;
    private const double MinDragNormalizedFallback = 0.005;

    private readonly List<NormalizedPoint> _vertices = [];
    private readonly NormalizedPoint _start;
    private NormalizedPoint _cursor;

    public DrawingSession(IDrawingTool tool, RegionStyle style, NormalizedPoint start)
    {
        Tool = tool;
        Style = style;
        Id = Guid.NewGuid();
        _start = start;
        _cursor = start;
        if (tool.Gesture == DrawingGesture.ClickVertices) _vertices.Add(start);
        Rebuild();
    }

    public IDrawingTool Tool { get; }

    public RegionStyle Style { get; }

    public Guid Id { get; }

    public IEditableRegion? Draft { get; private set; }

    /// <summary>Gets or sets the region the drag started on, for shapes that attach to another region.</summary>
    public Guid? AttachTargetId { get; set; }

    /// <summary>Adds a committed vertex (click-vertices gesture) and refreshes the draft.</summary>
    public void AddVertex(NormalizedPoint point)
    {
        _vertices.Add(point);
        _cursor = point;
        Rebuild();
    }

    /// <summary>Moves the live cursor and refreshes the draft.</summary>
    public void Update(NormalizedPoint cursor)
    {
        _cursor = cursor;
        Rebuild();
    }

    /// <summary>
    /// Produces the final region, or null if the gesture is too small or invalid.
    /// </summary>
    public IEditableRegion? Finish(ICoordinateTransform? transform)
    {
        switch (Tool.Gesture)
        {
            case DrawingGesture.SingleClick:
                return Draft;

            case DrawingGesture.ClickVertices:
                var pts = new List<NormalizedPoint>(_vertices);
                // A real double-click adds a duplicate of the commit position before DoubleTapped fires; drop it.
                if (pts.Count > Tool.MinVertices && pts[^1] == pts[^2])
                {
                    pts.RemoveAt(pts.Count - 1);
                }

                return pts.Count >= Tool.MinVertices ? Tool.CreateDraft(Id, pts, Style) : null;

            default:
                return IsLargeEnough(transform) ? Draft : null;
        }
    }

    private bool IsLargeEnough(ICoordinateTransform? transform)
    {
        if (transform is null)
        {
            var dxn = _cursor.X - _start.X;
            var dyn = _cursor.Y - _start.Y;
            return Math.Sqrt(dxn * dxn + dyn * dyn) >= MinDragNormalizedFallback;
        }

        var a = transform.ToControlSpace(_start);
        var b = transform.ToControlSpace(_cursor);
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy) >= MinDragPixels;
    }

    private void Rebuild()
    {
        IReadOnlyList<NormalizedPoint> points;
        switch (Tool.Gesture)
        {
            case DrawingGesture.ClickVertices:
                var list = new List<NormalizedPoint>(_vertices) { _cursor };
                while (list.Count < Tool.MinVertices) list.Add(list[^1]);
                points = list;
                break;
            case DrawingGesture.SingleClick:
                points = [_start];
                break;
            default:
                points = [_start, _cursor];
                break;
        }

        Draft = Tool.CreateDraft(Id, points, Style) ?? Draft;
    }
}
