namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders a single decoration type onto a Skia canvas.
/// </summary>
public interface IDecorationRenderer
{
    /// <summary>
    /// Gets the decoration type identifier handled by this renderer.
    /// </summary>
    string TypeId { get; }

    /// <summary>
    /// Renders the decoration.
    /// </summary>
    /// <param name="decoration">The decoration to render.</param>
    /// <param name="owner">The owning region, always the original instance.</param>
    /// <param name="context">The canvas and render state; <see cref="RegionRenderContext.Style"/> is the owner's resolved style.</param>
    void Render(IDecoration decoration, IRegion owner, in RegionRenderContext context);
}
