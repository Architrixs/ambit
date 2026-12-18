namespace Ambit;

/// <summary>
/// Registers the built-in Ambit region and decoration factories.
/// </summary>
public static class BuiltInFactoryRegistrationExtensions
{
    /// <summary>
    /// Registers all built-in region and decoration factories with the supplied registry.
    /// </summary>
    /// <param name="registry">The registry to populate.</param>
    /// <returns>The same registry instance.</returns>
    public static IRegionTypeRegistry RegisterBuiltInTypes(this IRegionTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.TryRegister(new RectangleRegionFactory());
        registry.TryRegister(new PolygonRegionFactory());
        registry.TryRegister(new PolylineRegionFactory());
        registry.TryRegister(new LineRegionFactory());
        registry.TryRegister(new EllipseRegionFactory());
        registry.TryRegister(new PointRegionFactory());
        registry.TryRegister(new ArrowRegionFactory());
        registry.TryRegister(new TextRegionFactory());
        registry.TryRegister(new LabelDecorationFactory());
        return registry;
    }
}
