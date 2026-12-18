namespace Ambit;

/// <summary>
/// Event data for <see cref="RegionEditController.TextEditRequested"/>.
/// </summary>
public sealed class TextEditRequestedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TextEditRequestedEventArgs"/> class.
    /// </summary>
    /// <param name="regionId">The region to edit.</param>
    /// <param name="currentText">The text to start from.</param>
    /// <param name="bounds">The region's normalized bounds, for placing an editor over it.</param>
    /// <param name="isLabel"><see langword="true"/> when the text is the region's label rather than a text note's content.</param>
    public TextEditRequestedEventArgs(Guid regionId, string currentText, NormalizedBounds bounds, bool isLabel = false)
    {
        RegionId = regionId;
        CurrentText = currentText;
        Bounds = bounds;
        IsLabel = isLabel;
    }

    /// <summary>Gets the region to edit.</summary>
    public Guid RegionId { get; }

    /// <summary>Gets the text to start from.</summary>
    public string CurrentText { get; }

    /// <summary>Gets the region's normalized bounds.</summary>
    public NormalizedBounds Bounds { get; }

    /// <summary>Gets a value indicating whether the text is a region label rather than a text note's content.</summary>
    public bool IsLabel { get; }
}

public sealed partial class RegionEditController
{
    private ITextMeasurer _textMeasurer = new EstimatingTextMeasurer();
    private double _contentAspectRatio = 1d;

    /// <summary>
    /// Raised when the user should type new text: after a text note is placed, on double-tap of a text note, or from
    /// <see cref="BeginTextEdit"/>. The host shows an editor and calls <see cref="CommitText"/> when done.
    /// </summary>
    public event EventHandler<TextEditRequestedEventArgs>? TextEditRequested;

    /// <summary>
    /// Gets or sets the measurer text regions use to compute their bounds. Defaults to an <see cref="EstimatingTextMeasurer"/>.
    /// </summary>
    public ITextMeasurer TextMeasurer
    {
        get => _textMeasurer;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _textMeasurer = value;
            ApplyTextLayoutContext();
            RefreshAttachments();
            OnRenderStateChanged();
        }
    }

    /// <summary>
    /// Gets or sets the content's width divided by its height, used to convert text size into normalized bounds.
    /// The Avalonia editor keeps it up to date from the viewer; set it yourself when driving the controller headless.
    /// </summary>
    public double ContentAspectRatio
    {
        get => _contentAspectRatio;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (_contentAspectRatio == value) return;
            _contentAspectRatio = value;
            ApplyTextLayoutContext();
            RefreshAttachments();
            OnRenderStateChanged();
        }
    }

    /// <summary>
    /// Asks the host to edit the selected region's text: a text note's content, or any other region's label.
    /// </summary>
    /// <returns><see langword="true"/> if an edit was requested.</returns>
    public bool BeginTextEdit()
    {
        if (SelectedRegionId is not { } id) return false;
        var region = _regions.Find(r => r.Id == id);
        return region is not null && RequestTextEdit(region);
    }

    /// <summary>
    /// Applies edited text: sets a text note's content (an empty result deletes the note), or sets another region's label.
    /// </summary>
    /// <param name="regionId">The region being edited.</param>
    /// <param name="text">The new text; <see langword="null"/> or empty clears a label or deletes a text note.</param>
    /// <returns><see langword="true"/> if something changed.</returns>
    public bool CommitText(Guid regionId, string? text)
    {
        var region = _regions.Find(r => r.Id == regionId);
        if (region is null) return false;

        if (region is TextRegion note)
        {
            if (string.IsNullOrEmpty(text))
            {
                _selection.Select(note.Id, additive: false);
                return DeleteSelected();
            }

            if (note.Text == text) return false;
            note.Text = text;
        }
        else
        {
            var label = string.IsNullOrEmpty(text) ? null : text;
            if (region.Label == label || !region.TrySetLabel(label)) return false;
        }

        InBatch(() =>
        {
            OnRegionsChanged(RegionsChangeKind.Modified, regionId);
            RefreshAttachments(); // a longer note moves its edge, so attached arrows must follow
        });
        OnRenderStateChanged();
        return true;
    }

    private bool RequestTextEdit(IEditableRegion region)
    {
        if (TextEditRequested is null) return false;
        var isNote = region is TextRegion;
        if (!isNote && !region.TrySetLabel(region.Label)) return false;
        var current = region is TextRegion note ? note.Text : region.Label ?? string.Empty;
        TextEditRequested.Invoke(this, new TextEditRequestedEventArgs(region.Id, current, region.Bounds, isLabel: !isNote));
        return true;
    }

    // Double-tap on a text note edits it; returns true when the gesture was consumed.
    private bool TryRequestTextEditAt(ControlPoint controlPoint, PointerKind kind)
    {
        if (_drawing is not null || ActiveDrawTypeId is not null) return false;
        var hit = HitTest(controlPoint, kind);
        if (hit.Kind != HitTestKind.Body || hit.Region is not TextRegion note) return false;
        Select(note.Id);
        return RequestTextEdit(note);
    }

    // Hands the measurer and aspect ratio to every text-aware region.
    private void ApplyTextLayoutContext()
    {
        foreach (var region in _regions)
        {
            if (region is ITextLayoutAware aware) aware.SetLayoutContext(_textMeasurer, _contentAspectRatio);
        }
    }

    // Runs after RegionsChanged: a freshly placed text note immediately asks to be typed into.
    private void AfterRegionsChanged(RegionsChangeKind kind, Guid[] ids)
    {
        if (kind != RegionsChangeKind.Added || ids.Length != 1) return;
        if (_regions.Find(r => r.Id == ids[0]) is TextRegion note) RequestTextEdit(note);
    }
}
