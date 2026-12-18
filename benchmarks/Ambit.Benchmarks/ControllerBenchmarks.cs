using BenchmarkDotNet.Attributes;

namespace Ambit.Benchmarks;

/// <summary>
/// Pointer and edit paths of <see cref="RegionEditController"/>: hover hit-testing, a drag that drags attached arrows
/// along, and the per-edit cost of <see cref="RegionHistory"/>. Each benchmark goes back and forth between two states
/// so nothing drifts over the iterations.
/// </summary>
[MemoryDiagnoser]
public class ControllerBenchmarks
{
    private RegionEditController _hover = null!;
    private RegionEditController _drag = null!;
    private RegionEditController _plain = null!;
    private RegionEditController _history = null!;
    private RegionHistory _undo = null!;
    private ControlPoint _dragStart;
    private int _step;

    [Params(100, 1000, 5000)]
    public int Shapes { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _hover = Scene.Controller(Scene.Build(Shapes));

        _drag = Scene.Controller(Scene.Build(Shapes));
        _dragStart = PressAttachedNote(_drag);

        var plainRegions = Scene.Build(Shapes);
        _plain = Scene.Controller(plainRegions);
        _plain.Select(plainRegions[1].Id);

        var historyRegions = Scene.Build(Shapes);
        _history = Scene.Controller(historyRegions);
        _undo = new RegionHistory(_history, new RegionTypeRegistry().RegisterBuiltInTypes());
        _history.History = _undo;
        _history.Select(historyRegions[1].Id);
    }

    [GlobalCleanup]
    public void Cleanup() => _undo.Dispose();

    [Benchmark(Description = "Hover hit-test")]
    public void HoverHitTest()
    {
        var k = ++_step;
        _hover.OnPointerMoved(new ControlPoint(k * 37 % Scene.Width, k * 53 % Scene.Height));
    }

    [Benchmark(Description = "Drag move (attached arrows)")]
    public void DragMove()
    {
        var dx = (++_step & 1) == 0 ? 4 : 8;
        _drag.OnPointerMoved(new ControlPoint(_dragStart.X + dx, _dragStart.Y));
    }

    [Benchmark(Description = "Nudge, no history")]
    public void Nudge() => _plain.Execute((++_step & 1) == 0 ? EditorCommand.NudgeRight : EditorCommand.NudgeLeft);

    [Benchmark(Description = "Nudge + RegionHistory")]
    public void NudgeWithHistory() => _history.Execute((++_step & 1) == 0 ? EditorCommand.NudgeRight : EditorCommand.NudgeLeft);

    // Presses the body of a text note that has an arrow attached, so the drag has to keep re-snapping that arrow.
    private static ControlPoint PressAttachedNote(RegionEditController controller)
    {
        var attachedTargets = controller.Regions.OfType<IAttachingRegion>()
            .Select(a => a.TailAttachedRegionId).Where(id => id is not null).ToHashSet();
        foreach (var note in controller.Regions.OfType<TextRegion>().Where(t => attachedTargets.Contains(t.Id)).Reverse())
        {
            var start = Scene.CenterOf(note);
            controller.OnPointerPressed(start);
            if (controller.State == RegionEditState.DraggingRegion && controller.SelectedRegionId == note.Id) return start;
            controller.OnPointerReleased(start);
        }

        throw new InvalidOperationException("No attached text note could be grabbed.");
    }
}
