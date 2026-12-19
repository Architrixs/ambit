# Changelog

## 3.0.0

Same features as 2.0, built for **Avalonia 12** (and SkiaSharp 3). Stay on 2.x if your app is on Avalonia 11.

### Breaking
- Needs Avalonia 12.
- `SkiaRenderResources.ConfigureTextPaint(color)` no longer takes a size; size and typeface come from the new `ConfigureTextFont(size)`. Draw with `canvas.DrawText(text, x, y, align, font, paint)`.

## 2.0.0

### New
- **Point** markers: one click, fixed on-screen size, optional highlight ring.
- **Text** notes that scale with the image like any shape. Double-click, `L` or `F2` to edit.
- **Arrow**: a curved arrow with an open head. The tail can attach to another shape and follows it.
- Multi-select (Shift/Ctrl-click, drag a marquee) and **groups** via `GroupId`.
- Hide regions without removing them: `IsRegionVisible` on the controller, `VisibilityFilter` on the overlay.
- Bigger handles for touch and pen (`PointerKind`).
- Keyboard shortcuts you can rebind (`EditorKeyBindings`). They only fire when the editor has focus.
- Opt-in undo and redo with `RegionHistory`.
- GeoJSON import and export.
- `AmbitJsonContext`, source-generated JSON for the DTOs, so saving works in trimmed, AOT and browser builds.
- `RegionStyle.BlendMode`: `Multiply` works like a highlighter, so text under a fill stays readable.
- `RegionOverlayRenderer.Typeface` for labels and notes, needed in the browser where there are no system fonts.
- `RegionBase` so a custom shape only writes its geometry.
- API reference generated from the XML docs.

### Changed (breaking)
- The global registries and `AmbitConfiguration.Default` are gone. Make your own with `new RegionTypeRegistry().RegisterBuiltInTypes()`.
- `UseAmbit()` is removed.
- `IRegion` has four new members: `Revision`, `GroupId`, `IsOpenPath` and `Area`. Derive from `RegionBase` to get them for free.
- `IRegionRenderer` and `IDecorationRenderer` take a `RegionRenderContext`. Read `context.Style` instead of `region.Style`.
- `RegionsChanged` and `CursorChanged` carry typed args (`RegionsChangedEventArgs`, `EditorCursor`).
- `RegionsChanged` only fires when something really changed.
- The controller draws through `IDrawingTool` and `controller.DrawingTools`, and `SelectedRegionIds` replaces single selection (`SelectedRegionId` still works).
- Backspace no longer deletes by default.
- `ConfigureDefaultStyle` takes a `Func<RegionStyle, RegionStyle>`.

### Fixed
- `NormalizedPoint` now round-trips through `System.Text.Json` without a custom converter.
- The overlay redraws off exact revision checks, so a hash collision can no longer skip a redraw.
- Keys reach the editor after you click it. Before, nothing took focus.
- `StyleFormatter` works for every renderer, and custom renderers receive their own region type.
- `RegionDto` gets `SchemaVersion`. JSON saved by 1.x still loads.
