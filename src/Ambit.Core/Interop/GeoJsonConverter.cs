using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Ambit;

/// <summary>
/// Converts regions to and from GeoJSON. The coordinates are image coordinates (normalized, or pixels when
/// <see cref="GeoJsonOptions.ImageWidth"/> and <see cref="GeoJsonOptions.ImageHeight"/> are set), not geographic ones.
/// </summary>
public static class GeoJsonConverter
{
    private const int EllipseSegments = 64;
    private const string LockAspectRatioKey = "lockAspectRatio";

    /// <summary>
    /// Exports regions as a GeoJSON FeatureCollection.
    /// </summary>
    /// <param name="regions">The regions to export.</param>
    /// <param name="options">Optional export options.</param>
    /// <returns>The GeoJSON text.</returns>
    public static string ToGeoJson(IEnumerable<IRegion> regions, GeoJsonOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(regions);
        options ??= new GeoJsonOptions();
        var scale = Scale.From(options);

        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            w.WriteString("type", "FeatureCollection");
            w.WriteStartArray("features");
            foreach (var region in regions)
            {
                ArgumentNullException.ThrowIfNull(region);
                WriteFeature(w, region, options, scale);
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Imports GeoJSON (a FeatureCollection, or a single Feature) as region DTOs.
    /// </summary>
    /// <param name="json">The GeoJSON text.</param>
    /// <param name="registry">
    /// Optional registry. When given, a feature whose <c>ambitType</c> it does not know is imported by its geometry
    /// instead; when <see langword="null"/>, any <c>ambitType</c> is trusted.
    /// </param>
    /// <param name="options">Optional import options; use the same sizes the data was exported with.</param>
    /// <returns>The DTOs and the number of skipped features.</returns>
    /// <exception cref="ArgumentException"><paramref name="json"/> is empty.</exception>
    /// <exception cref="JsonException">The text is not valid JSON, or not a FeatureCollection or Feature.</exception>
    public static GeoJsonImportResult FromGeoJson(string json, IRegionTypeRegistry? registry = null, GeoJsonOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        options ??= new GeoJsonOptions();
        var scale = Scale.From(options);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var type = root.ValueKind == JsonValueKind.Object ? GetString(root, "type") : null;

        var regions = new List<RegionDto>();
        var skipped = 0;
        switch (type)
        {
            case "FeatureCollection":
                if (!root.TryGetProperty("features", out var features) || features.ValueKind != JsonValueKind.Array)
                {
                    throw new JsonException("GeoJSON FeatureCollection has no 'features' array.");
                }

                foreach (var feature in features.EnumerateArray())
                {
                    Import(feature, registry, options, scale, regions, ref skipped);
                }

                break;
            case "Feature":
                Import(root, registry, options, scale, regions, ref skipped);
                break;
            default:
                throw new JsonException("GeoJSON must be a FeatureCollection or a Feature.");
        }

        return new GeoJsonImportResult(regions, skipped);
    }

    // ---- export ----

    private static void WriteFeature(Utf8JsonWriter w, IRegion region, GeoJsonOptions options, Scale scale)
    {
        w.WriteStartObject();
        w.WriteString("type", "Feature");

        var reversed = false;
        w.WritePropertyName("geometry");
        w.WriteStartObject();
        switch (region)
        {
            case PointRegion or TextRegion:
                w.WriteString("type", "Point");
                w.WritePropertyName("coordinates");
                WritePosition(w, region.Vertices[0], scale);
                break;
            case RectangleRegion or EllipseRegion:
                var b = GeometryUtilities.GetBounds(region.Vertices);
                var ring = region is RectangleRegion
                    ? new[] { new NormalizedPoint(b.Left, b.Top), new NormalizedPoint(b.Right, b.Top), new NormalizedPoint(b.Right, b.Bottom), new NormalizedPoint(b.Left, b.Bottom) }
                    : EllipseRing(b);
                WritePolygon(w, ring, scale, ref reversed);
                break;
            default:
                var path = region.PathPoints;
                if (path.Count == 1)
                {
                    w.WriteString("type", "Point");
                    w.WritePropertyName("coordinates");
                    WritePosition(w, path[0], scale);
                }
                else if (region.IsOpenPath)
                {
                    w.WriteString("type", "LineString");
                    w.WritePropertyName("coordinates");
                    w.WriteStartArray();
                    foreach (var p in path) WritePosition(w, p, scale);
                    w.WriteEndArray();
                }
                else
                {
                    WritePolygon(w, path, scale, ref reversed);
                }

                break;
        }

        w.WriteEndObject();

        w.WriteStartObject("properties");
        w.WriteString("ambitId", region.Id);
        w.WriteString("ambitType", region.TypeId);
        if (region.Label is { } label) w.WriteString("label", label);
        if (region.GroupId is { } group) w.WriteString("groupId", group);
        if (reversed) w.WriteBoolean("ambitReversed", true);

        switch (region)
        {
            case RectangleRegion rect:
                w.WriteBoolean(LockAspectRatioKey, rect.LockAspectRatio);
                break;
            case EllipseRegion ellipse:
                w.WriteBoolean(LockAspectRatioKey, ellipse.LockAspectRatio);
                break;
            case ArrowRegion arrow:
                WritePositionProperty(w, "arrowStart", arrow.Start, scale);
                WritePositionProperty(w, "arrowControl", arrow.Control, scale);
                WritePositionProperty(w, "arrowEnd", arrow.End, scale);
                if (arrow.TailAttachedRegionId is { } attached) w.WriteString("tailAttachedRegionId", attached);
                w.WriteNumber("tailGap", arrow.TailGap);
                break;
            case TextRegion text:
                w.WriteString("text", text.Text);
                w.WriteNumber("fontSize", text.FontSize);
                if (text.MaxWidth is { } maxWidth) w.WriteNumber("maxWidth", maxWidth);
                break;
        }

        if (options.IncludeStyle) WriteStyle(w, region.Style);
        w.WriteEndObject();

        w.WriteEndObject();
    }

    private static NormalizedPoint[] EllipseRing(NormalizedBounds b)
    {
        var cx = (b.Left + b.Right) / 2d;
        var cy = (b.Top + b.Bottom) / 2d;
        var rx = b.Width / 2d;
        var ry = b.Height / 2d;
        var ring = new NormalizedPoint[EllipseSegments];
        for (var i = 0; i < EllipseSegments; i++)
        {
            var angle = 2d * Math.PI * i / EllipseSegments;
            ring[i] = new NormalizedPoint(cx + rx * Math.Cos(angle), cy + ry * Math.Sin(angle));
        }

        return ring;
    }

    private static void WritePolygon(Utf8JsonWriter w, IReadOnlyList<NormalizedPoint> points, Scale scale, ref bool reversed)
    {
        // Counter-clockwise exterior as written (positive shoelace sum over the emitted numbers).
        var area = 0d;
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var c = points[(i + 1) % points.Count];
            area += a.X * c.Y - c.X * a.Y;
        }

        reversed = area < 0d;
        w.WriteString("type", "Polygon");
        w.WritePropertyName("coordinates");
        w.WriteStartArray();
        w.WriteStartArray();
        for (var i = 0; i < points.Count; i++)
        {
            WritePosition(w, points[reversed ? points.Count - 1 - i : i], scale);
        }

        WritePosition(w, points[reversed ? points.Count - 1 : 0], scale);
        w.WriteEndArray();
        w.WriteEndArray();
    }

    private static void WritePosition(Utf8JsonWriter w, NormalizedPoint p, Scale scale)
    {
        w.WriteStartArray();
        w.WriteNumberValue(p.X * scale.X);
        w.WriteNumberValue(p.Y * scale.Y);
        w.WriteEndArray();
    }

    private static void WritePositionProperty(Utf8JsonWriter w, string name, NormalizedPoint p, Scale scale)
    {
        w.WritePropertyName(name);
        WritePosition(w, p, scale);
    }

    private static void WriteStyle(Utf8JsonWriter w, RegionStyle style)
    {
        w.WriteStartObject("style");
        w.WriteString("stroke", style.StrokeColorHex);
        w.WriteNumber("thickness", style.StrokeThickness);
        if (style.FillColorHex is { } fill) w.WriteString("fill", fill);
        w.WriteNumber("fillOpacity", style.FillOpacity);
        w.WriteEndObject();
    }

    // ---- import ----

    private static void Import(JsonElement feature, IRegionTypeRegistry? registry, GeoJsonOptions options, Scale scale, List<RegionDto> output, ref int skipped)
    {
        var dto = TryImport(feature, registry, options, scale);
        if (dto is null) skipped++;
        else output.Add(dto);
    }

    private static RegionDto? TryImport(JsonElement feature, IRegionTypeRegistry? registry, GeoJsonOptions options, Scale scale)
    {
        if (feature.ValueKind != JsonValueKind.Object || GetString(feature, "type") != "Feature") return null;
        if (!feature.TryGetProperty("geometry", out var geometry) || geometry.ValueKind != JsonValueKind.Object) return null;
        var geometryType = GetString(geometry, "type");
        if (geometryType is not ("Point" or "LineString" or "Polygon")) return null;
        if (!geometry.TryGetProperty("coordinates", out var coordinates)) return null;

        var props = feature.TryGetProperty("properties", out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
        var hasProps = props.ValueKind == JsonValueKind.Object;

        // Geometry to normalized points; a Polygon yields its exterior ring without the closing vertex.
        List<NormalizedPoint>? points = geometryType switch
        {
            "Point" => TryPosition(coordinates, scale, out var single) ? [single] : null,
            "LineString" => TryPositions(coordinates, scale),
            _ => TryRing(coordinates, scale),
        };
        if (points is null) return null;

        var ambitType = hasProps ? GetString(props, "ambitType") : null;
        if (ambitType is not null && registry is not null && !IsRegistered(registry, ambitType)) ambitType = null;

        var typeId = ambitType ?? geometryType switch
        {
            "Point" => PointRegion.PointTypeId,
            "LineString" => PolylineRegion.PolylineTypeId,
            _ => PolygonRegion.PolygonTypeId,
        };

        var extra = new Dictionary<string, string?>();
        IReadOnlyList<NormalizedPoint> vertices = points;
        if (ambitType is not null)
        {
            var mapped = MapAmbitGeometry(ambitType, geometryType, points, hasProps ? props : default, scale, extra);
            if (mapped is null) return null;
            vertices = mapped;
        }
        else if (!VertexCountOk(geometryType, points.Count))
        {
            return null;
        }

        var style = options.IncludeStyle && hasProps && props.TryGetProperty("style", out var s) && s.ValueKind == JsonValueKind.Object
            ? ReadStyle(s)
            : RegionStyle.Default;

        return new RegionDto
        {
            Id = hasProps && Guid.TryParse(GetString(props, "ambitId"), out var id) ? id : Guid.NewGuid(),
            TypeId = typeId,
            Vertices = vertices,
            Style = style,
            Label = hasProps ? GetString(props, "label") : null,
            GroupId = hasProps && Guid.TryParse(GetString(props, "groupId"), out var gid) ? gid : null,
            SchemaVersion = RegionDto.CurrentSchemaVersion,
            Properties = extra,
        };
    }

    private static bool VertexCountOk(string geometryType, int count) => geometryType switch
    {
        "Point" => count == 1,
        "LineString" => count >= 2,
        _ => count >= 3,
    };

    private static List<NormalizedPoint>? MapAmbitGeometry(
        string ambitType, string geometryType, List<NormalizedPoint> points, JsonElement props, Scale scale, Dictionary<string, string?> extra)
    {
        var hasProps = props.ValueKind == JsonValueKind.Object;
        switch (ambitType)
        {
            case PointRegion.PointTypeId:
                return geometryType == "Point" ? points : null;

            case TextRegion.TextTypeId:
                if (geometryType != "Point") return null;
                extra["text"] = hasProps ? GetString(props, "text") ?? string.Empty : string.Empty;
                CopyNumber(props, "fontSize", extra);
                CopyNumber(props, "maxWidth", extra);
                return points;

            case LineRegion.LineTypeId:
                return geometryType == "LineString" && points.Count == 2 ? points : null;

            case PolylineRegion.PolylineTypeId:
                return geometryType == "LineString" && points.Count >= 2 ? points : null;

            case PolygonRegion.PolygonTypeId:
                if (geometryType != "Polygon" || points.Count < 3) return null;
                if (hasProps && props.TryGetProperty("ambitReversed", out var rev) && rev.ValueKind == JsonValueKind.True)
                {
                    points.Reverse();
                }

                return points;

            case RectangleRegion.RectangleTypeId:
            case EllipseRegion.EllipseTypeId:
                if (geometryType != "Polygon" || points.Count < 3) return null;
                CopyBool(props, LockAspectRatioKey, extra);
                var b = GeometryUtilities.GetBounds(points);
                return [new NormalizedPoint(b.Left, b.Top), new NormalizedPoint(b.Right, b.Bottom)];

            case ArrowRegion.ArrowTypeId:
                if (!hasProps
                    || !TryPositionProperty(props, "arrowStart", scale, out var start)
                    || !TryPositionProperty(props, "arrowControl", scale, out var control)
                    || !TryPositionProperty(props, "arrowEnd", scale, out var end))
                {
                    return null;
                }

                if (GetString(props, "tailAttachedRegionId") is { } attached) extra["tailAttachedRegionId"] = attached;
                CopyNumber(props, "tailGap", extra);
                return [start, control, end];

            default:
                // A custom type: keep its geometry and let the host's factory decide.
                return VertexCountOk(geometryType, points.Count) ? points : null;
        }
    }

    private static bool IsRegistered(IRegionTypeRegistry registry, string typeId)
    {
        try
        {
            registry.GetRegionFactory(typeId);
            return true;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    private static List<NormalizedPoint>? TryPositions(JsonElement array, Scale scale)
    {
        if (array.ValueKind != JsonValueKind.Array) return null;
        var list = new List<NormalizedPoint>();
        foreach (var item in array.EnumerateArray())
        {
            if (!TryPosition(item, scale, out var point)) return null;
            list.Add(point);
        }

        return list;
    }

    private static List<NormalizedPoint>? TryRing(JsonElement rings, Scale scale)
    {
        if (rings.ValueKind != JsonValueKind.Array || rings.GetArrayLength() == 0) return null;
        var ring = TryPositions(rings[0], scale);
        if (ring is { Count: > 1 } && ring[0] == ring[^1]) ring.RemoveAt(ring.Count - 1);
        return ring;
    }

    private static bool TryPosition(JsonElement e, Scale scale, out NormalizedPoint point)
    {
        point = default;
        if (e.ValueKind != JsonValueKind.Array || e.GetArrayLength() < 2) return false;
        if (e[0].ValueKind != JsonValueKind.Number || e[1].ValueKind != JsonValueKind.Number) return false;
        var x = e[0].GetDouble() / scale.X;
        var y = e[1].GetDouble() / scale.Y;
        if (!double.IsFinite(x) || !double.IsFinite(y)) return false;
        point = new NormalizedPoint(x, y);
        return true;
    }

    private static bool TryPositionProperty(JsonElement props, string name, Scale scale, out NormalizedPoint point)
    {
        point = default;
        return props.TryGetProperty(name, out var e) && TryPosition(e, scale, out point);
    }

    private static RegionStyle ReadStyle(JsonElement s)
    {
        var defaults = RegionStyle.Default;
        return new RegionStyle
        {
            StrokeColorHex = GetString(s, "stroke") ?? defaults.StrokeColorHex,
            StrokeThickness = GetNumber(s, "thickness") ?? defaults.StrokeThickness,
            FillColorHex = s.TryGetProperty("fill", out _) ? GetString(s, "fill") : null,
            FillOpacity = GetNumber(s, "fillOpacity") ?? defaults.FillOpacity,
        };
    }

    private static string? GetString(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? GetNumber(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static void CopyNumber(JsonElement props, string name, Dictionary<string, string?> extra)
    {
        if (GetNumber(props, name) is { } n) extra[name] = n.ToString("R", CultureInfo.InvariantCulture);
    }

    private static void CopyBool(JsonElement props, string name, Dictionary<string, string?> extra)
    {
        if (props.ValueKind == JsonValueKind.Object && props.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            extra[name] = v.GetBoolean().ToString();
        }
    }

    private readonly record struct Scale(double X, double Y)
    {
        public static Scale From(GeoJsonOptions options)
        {
            if (options.ImageWidth is not { } w || options.ImageHeight is not { } h) return new Scale(1d, 1d);
            if (!(w > 0d) || !(h > 0d) || double.IsInfinity(w) || double.IsInfinity(h))
            {
                throw new ArgumentException("ImageWidth and ImageHeight must be positive and finite.", nameof(options));
            }

            return new Scale(w, h);
        }
    }
}
