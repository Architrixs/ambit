namespace Ambit;

/// <summary>
/// Plain instance options object: a type registry plus the default region style.
/// Each instance owns its own registry; there is no global state.
/// </summary>
public sealed class AmbitConfiguration
{
    /// <summary>
    /// Gets the registry owned by this configuration, pre-populated with the built-in types.
    /// </summary>
    public IRegionTypeRegistry Registry { get; } = new RegionTypeRegistry().RegisterBuiltInTypes();

    /// <summary>
    /// Gets or sets the default style applied to newly drawn regions.
    /// </summary>
    public RegionStyle DefaultRegionStyle { get; set; } = RegionStyle.Default;

    /// <summary>
    /// Registers a custom region factory on this configuration's registry.
    /// </summary>
    /// <param name="factory">The region factory to register.</param>
    /// <returns>The current configuration for chaining.</returns>
    public AmbitConfiguration RegisterRegionType(IRegionFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Registry.Register(factory);
        return this;
    }

    /// <summary>
    /// Registers a custom decoration factory on this configuration's registry.
    /// </summary>
    /// <param name="factory">The decoration factory to register.</param>
    /// <returns>The current configuration for chaining.</returns>
    public AmbitConfiguration RegisterDecorationType(IDecorationFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Registry.Register(factory);
        return this;
    }

    /// <summary>
    /// Replaces the default region style with the result of the supplied transform
    /// (typically <see cref="RegionStyle.With"/>).
    /// </summary>
    /// <param name="configure">Maps the current default style to the new one.</param>
    /// <returns>The current configuration for chaining.</returns>
    public AmbitConfiguration ConfigureDefaultStyle(Func<RegionStyle, RegionStyle> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        DefaultRegionStyle = configure(DefaultRegionStyle) ?? throw new InvalidOperationException("Style transform returned null.");
        return this;
    }
}
