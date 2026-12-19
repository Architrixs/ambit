# Saving and loading

Ambit doesn't pick a format for you. It gives you plain DTOs you can save however you want.

## The DTOs

- `RegionDto`, type, points, style, label, decorations
- `DecorationDto`, type, anchor, properties

`RegionDto` also carries `GroupId` and a `SchemaVersion` (currently 2). Old data without a version still loads.

## Save and load

```csharp
using Ambit;

var registry = new RegionTypeRegistry().RegisterBuiltInTypes();

// Save
var dtos = controller.Regions.Select(r => registry.ToDto(r)).ToList();
var json = JsonSerializer.Serialize(dtos, AmbitJsonContext.Default.ListRegionDto);

// Load
var loaded = JsonSerializer.Deserialize(json, AmbitJsonContext.Default.ListRegionDto)!;
var regions = loaded.Select(dto => registry.CreateRegion(dto));
controller.SetRegions(regions);
```

## Custom shapes

If you added your own shape (like `CircleRegion`), add its factory before saving/loading:

```csharp
registry.Register(new CircleRegionFactory());
```

Points (`NormalizedPoint`) serialize fine with `System.Text.Json`, no custom converter needed. Pass `AmbitJsonContext` like above and it also works in trimmed and AOT builds, like the browser, where reflection-based JSON is switched off.

That's it, the same registry you use for drawing is used for saving.
