![Ambit](https://architrixs.github.io/ambit/ambit_logo.png)

# Ambit

Ambit is a .NET 10 library for drawing and editing shapes over images and video in Avalonia. It works well for things like video analytics zones, photo markup, or diagram tools.

**Docs & Demo:** https://architrixs.github.io/ambit/

![The editor: shapes, a curved callout arrow and labels over a photo](https://architrixs.github.io/ambit/screenshots/editor.jpg)

| | |
|---|---|
| ![Documents: highlights, a redaction and notes on a real PDF](https://architrixs.github.io/ambit/screenshots/documents.jpg) | ![Video: zones, a tripwire and a live heatmap over playing video](https://architrixs.github.io/ambit/screenshots/video.jpg) |
| ![Cell grid: paintable cells over an image](https://architrixs.github.io/ambit/screenshots/cell-grid.jpg) | ![Benchmark: hundreds of shapes on one canvas](https://architrixs.github.io/ambit/screenshots/benchmark.jpg) |

These are from the showcase app in `samples/`. The same app runs in the browser.

---

## Install

```bash
dotnet add package Lib.Ambit
dotnet add package Lib.Ambit.Avalonia
```

Needs **.NET 10** and **Avalonia 12**. That's it. On Avalonia 11, use Ambit 2.x.

## How it works

**Ambit.Core** has all the math, points, bounds, hit-testing, and the editing state machine. No Avalonia dependency, so you can test it anywhere.

**Ambit.Avalonia** does the drawing. It uses Skia directly (`ICustomDrawOperation`) and gives you two controls:
- `RegionOverlayControl`, just renders, good for 20+ tiles at once
- `RegionEditorControl`, handles mouse input for drawing and editing

All points are stored as `0..1` normalized coordinates. The viewer handles pan, zoom, and letterboxing for you.

## What's in it

- Rectangles, ellipses, polygons, polylines, lines, points, text notes, and curved arrows that attach to shapes
- Multi-select, marquee, groups, and rebindable keyboard shortcuts
- Opt-in undo and redo (`RegionHistory`)
- Save and load with plain DTOs, or export to GeoJSON
- Custom shapes, drawing tools, and decorations, no library changes needed

---

## Quick start, show some shapes

```csharp
using Avalonia;
using Ambit;
using Ambit.Avalonia.Controls;

var overlay = new RegionOverlayControl
{
    ContentSize = new Size(1920, 1080),
};

var style = new RegionStyle { StrokeColorHex = "#EF4444", StrokeThickness = 2.0 }
    .With(fillColorHex: "#FCA5A5", fillOpacity: 0.2);

var area = new RectangleRegion(
    new NormalizedPoint(0.1, 0.1),
    new NormalizedPoint(0.4, 0.4),
    style, label: "Detection Zone");

overlay.UpdateRegions(new List<IRegion> { area });
// Updates only redraw when something actually changed
```

## Quick start, let users edit

```csharp
using Avalonia;
using Ambit;
using Ambit.Avalonia.Controls;

var controller = new RegionEditController();
var editor = new RegionEditorControl(controller)
{
    ContentSize = new Size(1920, 1080),
};

controller.SetRegions(new IEditableRegion[] { area });

// Switch tools
controller.ActiveDrawTypeId = RectangleRegion.RectangleTypeId; // draw rectangles
controller.ActiveDrawTypeId = null; // back to select/move

// Pan and zoom are on by default (right-drag + wheel). Turn off:
// editor.IsPanZoomEnabled = false;

// Save when the user finishes a drag
controller.RegionsChanged += (_, _) => Save(controller.Regions);
```

---

## Make your own shape

You don't need to change Ambit itself. Just add a class and register it. The sample shows this with `CircleRegion`.

```csharp
// 1. Your shape, derive from RegionBase and just write the geometry
public sealed class TriangleRegion : RegionBase { ... }

// 2. Factory for saving/loading + renderer for drawing
public class TriangleFactory : IRegionFactory { ... }
public class TriangleRenderer : IRegionRenderer { ... }

// 3. Register
var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
registry.Register(new TriangleFactory());

var renders = new RegionRenderRegistry().RegisterBuiltInRenderers();
renders.Register(new TriangleRenderer());

var renderer = new RegionOverlayRenderer(renders);
var editor = new RegionEditorControl(controller, renderer);
controller.RegionTypeRegistry = registry;
```

The full `TriangleRegion` is in [the extensibility guide](docs/guide/extensibility.md).

Same idea for decorations like badges. Check `samples/Ambit.Sample/Extensibility/` — it adds `CircleRegion` + `DirectionIndicatorDecoration`/`CountBadge` without touching any library code.

---

## Saving and loading

Ambit uses simple DTOs so you can save however you like:

```csharp
var registry = new RegionTypeRegistry().RegisterBuiltInTypes();

// Save
var dtos = controller.Regions.Select(r => registry.ToDto(r)).ToList();
var json = JsonSerializer.Serialize(dtos, AmbitJsonContext.Default.ListRegionDto);

// Load
var loaded = JsonSerializer.Deserialize(json, AmbitJsonContext.Default.ListRegionDto)!;
controller.SetRegions(loaded.Select(dto => registry.CreateRegion(dto)));
```

---

## License

[MIT](LICENSE)
