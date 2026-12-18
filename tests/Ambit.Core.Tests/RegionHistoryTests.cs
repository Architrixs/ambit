using System.Text.Json;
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
    [Fact]
    public void ToggleDecorationClick_IsUndoable_EvenThoughRevisionDoesNotMove()
    {
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        registry.Register(new ToggleDotFactory());
        var dot = new ToggleDot(new NormalizedPoint(0.2, 0.2));
        var rect = Rect(0.1, 0.1, 0.3, 0.3, decorations: [dot]);
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions([rect]);
        using var h = new RegionHistory(c, registry);
        c.History = h;
        var revision = rect.Revision;

        c.OnPointerPressed(new ControlPoint(200, 200));
        c.OnPointerReleased(new ControlPoint(200, 200));
        dot.On.Should().BeTrue();
        rect.Revision.Should().Be(revision);
        h.CanUndo.Should().BeTrue();

        h.Undo().Should().BeTrue();
        ((ToggleDot)c.Regions[0].Decorations[0]).On.Should().BeFalse();
        h.Redo().Should().BeTrue();
        ((ToggleDot)c.Regions[0].Decorations[0]).On.Should().BeTrue();
    }

    [Fact]
    public void FirstEditAfterUndo_RecordsOnlyRealChanges()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var b = Rect(0.5, 0.5, 0.6, 0.6);
        var (c, h) = Create(100, a, b);
        c.Select(a.Id);
        c.Execute(EditorCommand.NudgeRightLarge);
        h.Undo().Should().BeTrue();

        // A no-op event on the restored instances adds nothing; a real edit on one of them is recorded and undoable.
        c.RefreshAttachments();
        h.CanUndo.Should().BeFalse();
        var restoredB = c.Regions.Single(r => r.Id == b.Id);
        var before = Full(Registry, c);
        c.Select(restoredB.Id);
        c.Execute(EditorCommand.NudgeDownLarge).Should().BeTrue();
        h.Undo().Should().BeTrue();
        Full(Registry, c).Should().Be(before);
    }

    // Model-based check: after random edits, undos and redos the controller always holds exactly the state a full,
    // uncached serialization saw at that step, so the per-region cache never hides or invents a change.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RandomEditsUndoRedo_MatchFullSerialization(int seed)
    {
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        registry.Register(new ToggleDotFactory());
        var rnd = new Random(seed);
        var regions = new List<IEditableRegion>();
        for (var i = 0; i < 12; i++)
        {
            var x = 0.05 + (i % 4) * 0.22;
            var y = 0.05 + (i / 4) * 0.3;
            regions.Add((i % 3) switch
            {
                0 => Rect(x, y, x + 0.12, y + 0.12, decorations: [new ToggleDot(new NormalizedPoint(x + 0.06, y + 0.06))]),
                1 => new TextRegion(new NormalizedPoint(x, y), "note " + i, Style),
                _ => new ArrowRegion(new NormalizedPoint(x + 0.15, y + 0.2), new NormalizedPoint(x + 0.1, y + 0.15),
                    new NormalizedPoint(x + 0.05, y + 0.1), Style, tailAttachedRegionId: regions[i - 1].Id),
            });
        }

        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions(regions);
        using var h = new RegionHistory(c, registry, capacity: 1000);
        c.History = h;
        var undo = new Stack<string>();
        var redo = new Stack<string>();
        undo.Push(Full(registry, c));

        for (var step = 0; step < 150; step++)
        {
            var roll = rnd.Next(10);
            if (roll < 2)
            {
                var expected = undo.Count > 1;
                h.Undo().Should().Be(expected);
                if (expected) redo.Push(undo.Pop());
                Full(registry, c).Should().Be(undo.Peek());
                continue;
            }

            if (roll < 3)
            {
                var expected = redo.Count > 0;
                h.Redo().Should().Be(expected);
                if (expected) undo.Push(redo.Pop());
                Full(registry, c).Should().Be(undo.Peek());
                continue;
            }

            if (c.Regions.Count == 0) break;
            var region = c.Regions[rnd.Next(c.Regions.Count)];
            switch (roll)
            {
                case 3:
                    c.Select(region.Id);
                    c.Execute(rnd.Next(2) == 0 ? EditorCommand.NudgeRightLarge : EditorCommand.NudgeDownLarge);
                    break;
                case 4:
                    if (region.Decorations.Count > 0)
                    {
                        var p = IdentityTransform.Default.ToControlSpace(region.Decorations[0].Anchor);
                        c.OnPointerPressed(p);
                        c.OnPointerReleased(p);
                    }

                    break;
                case 5:
                    if (region is TextRegion note) c.CommitText(note.Id, note.Text + "!");
                    else c.CommitText(region.Id, "label " + step);
                    break;
                case 6:
                    var b = region.Bounds;
                    var from = IdentityTransform.Default.ToControlSpace(new NormalizedPoint((b.Left + b.Right) / 2, (b.Top + b.Bottom) / 2));
                    c.OnPointerPressed(from);
                    c.OnPointerMoved(new ControlPoint(from.X + rnd.Next(-40, 40), from.Y + rnd.Next(-40, 40)));
                    c.OnPointerMoved(new ControlPoint(from.X + rnd.Next(-40, 40), from.Y + rnd.Next(-40, 40)));
                    c.OnPointerReleased(new ControlPoint(from.X + 5, from.Y + 5));
                    break;
                case 7:
                    c.Select(region.Id);
                    c.Select(c.Regions[rnd.Next(c.Regions.Count)].Id, additive: true);
                    if (!c.GroupSelected()) c.UngroupSelected();
                    break;
                case 8:
                    if (rnd.Next(3) == 0)
                    {
                        c.Select(region.Id);
                        c.DeleteSelected();
                    }
                    else
                    {
                        Draw(c, rnd.Next(50, 800), rnd.Next(850, 950));
                    }

                    break;
                default:
                    c.RefreshAttachments();
                    break;
            }

            var now = Full(registry, c);
            if (now != undo.Peek())
            {
                undo.Push(now);
                redo.Clear();
            }

            h.CanUndo.Should().Be(undo.Count > 1);
            h.CanRedo.Should().Be(redo.Count > 0);
        }
    }

    private static string Full(IRegionTypeRegistry registry, RegionEditController c) =>
        string.Join("\n", c.Regions.Select(r => JsonSerializer.Serialize(registry.ToDto(r))));

    private sealed class ToggleDot(NormalizedPoint anchor, bool on = false) : IToggleDecoration
    {
        public string TypeId => ToggleDotFactory.Id;

        public NormalizedPoint Anchor { get; set; } = anchor;

        public bool IsInteractive => true;

        public bool On { get; private set; } = on;

        public void Toggle() => On = !On;
    }

    private sealed class ToggleDotFactory : IDecorationFactory
    {
        public const string Id = "test-toggle-dot";

        public string TypeId => Id;

        public IDecoration Create(DecorationDto dto) => new ToggleDot(dto.Anchor, dto.Properties.GetValueOrDefault("on") == "1");

        public DecorationDto ToDto(IDecoration decoration) => new()
        {
            TypeId = Id,
            Anchor = decoration.Anchor,
            IsInteractive = true,
            Properties = new Dictionary<string, string?> { ["on"] = ((ToggleDot)decoration).On ? "1" : "0" },
        };
    }
}
