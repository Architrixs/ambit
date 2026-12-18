# Rendering, how it draws fast

`Ambit.Avalonia` draws straight to Skia. No per-shape controls, just one `ICustomDrawOperation` per overlay.

```csharp
var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>().Lease();
var canvas = lease.SkCanvas;
_renderer.Render(canvas, regions, state, transform);
```

## Why it's fast

- Paints and paths are created once and reused, no new allocations each frame
- `UpdateRegions()` diffs first, only redraws when something changed
- Good for 20+ tiles at once

## Where points go

`ICoordinateTransform` converts between your `0..1` points and screen pixels:

```csharp
public interface ICoordinateTransform
{
    ControlPoint ToControlSpace(NormalizedPoint p);
    NormalizedPoint ToNormalizedSpace(ControlPoint p);
}
```

`AmbitViewer` implements this and handles pan, zoom, and letterboxing for you.

## Restyling at draw time

`RegionOverlayRenderer.StyleFormatter` can return a different style for a region, say by zoom or state. Renderers get it as `context.Style` and the original region untouched, so it works for every shape, notes and arrows included.

```csharp
renderer.StyleFormatter = (region, zoom) => hot.Contains(region.Id) ? hotStyle : null;
```

## Hiding regions

Set a filter on the controller and hidden shapes vanish: not drawn, not hoverable, not selectable. They stay in `Regions` and in your saved data.

```csharp
controller.IsRegionVisible = r => !hiddenIds.Contains(r.Id);
// later, after hiddenIds changes:
controller.InvalidateVisibility();
```

For a passive `RegionOverlayControl`, use `VisibilityFilter` and `InvalidateVisibility()` instead.

## Touch

Handles grow a bit when the last pointer was touch or pen, so what you see matches what you can grab. `controller.LastPointerKind` tells you which one it was.
