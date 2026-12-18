using FluentAssertions;
using Xunit;

namespace Ambit.Core.Tests;

public sealed class RegionHistoryTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#FF0000" };
    private static readonly IRegionTypeRegistry Registry = new RegionTypeRegistry().RegisterBuiltInTypes();

    private static RectangleRegion Rect(double l, double t, double r, double b, Guid? groupId = null, IEnumerable<IDecoration>? decorations = null) =>
        new(new NormalizedPoint(l, t), new NormalizedPoint(r, b), Style, decorations: decorations, groupId: groupId);

    private static (RegionEditController Controller, RegionHistory History) Create(int capacity = 100, params IEditableRegion[] regions)
    {
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions(regions);
        var h = new RegionHistory(c, Registry, capacity);
        c.History = h;
        return (c, h);
    }

    private static void Draw(RegionEditController c, double from, double to)
    {
        c.EnableDrawing("rectangle");
        c.OnPointerPressed(new ControlPoint(from, from));
        c.OnPointerMoved(new ControlPoint(to, to));
        c.OnPointerReleased(new ControlPoint(to, to));
        c.DisableDrawing();
    }

    [Fact]
    public void Draw_ThenUndoRedo()
    {
        var (c, h) = Create();
        h.CanUndo.Should().BeFalse();

        Draw(c, 100, 300);
        c.Regions.Should().HaveCount(1);
        var id = c.Regions[0].Id;
        h.CanUndo.Should().BeTrue();

        h.Undo().Should().BeTrue();
        c.Regions.Should().BeEmpty();
        h.CanRedo.Should().BeTrue();
        h.Undo().Should().BeFalse();

        h.Redo().Should().BeTrue();
        c.Regions.Should().ContainSingle().Which.Id.Should().Be(id);
        h.Redo().Should().BeFalse();
    }

    [Fact]
    public void Move_ThenUndo_RestoresExactVertices()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var (c, h) = Create(100, a);
        var before = Registry.ToDto(c.Regions[0]).Vertices.ToArray();

        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge).Should().BeTrue();
        var after = Registry.ToDto(c.Regions[0]).Vertices.ToArray();
        after.Should().NotEqual(before);

        h.Undo().Should().BeTrue();
        Registry.ToDto(c.Regions[0]).Vertices.Should().Equal(before);
        h.Redo().Should().BeTrue();
        Registry.ToDto(c.Regions[0]).Vertices.Should().Equal(after);
    }

    [Fact]
    public void Delete_ThenUndo_RestoresGroupDecorationsAndAttachment()
    {
        var group = Guid.NewGuid();
        var target = Rect(0.1, 0.1, 0.3, 0.3, group, [new LabelDecoration(new NormalizedPoint(0.2, 0.2), "gate")]);
        var arrow = new ArrowRegion(new NormalizedPoint(0.6, 0.6), new NormalizedPoint(0.5, 0.5), new NormalizedPoint(0.4, 0.4), Style,
            tailAttachedRegionId: target.Id);
        var (c, h) = Create(100, target, arrow);

        c.Select(target.Id);
        c.DeleteSelected().Should().BeTrue();
        c.Regions.Should().ContainSingle();
        ((ArrowRegion)c.Regions[0]).TailAttachedRegionId.Should().BeNull();

        // Delete raised Removed + Modified (detach) but that is one step.
        h.Undo().Should().BeTrue();
        h.CanUndo.Should().BeFalse();
        c.Regions.Should().HaveCount(2);
        var restored = c.Regions.Single(r => r.Id == target.Id);
        restored.GroupId.Should().Be(group);
        restored.Decorations.Should().ContainSingle();
        ((ArrowRegion)c.Regions.Single(r => r.Id == arrow.Id)).TailAttachedRegionId.Should().Be(target.Id);

        h.Redo().Should().BeTrue();
        c.Regions.Should().ContainSingle();
        ((ArrowRegion)c.Regions[0]).TailAttachedRegionId.Should().BeNull();
    }

    [Fact]
    public void GroupAndUngroup_AreUndoable()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var b = Rect(0.5, 0.5, 0.6, 0.6);
        var (c, h) = Create(100, a, b);

        c.SelectAll();
        c.GroupSelected().Should().BeTrue();
        c.Regions.All(r => r.GroupId is not null).Should().BeTrue();

        c.UngroupSelected().Should().BeTrue();
        c.Regions.All(r => r.GroupId is null).Should().BeTrue();

        h.Undo().Should().BeTrue();
        c.Regions.All(r => r.GroupId is not null).Should().BeTrue();
        h.Undo().Should().BeTrue();
        c.Regions.All(r => r.GroupId is null).Should().BeTrue();
        h.Redo().Should().BeTrue();
        c.Regions.All(r => r.GroupId is not null).Should().BeTrue();
    }

    [Fact]
    public void TextEdit_IsOneStep_AndUndoable()
    {
        var note = new TextRegion(new NormalizedPoint(0.2, 0.2), "old", Style);
        var (c, h) = Create(100, note);

        c.CommitText(note.Id, "new").Should().BeTrue();
        ((TextRegion)c.Regions[0]).Text.Should().Be("new");

        h.Undo().Should().BeTrue();
        ((TextRegion)c.Regions[0]).Text.Should().Be("old");
        h.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void Undo_DropsSelectionOfRegionsThatNoLongerExist()
    {
        var (c, h) = Create();
        Draw(c, 100, 300);
        c.SelectedRegionIds.Should().NotBeEmpty();

        h.Undo();
        c.SelectedRegionIds.Should().BeEmpty();
    }

    [Fact]
    public void Capacity_DropsOldestSteps()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(3, a);
        c.Select(a.Id);
        for (var i = 0; i < 5; i++) c.Execute(EditorCommand.NudgeRightLarge);

        var undone = 0;
        while (h.Undo()) undone++;
        undone.Should().Be(3);
    }

    [Fact]
    public void NewEdit_ClearsRedo()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(100, a);
        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        h.Undo();
        h.CanRedo.Should().BeTrue();

        c.Execute(EditorCommand.NudgeDownLarge);
        h.CanRedo.Should().BeFalse();
    }

    [Fact]
    public void HostSetRegions_StartsOver()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(100, a);
        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        h.Undo();
        h.CanRedo.Should().BeTrue();

        c.SetRegions([Rect(0.4, 0.4, 0.5, 0.5)]);
        h.CanUndo.Should().BeFalse();
        h.CanRedo.Should().BeFalse();

        // The new list is the baseline: an edit now is undoable back to it.
        c.Select(c.Regions[0].Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        h.Undo().Should().BeTrue();
        c.Regions.Should().ContainSingle();
    }

    [Fact]
    public void NoOpEvents_DoNotAddSteps()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(100, a);
        c.RefreshAttachments();
        h.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void Dispose_StopsRecording_AndUnsetsHistory()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(100, a);
        h.Dispose();

        c.History.Should().BeNull();
        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        h.CanUndo.Should().BeFalse();
        h.Undo().Should().BeFalse();
    }

    [Fact]
    public void Clear_ForgetsEverything()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(100, a);
        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        h.Clear();
        h.CanUndo.Should().BeFalse();
        h.CanRedo.Should().BeFalse();
    }

    [Fact]
    public void Execute_UndoRedo_NeedsAHistory()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var plain = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        plain.SetRegions([a]);
        plain.Execute(EditorCommand.Undo).Should().BeFalse();
        plain.Execute(EditorCommand.Redo).Should().BeFalse();

        var (c, _) = Create(100, Rect(0.1, 0.1, 0.2, 0.2));
        c.Select(c.Regions[0].Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        c.Execute(EditorCommand.Undo).Should().BeTrue();
        c.Execute(EditorCommand.Redo).Should().BeTrue();
        c.Execute(EditorCommand.Redo).Should().BeFalse();
    }

    [Fact]
    public void Changed_FiresWhenAvailabilityMayChange()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var (c, h) = Create(100, a);
        var fired = 0;
        h.Changed += (_, _) => fired++;

        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        fired.Should().Be(1);
        h.Undo();
        fired.Should().Be(2);
        h.Redo();
        fired.Should().Be(3);
    }

    [Fact]
    public void Undo_IsIgnoredWhileDragging()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var (c, h) = Create(100, a);
        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);

        c.OnPointerPressed(new ControlPoint(250, 250));
        c.OnPointerMoved(new ControlPoint(300, 300));
        c.State.Should().Be(RegionEditState.DraggingRegion);
        h.Undo().Should().BeFalse();
    }

    [Fact]
    public void Constructor_Validates()
    {
        var c = new RegionEditController();
        FluentActions.Invoking(() => new RegionHistory(null!, Registry)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new RegionHistory(c, null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new RegionHistory(c, Registry, 0)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
