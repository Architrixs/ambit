# GeoJSON import and export

If you need to get annotations into another tool, Ambit can write them as GeoJSON and read them back. It's optional, and it lives in `Ambit.Core` with no extra packages.

::: warning Not geographic
The coordinates are **image coordinates**, not longitude and latitude. Tools that expect a map will draw your shapes in the wrong place. GeoJSON is just a convenient format here, because plenty of tools can read it.
:::

## Export

```csharp
using Ambit;

var json = GeoJsonConverter.ToGeoJson(controller.Regions);
```

You get a `FeatureCollection`, one feature per region. By default the points are normalized (0 to 1). To get pixels instead, tell it the image size:

```csharp
var options = new GeoJsonOptions { ImageWidth = 4000, ImageHeight = 3000 };
var json = GeoJsonConverter.ToGeoJson(controller.Regions, options);
```

Pixels are y-down, origin at the top-left. Set `IncludeStyle = false` if you don't want colors and thickness in the output.

## Import

```csharp
var result = GeoJsonConverter.FromGeoJson(json, registry, options);

controller.SetRegions(result.Regions.Select(registry.CreateRegion));
```

You get DTOs back, so building the regions is still your registry's job. Use the same `options` you exported with. `result.Skipped` tells you how many features couldn't be imported.

Invalid JSON throws a `JsonException`, and an empty string throws an `ArgumentException`.

## What each shape becomes

| Shape | GeoJSON |
| --- | --- |
| Point | `Point` |
| Text | `Point` at the anchor, with `text` and `fontSize` |
| Line, polyline | `LineString` |
| Arrow | `LineString` of the flattened curve, plus `arrowStart`, `arrowControl`, `arrowEnd` |
| Rectangle | `Polygon`, closed ring |
| Ellipse | `Polygon`, 64 points |
| Polygon | `Polygon`, closed ring |

Each feature also carries `ambitId`, `ambitType`, `label`, `groupId` and a `style` object. When `ambitType` is there, import uses it to rebuild the exact shape, so an ellipse comes back as an ellipse and not a 64-sided polygon.

Rectangles and ellipses come back from the bounding box of their ring. Text `fontSize` and `maxWidth` stay as fractions of the image, even when the coordinates are in pixels.

## GeoJSON from other tools

Features without `ambitType` are mapped by geometry: `Point` to point, `LineString` to polyline, `Polygon` to polygon. The closing duplicate vertex is dropped, and only the outer ring is used. Anything else (`MultiPolygon`, `GeometryCollection`, features with no geometry) is skipped and counted. Winding order is ignored on import; on export, polygons are written counter-clockwise.

If you pass a registry and a feature has an `ambitType` it doesn't know, the feature is imported by its geometry instead.
