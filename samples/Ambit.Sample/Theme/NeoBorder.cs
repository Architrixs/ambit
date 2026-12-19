using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ambit.Sample.Theme;

/// <summary>
/// A border for the neobrutalist look: background, a uniform ink edge, rounded corners and a hard shadow (a solid
/// ink copy of its shape, offset <see cref="Shadow"/> DIPs down and right).
/// </summary>
/// <remarks>
/// Not Border.BoxShadow: Avalonia's Skia backend applies the shadow offset in device pixels, so a 4px shadow
/// shrinks to 2px at 200% scaling and the cards look clipped at one corner. Border.Render is sealed, hence a
/// Decorator. Only uniform border thickness is drawn (the left edge's width is used).
/// </remarks>
public class NeoBorder : Decorator
{
    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<NeoBorder>();
    public static readonly StyledProperty<IBrush?> BorderBrushProperty = Border.BorderBrushProperty.AddOwner<NeoBorder>();
    public static readonly StyledProperty<Thickness> BorderThicknessProperty = Border.BorderThicknessProperty.AddOwner<NeoBorder>();
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty = Border.CornerRadiusProperty.AddOwner<NeoBorder>();
    public static readonly StyledProperty<double> ShadowProperty = AvaloniaProperty.Register<NeoBorder, double>(nameof(Shadow));

    static NeoBorder()
    {
        AffectsRender<NeoBorder>(BackgroundProperty, BorderBrushProperty, BorderThicknessProperty, CornerRadiusProperty, ShadowProperty);
        AffectsMeasure<NeoBorder>(BorderThicknessProperty);
    }

    public IBrush? Background { get => GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    public IBrush? BorderBrush { get => GetValue(BorderBrushProperty); set => SetValue(BorderBrushProperty, value); }
    public Thickness BorderThickness { get => GetValue(BorderThicknessProperty); set => SetValue(BorderThicknessProperty, value); }
    public CornerRadius CornerRadius { get => GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }

    /// <summary>The shadow offset in DIPs; 0 draws none.</summary>
    public double Shadow { get => GetValue(ShadowProperty); set => SetValue(ShadowProperty, value); }

    protected override Size MeasureOverride(Size availableSize) =>
        LayoutHelper.MeasureChild(Child, availableSize, Padding, BorderThickness);

    protected override Size ArrangeOverride(Size finalSize) =>
        LayoutHelper.ArrangeChild(Child, finalSize, Padding, BorderThickness);

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        var radius = CornerRadius;
        var shadow = Shadow;
        if (shadow > 0)
        {
            context.DrawRectangle(Tokens.Ink, null, new RoundedRect(bounds.Translate(new Vector(shadow, shadow)), radius));
        }

        var thickness = BorderThickness.Left;
        if (thickness <= 0 || BorderBrush is null)
        {
            if (Background is not null) context.DrawRectangle(Background, null, new RoundedRect(bounds, radius));
            return;
        }

        // Stroke along the centre line of the edge so the outside lands exactly on the bounds.
        var half = thickness / 2;
        var inner = new CornerRadius(
            System.Math.Max(0, radius.TopLeft - half), System.Math.Max(0, radius.TopRight - half),
            System.Math.Max(0, radius.BottomRight - half), System.Math.Max(0, radius.BottomLeft - half));
        context.DrawRectangle(Background, new Pen(BorderBrush, thickness), new RoundedRect(bounds.Deflate(half), inner));
    }
}
