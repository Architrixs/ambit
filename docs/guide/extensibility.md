# Making your own shapes

You can add new shapes or decorations without changing Ambit. The sample does this with `CircleRegion` + `CountBadgeDecoration` registered only in `RegionKindsPage.cs` (now under `samples/Ambit.Sample/Extensibility/`), take a look there for a full example. `DirectionIndicatorDecoration` is also sample-only — `LabelDecoration` remains the single built-in decoration; this proves the registry is truly open.

## A new shape

Say you want a triangle.

**1. Make the shape**

Derive from `RegionBase`. It owns `Id`, `Style`, `Label`, `Decorations`, `GroupId` and the `Revision` counter, so you only write the geometry. Call `Touch()` after every mutation. `IsOpenPath` is virtual (default `false`); override it for line-like shapes.

```csharp
public sealed class TriangleRegion : RegionBase
{
    public const string TriangleTypeId = "triangle";

    private NormalizedPoint[] _vertices;

    public TriangleRegion(
        IEnumerable<NormalizedPoint> vertices,
        RegionStyle style,
        Guid? id = null,
        IEnumerable<IDecoration>? decorations = null,
        string? label = null,
        Guid? groupId = null)
        : base(id, style, label, decorations, groupId)   // Id, Style, Label, Decorations, GroupId, Revision
    {
        _vertices = vertices.ToArray();
    }

    public override string TypeId => TriangleTypeId;
    public override IReadOnlyList<NormalizedPoint> Vertices => _vertices;
    public override NormalizedBounds Bounds => GeometryUtilities.GetBounds(_vertices);
    public override double Area => 0.5 * Math.Abs(
        (_vertices[1].X - _vertices[0].X) * (_vertices[2].Y - _vertices[0].Y) -
        (_vertices[2].X - _vertices[0].X) * (_vertices[1].Y - _vertices[0].Y));

    public override IReadOnlyList<RegionHandle> GetHandles() =>
        _vertices.Select((v, i) => new RegionHandle(i, v, "vertex")).ToArray();

    public override bool HitTestBody(NormalizedPoint point, double toleranceNormalized) =>
        GeometryUtilities.IsPointInPolygon(point, _vertices, toleranceNormalized);

    public override void MoveHandle(int handleIndex, NormalizedPoint newPosition)
    {
        _vertices[handleIndex] = newPosition;
        Touch();                                          // bump Revision on every mutation
    }

    public override void Translate(NormalizedVector delta)
    {
        _vertices = GeometryUtilities.TranslateAll(_vertices, delta).ToArray();
        Touch();
    }
}
```

You'll also need a small factory to save/load it (`IRegionFactory`).

**2. Make the renderer**

```csharp
public class TriangleRenderer : IRegionRenderer
{
    public string TypeId => TriangleRegion.TriangleTypeId;
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var triangle = (TriangleRegion)region;
        // draw with context.Canvas.DrawPath(...), colours from context.Style
    }
}
```

Read colours from `context.Style`, not `region.Style`, so a `StyleFormatter` can restyle your shape too. You always get your own region instance, so the cast is safe.

**3. Plug it in**

```csharp
var types = new RegionTypeRegistry().RegisterBuiltInTypes();
types.Register(new TriangleFactory());

var renders = new RegionRenderRegistry().RegisterBuiltInRenderers();
renders.Register(new TriangleRenderer());

var editor = new RegionEditorControl(controller, new RegionOverlayRenderer(renders));
controller.RegionTypeRegistry = types;
controller.ActiveDrawTypeId = TriangleRegion.TriangleTypeId;
```

That's it, no library changes needed.

## A new decoration

Decorations are little extras you attach to a shape, like an arrow or a badge.

1. Make a class with `IDecoration`
2. Make a factory and a renderer
3. Register both, same as above

You can put two badges on one `LineRegion` to get independent arrows at each end. The line itself doesn't need to know anything about arrows.

## Configuration object

`AmbitConfiguration` bundles a registry (built-ins pre-registered) and the default draw style. There is no global state; each instance is independent.

```csharp
var config = new AmbitConfiguration()
    .RegisterRegionType(new CircleRegionFactory())
    .ConfigureDefaultStyle(s => s.With(strokeColorHex: "#F97316"));

controller.RegionTypeRegistry = config.Registry;
controller.DefaultDrawStyle = config.DefaultRegionStyle;
```
