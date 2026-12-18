using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Everything a renderer needs besides the region itself. <see cref="Style"/> is the style to draw with: the region's
/// own style, or whatever <see cref="RegionOverlayRenderer.StyleFormatter"/> returned for it. Renderers should read it
/// from here rather than from <see cref="IRegion.Style"/>.
/// </summary>
/// <param name="Canvas">The destination canvas.</param>
/// <param name="Style">The resolved style for the region being drawn.</param>
/// <param name="State">The transient render state.</param>
/// <param name="Transform">The coordinate transform.</param>
/// <param name="Resources">The shared Skia resource cache.</param>
public readonly record struct RegionRenderContext(
    SKCanvas Canvas,
    RegionStyle Style,
    RegionRenderState State,
    ICoordinateTransform Transform,
    SkiaRenderResources Resources);
