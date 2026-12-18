namespace Ambit;

/// <summary>
/// Implemented by regions whose bounds depend on text measurement and the content's aspect ratio
/// (for example <see cref="TextRegion"/>). The editor and the overlay renderer supply the context.
/// </summary>
public interface ITextLayoutAware
{
    /// <summary>
    /// Supplies the measurer and the content's width-to-height ratio. Bumps the region's revision if its bounds change.
    /// </summary>
    /// <param name="measurer">The text measurer.</param>
    /// <param name="contentAspectRatio">The content width divided by its height; must be positive.</param>
    void SetLayoutContext(ITextMeasurer measurer, double contentAspectRatio);
}
