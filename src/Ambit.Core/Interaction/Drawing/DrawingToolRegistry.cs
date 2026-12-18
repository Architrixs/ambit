namespace Ambit;

/// <summary>
/// Maps region type identifiers to <see cref="IDrawingTool"/> instances.
/// A new registry contains the built-in tools; register custom tools to override or extend them.
/// </summary>
public sealed class DrawingToolRegistry
{
    private readonly Dictionary<string, IDrawingTool> _tools = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="DrawingToolRegistry"/> class.
    /// </summary>
    /// <param name="includeBuiltIns">When <see langword="true"/>, rectangle, ellipse, line, polygon, polyline and point tools are pre-registered.</param>
    public DrawingToolRegistry(bool includeBuiltIns = true)
    {
        if (!includeBuiltIns) return;
        Register(new RectangleDrawingTool());
        Register(new EllipseDrawingTool());
        Register(new LineDrawingTool());
        Register(new PolygonDrawingTool());
        Register(new PolylineDrawingTool());
        Register(new PointDrawingTool());
    }

    /// <summary>
    /// Registers a tool, replacing any existing tool for the same type identifier.
    /// </summary>
    /// <param name="tool">The tool to register.</param>
    public void Register(IDrawingTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        _tools[tool.TypeId] = tool;
    }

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
