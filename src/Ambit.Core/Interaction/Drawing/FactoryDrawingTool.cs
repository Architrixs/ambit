namespace Ambit;

/// <summary>
/// A generic <see cref="IDrawingTool"/> that builds drafts through <see cref="IRegionFactory.CreateDraft"/>,
/// so any registered custom region type can be drawn without a bespoke tool.
/// </summary>
public sealed class FactoryDrawingTool : IDrawingTool
{
    private readonly IRegionFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="FactoryDrawingTool"/> class.
    /// </summary>
    /// <param name="factory">The factory used to create drafts.</param>
    /// <param name="gesture">How the shape is drawn.</param>
    /// <param name="minVertices">The minimum vertex count for <see cref="DrawingGesture.ClickVertices"/>.</param>
    public FactoryDrawingTool(IRegionFactory factory, DrawingGesture gesture = DrawingGesture.DragBox, int minVertices = 2)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
        Gesture = gesture;
        MinVertices = minVertices;
    }

    /// <inheritdoc />
    public string TypeId => _factory.TypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture { get; }

    /// <inheritdoc />
    public int MinVertices { get; }

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style)
    {
        if (points.Count == 0) return null;
        var a = points[0];
        var b = points[^1];
        try
        {
            return _factory.CreateDraft(id, a, b, style, Array.Empty<IDecoration>());
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
