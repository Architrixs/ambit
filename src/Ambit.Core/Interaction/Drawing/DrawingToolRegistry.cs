namespace Ambit;

/// <summary>
/// Maps region type identifiers to <see cref="IDrawingTool"/> instances.
/// A new registry contains the built-in tools; register custom tools to override or extend them.
/// </summary>
public sealed class DrawingToolRegistry
{
    private readonly Dictionary<string, IDrawingTool> _tools = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="DrawingToolRegistry"/> class.
    /// </summary>
    /// <param name="includeBuiltIns">When <see langword="true"/>, rectangle, ellipse, polygon, polyline, line, point and arrow tools are pre-registered, in that order: rectangle, ellipse, polygon, polyline, line, point, arrow.</param>
    public DrawingToolRegistry(bool includeBuiltIns = true)
    {
        if (!includeBuiltIns) return;
        Register(new RectangleDrawingTool());
        Register(new EllipseDrawingTool());
        Register(new PolygonDrawingTool());
        Register(new PolylineDrawingTool());
        Register(new LineDrawingTool());
        Register(new PointDrawingTool());
        Register(new ArrowDrawingTool());
        Register(new TextDrawingTool());
    }

    /// <summary>
    /// Registers a tool, replacing any existing tool for the same type identifier.
    /// </summary>
    /// <param name="tool">The tool to register.</param>
    public void Register(IDrawingTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        if (_tools.TryAdd(tool.TypeId, tool)) _order.Add(tool.TypeId);
        else _tools[tool.TypeId] = tool;
    }

    /// <summary>
    /// Gets the registered type identifiers in registration order. Replacing a tool keeps its original position.
    /// Keyboard shortcuts use this order: the first entry is tool 1.
    /// </summary>
    public IReadOnlyList<string> TypeIds => _order;

    /// <summary>
    /// Attempts to find a registered tool.
    /// </summary>
    /// <param name="typeId">The region type identifier.</param>
    /// <param name="tool">The tool, if found.</param>
    /// <returns><see langword="true"/> if a tool is registered for <paramref name="typeId"/>.</returns>
    public bool TryGet(string typeId, out IDrawingTool tool)
    {
        if (_tools.TryGetValue(typeId, out var found))
        {
            tool = found;
            return true;
        }

        tool = null!;
        return false;
    }

    /// <summary>
    /// Resolves a tool, falling back to a <see cref="FactoryDrawingTool"/> over <paramref name="regionTypes"/> for unregistered types.
    /// </summary>
    /// <param name="typeId">The region type identifier.</param>
    /// <param name="regionTypes">The optional region type registry used for the fallback.</param>
    /// <returns>The tool, or <see langword="null"/> if none can draw <paramref name="typeId"/>.</returns>
    public IDrawingTool? Resolve(string typeId, IRegionTypeRegistry? regionTypes)
    {
        if (_tools.TryGetValue(typeId, out var tool)) return tool;
        if (regionTypes is null) return null;
        try
        {
            return new FactoryDrawingTool(regionTypes.GetRegionFactory(typeId));
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
