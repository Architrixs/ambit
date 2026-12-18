namespace Ambit;

/// <summary>
/// Drawing tool for <see cref="RectangleRegion"/>.
/// </summary>
public sealed class RectangleDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => RectangleRegion.RectangleTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.DragBox;

    /// <inheritdoc />
    public int MinVertices => 2;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count == 0 ? null : new RectangleRegion(points[0], points[^1], style, id);
}

/// <summary>
/// Drawing tool for <see cref="EllipseRegion"/>.
/// </summary>
public sealed class EllipseDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => EllipseRegion.EllipseTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.DragBox;

    /// <inheritdoc />
    public int MinVertices => 2;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count == 0 ? null : new EllipseRegion(points[0], points[^1], style, id);
}

/// <summary>
/// Drawing tool for <see cref="LineRegion"/>.
/// </summary>
public sealed class LineDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => LineRegion.LineTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.DragBox;

    /// <inheritdoc />
    public int MinVertices => 2;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count == 0 ? null : new LineRegion(points[0], points[^1], style, id);
}

/// <summary>
/// Drawing tool for <see cref="PolygonRegion"/> (click to add vertices, double-tap or Enter to finish).
/// </summary>
public sealed class PolygonDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => PolygonRegion.PolygonTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.ClickVertices;

    /// <inheritdoc />
    public int MinVertices => 3;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count < MinVertices ? null : new PolygonRegion(points, style, id);
}

/// <summary>
/// Drawing tool for <see cref="PolylineRegion"/> (click to add vertices, double-tap or Enter to finish).
/// </summary>
public sealed class PolylineDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => PolylineRegion.PolylineTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.ClickVertices;

    /// <inheritdoc />
    public int MinVertices => 2;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count < MinVertices ? null : new PolylineRegion(points, style, id);
}
