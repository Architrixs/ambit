namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders a single region type onto a Skia canvas.
/// </summary>
public interface IRegionRenderer
{
    /// <summary>
    /// Gets the region type identifier handled by this renderer.
    /// </summary>
    string TypeId { get; }

    /// <summary>
    /// Renders the region.
    /// </summary>
    /// <param name="region">The region to render, always the original instance so it can be cast to its concrete type.</param>
    /// <param name="context">The canvas, resolved style, render state, transform and resources.</param>
    void Render(IRegion region, in RegionRenderContext context);
}
