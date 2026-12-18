# Shapes

Ambit ships with eight shapes. You can add more without changing the library.

## Built in

**Rectangle** — two corners, 4 corner handles (`corner`). Drag a corner to resize, drag the body to move. `LockAspectRatio` keeps the ratio if you need it. Edge-midpoint handles were intentionally omitted (use a custom region via `IRegionTypeRegistry` if you need single-axis handles).

```csharp
new RectangleRegion(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.4, 0.4), style, label: "Area A");
```

**Ellipse** — same 4 corner handles as rectangle, but drawn as an oval. Uses the same bounding box (edge handles omitted for same reason).

```csharp
new EllipseRegion(a, b, style);
```

**Polygon** — closed shape with many points. Each vertex is a handle. Call `InsertVertex` to add a point mid-edge.

```csharp
new PolygonRegion(vertices, style);
```

**Polyline** — like polygon but open. Good for paths with bends.

```csharp
new PolylineRegion(vertices, style);
```

**Line** — just two points. No fill, only stroke. Direction is not built in. Add a `DirectionIndicatorDecoration` if you need arrows.

```csharp
new LineRegion(start, end, style, label: "Connector");
```

**Point** — one position, no handles. Drawn as a marker at a fixed pixel size, so it stays the same size when you zoom. One click places it, drag the body to move it. Pick the look with `PointMarkerShape` (`Dot`, `Ring`, `Cross`, `Pin`), `PointRadiusPixels`, and an optional outer ring via `PointRingColorHex`.

```csharp
new PointRegion(new NormalizedPoint(0.5, 0.5), style.With(pointMarkerShape: PointMarkerShape.Pin), label: "Start");
```

**Arrow** — a curved arrow with the head on one end, like a hand-drawn callout. Three handles: tail, bend, head. Drag from the tail to the head to draw it; it starts with a gentle curve you can reshape with the middle handle. Pick the head with `ArrowHeadStyle` (`Open`, `Filled`, `None`), `ArrowHeadSizePixels` and `ArrowHeadAngleDegrees`.

```csharp
new ArrowRegion(tail, bend, head, style.With(arrowHeadStyle: ArrowHeadStyle.Filled));
```

An arrow's tail can attach to another region. Start the drag inside a region and it attaches, then follows when that region moves. Drag the tail handle onto another region to move it there, or drop it on empty space to detach. Delete the target and the arrow stays where it was, detached. Arrows can't attach to other arrows. If you change a target yourself (say a text region grows), call `controller.RefreshAttachments()`.

**Text** — a free-standing note. `FontSize` is a fraction of the content height (0.035 by default), so the text scales with zoom like any other shape. Set `MaxWidth` to wrap, or drag the right-edge handle. Colours come from `Style.LabelStyle`, falling back to the stroke colour. One click places it and the editor opens a text box; double-click a note, press `L` or `F2` to edit again, and an empty note is deleted. The same keys edit the label of any other shape.

```csharp
new TextRegion(new NormalizedPoint(0.1, 0.1), "Entrance", style, fontSize: 0.04, maxWidth: 0.3);
```

Bounds need real text metrics. `RegionEditorControl` plugs in `SkiaTextMeasurer`; headless code gets a rough `EstimatingTextMeasurer`, or set `controller.TextMeasurer` and `ContentAspectRatio` yourself. To run your own text box, handle `TextEditRequested` and call `CommitText`.

All points are `0..1` normalized. All shapes have `Style` and optional `Label`.

## Add your own

See [Extensibility](./extensibility): derive from `RegionBase`, add a factory and a renderer, then register both. The sample adds `CircleRegion` this way.
