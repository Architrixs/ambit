using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace Ambit.Sample.Theme;

/// <summary>
/// Small hand-drawn glyphs on an 18×18 grid, stroked in ink. Shapes are geometric on purpose: they match the
/// shapes the editor draws rather than borrowing a generic icon font.
/// </summary>
public static class Icons
{
    // Stroked outlines (Fill stays empty).
    private static readonly Dictionary<string, string> Strokes = new()
    {
        ["select"] = "M4.5,2.5 L4.5,14.5 L7.8,11.4 L10.2,16 L12.4,15 L10,10.4 L14.5,10.4 Z",
        ["rectangle"] = "M2.5,4 H15.5 V14 H2.5 Z",
        ["ellipse"] = "M2,9 A7,5.2 0 1 1 16,9 A7,5.2 0 1 1 2,9 Z",
        ["polygon"] = "M9,2.2 L15.8,7 L13.2,15.3 L4.8,15.3 L2.2,7 Z",
        ["polyline"] = "M2,14.5 L6,5.5 L11,12 L16,3.5",
        ["line"] = "M3,15 L15,3",
        ["point"] = "M9,4 A5,5 0 1 1 9,14 A5,5 0 1 1 9,4 Z",
        ["arrow"] = "M3,15.5 Q3.5,5 14.5,4 M10.5,1.2 L14.5,4 L11.2,7.6",
        ["text"] = "M3,3.5 H15 M9,3.5 V15.5 M6.2,15.5 H11.8",
        ["circle"] = "M9,2 A7,7 0 1 1 9,16 A7,7 0 1 1 9,2 Z M9,9 L16,9",
        ["undo"] = "M6.5,3.5 L2.5,7.5 L6.5,11.5 M2.5,7.5 H11 A4.5,4.5 0 0 1 11,16.5 H7",
        ["redo"] = "M11.5,3.5 L15.5,7.5 L11.5,11.5 M15.5,7.5 H7 A4.5,4.5 0 0 0 7,16.5 H11",
        ["group"] = "M1.5,1.5 H16.5 V16.5 H1.5 Z M4.5,4.5 H10 V10 H4.5 Z M8,8 H13.5 V13.5 H8 Z",
        ["ungroup"] = "M2,2 H9 V9 H2 Z M9,9 H16 V16 H9 Z",
        ["delete"] = "M2.5,4.5 H15.5 M7,4.5 V2.5 H11 V4.5 M4.5,4.5 L5.5,16 H12.5 L13.5,4.5 M7.5,7.5 V13 M10.5,7.5 V13",
        ["fit"] = "M2,6.5 V2 H6.5 M11.5,2 H16 V6.5 M16,11.5 V16 H11.5 M6.5,16 H2 V11.5",
        ["export"] = "M9,12 V2.5 M5,6.5 L9,2.5 L13,6.5 M2.5,11 V15.5 H15.5 V11",
        ["import"] = "M9,2.5 V12 M5,8 L9,12 L13,8 M2.5,11 V15.5 H15.5 V11",
        ["eye"] = "M1.5,9 Q9,1 16.5,9 Q9,17 1.5,9 Z M9,6.5 A2.5,2.5 0 1 1 9,11.5 A2.5,2.5 0 1 1 9,6.5 Z",
        ["eye-off"] = "M1.5,9 Q9,1 16.5,9 Q9,17 1.5,9 Z M3,15.5 L15,2.5",
        ["link"] = "M7.5,10.5 L10.5,7.5 M6,8.5 L4,10.5 A2.8,2.8 0 0 0 7.5,14 L9.5,12 M12,9.5 L14,7.5 A2.8,2.8 0 0 0 10.5,4 L8.5,6",
        ["keyboard"] = "M1.5,4.5 H16.5 V13.5 H1.5 Z M4,7.5 H5 M7,7.5 H8 M10,7.5 H11 M13,7.5 H14 M5,10.5 H13",
        ["play"] = "M5,3 L14.5,9 L5,15 Z",
        ["clear"] = "M3,3 L15,15 M15,3 L3,15",
        ["copy"] = "M6,6 H15.5 V15.5 H6 Z M3,12 V2.5 H12",
        ["minimize"] = "M4,9.5 H14",
        ["maximize"] = "M4,4 H14 V14 H4 Z",
        ["restore"] = "M4,7 H11 V14 H4 Z M7,7 V4 H14 V11 H11",
        ["grid"] = "M2.5,2.5 H15.5 V15.5 H2.5 Z M2.5,6.8 H15.5 M2.5,11.2 H15.5 M6.8,2.5 V15.5 M11.2,2.5 V15.5",
        ["zoom"] = "M7.5,2.5 A5,5 0 1 1 7.5,12.5 A5,5 0 1 1 7.5,2.5 Z M11.2,11.2 L15.5,15.5 M5.2,7.5 H9.8 M7.5,5.2 V9.8",
        ["document"] = "M4,1.5 H10.5 L14.5,5.5 V16.5 H4 Z M10.5,1.5 V5.5 H14.5 M6.5,9 H12 M6.5,11.5 H12 M6.5,14 H10",
        ["highlight"] = "M2,15.5 H16 M4,12.5 L9.5,3 L13.5,5.3 L8,14.8 Z",
        ["redact"] = "M2,3.5 H16 M2,14.5 H16 M2.5,6.5 H15.5 V11.5 H2.5 Z",
        ["prev"] = "M11.5,3.5 L6,9 L11.5,14.5",
        ["next"] = "M6.5,3.5 L12,9 L6.5,14.5",
        ["open"] = "M1.5,15.5 V3 H6.5 L8.5,5 H15 V8 M1.5,15.5 L4.5,8 H16.5 L13.5,15.5 Z",
        ["image"] = "M2,3 H16 V15 H2 Z M2,12.5 L6.5,8 L10,11.5 L12,9.5 L16,13 M12.2,5.2 A1.3,1.3 0 1 1 12.2,7.8 A1.3,1.3 0 1 1 12.2,5.2 Z",
    };

    // Glyphs that look better partly filled.
    private static readonly HashSet<string> Filled = new() { "point", "play", "highlight" };

    /// <summary>Gets whether a glyph exists for <paramref name="key"/>.</summary>
    public static bool Has(string key) => Strokes.ContainsKey(key);

    /// <summary>Creates an 18×18 glyph.</summary>
    public static Control Create(string key, double size = 18, IBrush? brush = null)
    {
        var ink = brush ?? Tokens.Ink;
        var data = Strokes.TryGetValue(key, out var d) ? d : Strokes["rectangle"];
        var canvas = new Canvas { Width = 18, Height = 18 };
        canvas.Children.Add(new global::Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(data),
            Stroke = ink,
            StrokeThickness = 1.8,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Fill = Filled.Contains(key) ? Tokens.Accent : null,
        });
        if (key == "point")
        {
            canvas.Children.Add(new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M9,7.6 A1.4,1.4 0 1 1 9,10.4 A1.4,1.4 0 1 1 9,7.6 Z"), Fill = ink });
        }
        else if (key == "redact")
        {
            canvas.Children.Add(new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M2.5,6.5 H15.5 V11.5 H2.5 Z"), Fill = ink });
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Child = canvas,
            IsHitTestVisible = false,
        };
    }
}
