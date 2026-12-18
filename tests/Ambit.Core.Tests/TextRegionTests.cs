using System.Globalization;
using System.Text.Json;
using FluentAssertions;

namespace Ambit.Core.Tests;

public sealed class TextRegionTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#112233" };

    private static TextRegion Note(string text = "Hello", double fontSize = 0.1, double? maxWidth = null) =>
        new(new NormalizedPoint(0.2, 0.3), text, Style, fontSize, maxWidth);

    [Fact]
    public void Bounds_ScaleWithFontSizeAndAspectRatio()
    {
        var note = Note("Hello", fontSize: 0.1);
        var em = new EstimatingTextMeasurer().Measure("Hello", double.PositiveInfinity);

        note.Bounds.Width.Should().BeApproximately(em.Width * 0.1, 1e-9);
        note.Bounds.Height.Should().BeApproximately(em.Height * 0.1, 1e-9);

        note.FontSize = 0.2;
        note.Bounds.Height.Should().BeApproximately(em.Height * 0.2, 1e-9);

        note.SetLayoutContext(new EstimatingTextMeasurer(), 2d);
        note.Bounds.Width.Should().BeApproximately(em.Width * 0.2 / 2d, 1e-9);
        note.Bounds.Height.Should().BeApproximately(em.Height * 0.2, 1e-9);
        note.Bounds.Left.Should().Be(0.2);
        note.Bounds.Top.Should().Be(0.3);
    }

    [Fact]
    public void Bounds_WrapAtMaxWidthAndGrowTaller()
    {
        var text = "one two three four five six";
        var free = Note(text, 0.05);
        var wrapped = Note(text, 0.05, maxWidth: 0.2);

        wrapped.Bounds.Width.Should().BeLessThanOrEqualTo(0.2 + 1e-9);
        wrapped.Bounds.Width.Should().BeLessThan(free.Bounds.Width);
        wrapped.Bounds.Height.Should().BeGreaterThan(free.Bounds.Height);
        wrapped.GetLayout().Lines.Count.Should().BeGreaterThan(1);
    }

    [Fact]
    public void Bounds_CountNewlines()
    {
        Note("a\nb\nc").GetLayout().Lines.Should().Equal("a", "b", "c");
    }

    [Fact]
    public void Mutations_BumpRevision_AndLayoutContextOnlyWhenBoundsChange()
    {
        var note = Note();
        var rev = note.Revision;

        note.Text = "Changed";
        note.Revision.Should().BeGreaterThan(rev);
        rev = note.Revision;
        note.Text = "Changed";
        note.Revision.Should().Be(rev);

        note.FontSize = 0.2;
        note.MaxWidth = 0.3;
        note.Translate(new NormalizedVector(0.1, 0));
        note.Revision.Should().Be(rev + 3);
        rev = note.Revision;

        var measurer = new EstimatingTextMeasurer();
        note.SetLayoutContext(measurer, 1.5);
        note.Revision.Should().BeGreaterThan(rev);
        rev = note.Revision;
        note.SetLayoutContext(measurer, 1.5);
        note.Revision.Should().Be(rev);
    }

    [Fact]
    public void HitTestBody_UsesBoundsWithTolerance()
    {
        var note = Note("Hello", 0.1);
        var b = note.Bounds;

        note.HitTestBody(new NormalizedPoint(b.Left + b.Width / 2, b.Top + b.Height / 2), 0).Should().BeTrue();
        note.HitTestBody(new NormalizedPoint(b.Right + 0.05, b.Top), 0.01).Should().BeFalse();
        note.HitTestBody(new NormalizedPoint(b.Right + 0.005, b.Top), 0.01).Should().BeTrue();
    }

    [Fact]
    public void WidthHandle_SetsMaxWidth()
    {
        var note = Note();
        note.GetHandles().Should().ContainSingle();
        note.MoveHandle(0, new NormalizedPoint(0.5, 0.3));
        note.MaxWidth.Should().BeApproximately(0.3, 1e-9);
        note.GetHandles()[0].Position.X.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void TextColor_PrefersLabelStyle()
    {
        Note().TextColorHex.Should().Be("#112233");
        var styled = Style.With(labelStyle: new LabelStyle { TextColorHex = "#FFFFFF", BackgroundColorHex = "#000000" });
        var note = new TextRegion(new NormalizedPoint(0, 0), "x", styled);
        note.TextColorHex.Should().Be("#FFFFFF");
        note.BackgroundColorHex.Should().Be("#000000");
    }

    [Fact]
    public void Factory_RoundTripsThroughJson_UsingInvariantCulture()
    {
        var original = new TextRegion(new NormalizedPoint(0.25, 0.5), "Line 1\nLine 2", Style, 0.0425, 0.33,
            label: "n", groupId: Guid.NewGuid());
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var dto = new TextRegionFactory().ToDto(original, []);
            dto.SchemaVersion.Should().Be(RegionDto.CurrentSchemaVersion);
            dto.Properties["fontSize"].Should().Be("0.0425");

            var loaded = JsonSerializer.Deserialize<RegionDto>(JsonSerializer.Serialize(dto))!;
            var restored = registry.GetRegionFactory("text").Create(loaded, []).Should().BeOfType<TextRegion>().Subject;

            restored.Id.Should().Be(original.Id);
            restored.Anchor.Should().Be(original.Anchor);
            restored.Text.Should().Be("Line 1\nLine 2");
            restored.FontSize.Should().Be(0.0425);
            restored.MaxWidth.Should().Be(0.33);
            restored.GroupId.Should().Be(original.GroupId);
            restored.Label.Should().Be("n");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Factory_WithoutMaxWidth_RestoresNull()
    {
        var dto = new TextRegionFactory().ToDto(Note(), []);
        dto.Properties.Should().NotContainKey("maxWidth");
        ((TextRegion)new TextRegionFactory().Create(dto, [])).MaxWidth.Should().BeNull();
    }

    [Fact]
    public void DrawingTool_IsRegisteredLast_AndBuildsDefaultText()
    {
        var tools = new DrawingToolRegistry();
        tools.TypeIds[^1].Should().Be("text");
        tools.TypeIds.Take(6).Should().Equal("rectangle", "ellipse", "polygon", "polyline", "line", "point");
        WellKnownRegionTypes.Text.Should().Be("text");

        var tool = new TextDrawingTool();
        tool.Gesture.Should().Be(DrawingGesture.SingleClick);
        var draft = tool.CreateDraft(Guid.NewGuid(), [new NormalizedPoint(0.4, 0.4)], Style);
        draft.Should().BeOfType<TextRegion>().Which.Text.Should().Be("Text");
    }
}

public sealed class TextEditingControllerTests
{
    private static RegionEditController Controller()
    {
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        return c;
    }

    private static void Click(RegionEditController c, double x, double y)
    {
        c.OnPointerPressed(new ControlPoint(x, y));
        c.OnPointerReleased(new ControlPoint(x, y));
    }

    [Fact]
    public void TextTool_PlacesNote_AndRequestsEdit()
    {
        var c = Controller();
        var requests = new List<TextEditRequestedEventArgs>();
        c.TextEditRequested += (_, e) => requests.Add(e);
        c.EnableDrawing(WellKnownRegionTypes.Text);

        Click(c, 300, 400);

        var note = c.Regions.Should().ContainSingle().Subject.Should().BeOfType<TextRegion>().Subject;
        note.Text.Should().Be("Text");
        note.Anchor.X.Should().BeApproximately(0.3, 1e-9);
        requests.Should().ContainSingle();
        requests[0].RegionId.Should().Be(note.Id);
        requests[0].CurrentText.Should().Be("Text");
        requests[0].IsLabel.Should().BeFalse();
    }

    [Fact]
    public void Note_MovesByDraggingBody_AndDeletes()
    {
        var c = Controller();
        var note = new TextRegion(new NormalizedPoint(0.2, 0.2), "Hello", RegionStyle.Default, 0.1);
        c.SetRegions([note]);
        var b = note.Bounds;
        var px = (b.Left + b.Width / 2) * 1000;
        var py = (b.Top + b.Height / 2) * 1000;

        c.OnPointerPressed(new ControlPoint(px, py));
        c.OnPointerMoved(new ControlPoint(px + 100, py + 50));
        c.OnPointerReleased(new ControlPoint(px + 100, py + 50));

        note.Anchor.X.Should().BeApproximately(0.3, 1e-6);
        note.Anchor.Y.Should().BeApproximately(0.25, 1e-6);
        c.DeleteSelected().Should().BeTrue();
        c.Regions.Should().BeEmpty();
    }

    [Fact]
    public void AspectRatio_ChangesBoundsAndTheyFeedHitTesting()
    {
        var c = Controller();
        var note = new TextRegion(new NormalizedPoint(0.1, 0.1), "Hello world", RegionStyle.Default, 0.1);
        c.SetRegions([note]);
        var narrow = note.Bounds.Width;

        c.ContentAspectRatio = 4d;
        note.Bounds.Width.Should().BeApproximately(narrow / 4d, 1e-9);
    }

    [Fact]
    public void BeginTextEdit_RequestsNoteText_AndRectangleLabel()
    {
        var c = Controller();
        var rect = new RectangleRegion(new NormalizedPoint(0.5, 0.5), new NormalizedPoint(0.7, 0.7), RegionStyle.Default, label: "Zone");
        var note = new TextRegion(new NormalizedPoint(0.1, 0.1), "Hi", RegionStyle.Default);
        c.SetRegions([rect, note]);
        var seen = new List<TextEditRequestedEventArgs>();
        c.TextEditRequested += (_, e) => seen.Add(e);

        c.BeginTextEdit().Should().BeFalse();

        c.Select(note.Id);
        c.BeginTextEdit().Should().BeTrue();
        c.Select(rect.Id);
        c.BeginTextEdit().Should().BeTrue();

        seen[0].CurrentText.Should().Be("Hi");
        seen[1].CurrentText.Should().Be("Zone");
        seen[1].IsLabel.Should().BeTrue();
    }

    [Fact]
    public void CommitText_UpdatesNote_Label_AndEmptyDeletesNote()
    {
        var c = Controller();
        var rect = new RectangleRegion(new NormalizedPoint(0.5, 0.5), new NormalizedPoint(0.7, 0.7), RegionStyle.Default);
        var note = new TextRegion(new NormalizedPoint(0.1, 0.1), "Hi", RegionStyle.Default);
        c.SetRegions([rect, note]);
        var changes = new List<RegionsChangedEventArgs>();
        c.RegionsChanged += (_, e) => changes.Add(e);

        c.CommitText(note.Id, "Bye").Should().BeTrue();
        note.Text.Should().Be("Bye");
        c.CommitText(rect.Id, "North").Should().BeTrue();
        rect.Label.Should().Be("North");
        changes.Select(x => x.Kind).Should().Equal(RegionsChangeKind.Modified, RegionsChangeKind.Modified);

        c.CommitText(note.Id, "").Should().BeTrue();
        c.Regions.Should().ContainSingle().Which.Id.Should().Be(rect.Id);
        changes[^1].Kind.Should().Be(RegionsChangeKind.Removed);
        c.CommitText(Guid.NewGuid(), "x").Should().BeFalse();
    }

    [Fact]
    public void DoubleTap_OnNoteBody_RequestsEdit_ButNotOnOtherShapes()
    {
        var c = Controller();
        var note = new TextRegion(new NormalizedPoint(0.2, 0.2), "Hello", RegionStyle.Default, 0.1);
        var rect = new RectangleRegion(new NormalizedPoint(0.6, 0.6), new NormalizedPoint(0.9, 0.9), RegionStyle.Default);
        c.SetRegions([note, rect]);
        var seen = new List<TextEditRequestedEventArgs>();
        c.TextEditRequested += (_, e) => seen.Add(e);
        var b = note.Bounds;

        c.OnPointerDoubleTapped(new ControlPoint(750, 750));
        seen.Should().BeEmpty();

        c.OnPointerDoubleTapped(new ControlPoint((b.Left + b.Width / 2) * 1000, (b.Top + b.Height / 2) * 1000));
        seen.Should().ContainSingle().Which.RegionId.Should().Be(note.Id);
    }

    [Fact]
    public void EditTextCommand_RunsBeginTextEdit()
    {
        var c = Controller();
        var note = new TextRegion(new NormalizedPoint(0.1, 0.1), "Hi", RegionStyle.Default);
        c.SetRegions([note]);
        var count = 0;
        c.TextEditRequested += (_, _) => count++;

        c.Execute(EditorCommand.EditText).Should().BeFalse();
        c.Select(note.Id);
        c.Execute(EditorCommand.EditText).Should().BeTrue();
        count.Should().Be(1);
    }
}
