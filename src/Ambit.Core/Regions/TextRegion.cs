namespace Ambit;

/// <summary>
/// A free-standing text note. It behaves like a shape: the font size is a fraction of the content height, so the text
/// scales with zoom and image size. Move it by dragging its body; drag the right-edge handle to set the wrap width.
/// Text colour comes from <see cref="RegionStyle.LabelStyle"/> when set, otherwise from the stroke colour.
/// </summary>
public sealed class TextRegion : RegionBase, ITextLayoutAware
{
    /// <summary>The built-in type identifier for text regions.</summary>
    public const string TextTypeId = "text";

    /// <summary>The default font size, as a fraction of the content height.</summary>
    public const double DefaultFontSize = 0.035;

    private const double MinMaxWidth = 0.02;

    private NormalizedPoint _anchor;
    private string _text;
    private double _fontSize;
    private double? _maxWidth;
    private ITextMeasurer _measurer = new EstimatingTextMeasurer();
    private double _aspectRatio = 1d;
    private TextLayout? _layout;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextRegion"/> class.
    /// </summary>
    /// <param name="anchor">The top-left corner of the text block.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="style">The persisted region style.</param>
    /// <param name="fontSize">The font size as a fraction of the content height.</param>
    /// <param name="maxWidth">The wrap width as a fraction of the content width, or <see langword="null"/> for no wrapping.</param>
    /// <param name="id">The optional region identifier.</param>
    /// <param name="decorations">The optional attached decorations.</param>
    /// <param name="label">The optional region label.</param>
    /// <param name="groupId">The optional group identifier.</param>
    public TextRegion(
        NormalizedPoint anchor,
        string text,
        RegionStyle style,
        double fontSize = DefaultFontSize,
        double? maxWidth = null,
        Guid? id = null,
        IEnumerable<IDecoration>? decorations = null,
        string? label = null,
        Guid? groupId = null)
        : base(id, style, label, decorations, groupId)
    {
        ArgumentNullException.ThrowIfNull(text);
        ValidateFontSize(fontSize);
        ValidateMaxWidth(maxWidth);
        _anchor = anchor;
        _text = text;
        _fontSize = fontSize;
        _maxWidth = maxWidth;
    }

    /// <summary>Gets the top-left corner of the text block.</summary>
    public NormalizedPoint Anchor => _anchor;

    /// <summary>Gets or sets the text. Changing it bumps <see cref="RegionBase.Revision"/>.</summary>
    public string Text
    {
        get => _text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_text == value) return;
            _text = value;
            Invalidate();
        }
    }

    /// <summary>Gets or sets the font size as a fraction of the content height.</summary>
    public double FontSize
    {
        get => _fontSize;
        set
        {
            ValidateFontSize(value);
            if (_fontSize == value) return;
            _fontSize = value;
            Invalidate();
        }
    }

    /// <summary>Gets or sets the wrap width as a fraction of the content width; <see langword="null"/> means no wrapping.</summary>
    public double? MaxWidth
    {
        get => _maxWidth;
        set
        {
            ValidateMaxWidth(value);
            if (_maxWidth == value) return;
            _maxWidth = value;
            Invalidate();
        }
    }

    /// <summary>Gets the text colour: the label style's text colour when present, otherwise the stroke colour.</summary>
    public string TextColorHex => Style.LabelStyle?.TextColorHex ?? Style.StrokeColorHex;

    /// <summary>Gets the optional background colour, taken from the label style.</summary>
    public string? BackgroundColorHex => Style.LabelStyle?.BackgroundColorHex;

    /// <inheritdoc />
    public override string TypeId => TextTypeId;

    /// <inheritdoc />
    public override IReadOnlyList<NormalizedPoint> Vertices => [_anchor];

    /// <inheritdoc />
    public override NormalizedBounds Bounds
    {
        get
        {
            var layout = GetLayout();
            return new NormalizedBounds(
                _anchor.X,
                _anchor.Y,
                _anchor.X + layout.Width * _fontSize / _aspectRatio,
                _anchor.Y + layout.Height * _fontSize);
        }
    }

    /// <inheritdoc />
    public override double Area
    {
        get
        {
            var bounds = Bounds;
            return bounds.Width * bounds.Height;
        }
    }

    /// <summary>
    /// Gets the wrapped lines and their size in em units, using the current layout context.
    /// </summary>
    /// <returns>The layout.</returns>
    public TextLayout GetLayout() => _layout ??= _measurer.Measure(_text, WrapWidthEm());

    /// <inheritdoc />
    public void SetLayoutContext(ITextMeasurer measurer, double contentAspectRatio)
    {
        ArgumentNullException.ThrowIfNull(measurer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(contentAspectRatio);
        if (ReferenceEquals(_measurer, measurer) && _aspectRatio == contentAspectRatio) return;

        var before = Bounds;
        _measurer = measurer;
        _aspectRatio = contentAspectRatio;
        _layout = null;
        if (Bounds != before) Touch();
    }

    /// <inheritdoc />
    public override IReadOnlyList<RegionHandle> GetHandles()
    {
        var bounds = Bounds;
        var right = _maxWidth is { } wrap ? _anchor.X + wrap : bounds.Right;
        return [new RegionHandle(0, new NormalizedPoint(right, bounds.Top + bounds.Height / 2d), "edge")];
    }

    /// <inheritdoc />
    public override bool HitTestBody(NormalizedPoint point, double toleranceNormalized)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(toleranceNormalized);
        var b = Bounds;
        return point.X >= b.Left - toleranceNormalized && point.X <= b.Right + toleranceNormalized
            && point.Y >= b.Top - toleranceNormalized && point.Y <= b.Bottom + toleranceNormalized;
    }

    /// <inheritdoc />
    public override void MoveHandle(int handleIndex, NormalizedPoint newPosition)
    {
        if (handleIndex != 0) throw new ArgumentOutOfRangeException(nameof(handleIndex));
        MaxWidth = Math.Clamp(newPosition.X - _anchor.X, MinMaxWidth, Math.Max(MinMaxWidth, 1d - _anchor.X));
    }

    /// <inheritdoc />
    public override void Translate(NormalizedVector delta)
    {
        _anchor = new NormalizedPoint(
            Math.Clamp(_anchor.X + delta.Dx, 0d, 1d),
            Math.Clamp(_anchor.Y + delta.Dy, 0d, 1d));
        Touch();
    }

    private double WrapWidthEm() =>
        _maxWidth is { } wrap ? wrap * _aspectRatio / _fontSize : double.PositiveInfinity;

    private void Invalidate()
    {
        _layout = null;
        Touch();
    }

    private static void ValidateFontSize(double fontSize)
    {
        if (!(fontSize > 0d) || double.IsInfinity(fontSize))
            throw new ArgumentOutOfRangeException(nameof(fontSize), "Font size must be a positive, finite fraction of the content height.");
    }

    private static void ValidateMaxWidth(double? maxWidth)
    {
        if (maxWidth is { } value && (!(value > 0d) || double.IsInfinity(value)))
            throw new ArgumentOutOfRangeException(nameof(maxWidth), "Max width must be positive and finite, or null.");
    }
}
