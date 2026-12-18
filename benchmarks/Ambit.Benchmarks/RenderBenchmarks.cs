using Ambit.Avalonia.Rendering;
using BenchmarkDotNet.Attributes;
using SkiaSharp;

namespace Ambit.Benchmarks;

/// <summary>
/// Draws the whole overlay to a 1920x1080 raster surface, the way the overlay control does each frame.
/// </summary>
[MemoryDiagnoser]
public class RenderBenchmarks
{
    private SKSurface _surface = null!;
    private RegionOverlayRenderer _renderer = null!;
    private List<IEditableRegion> _regions = null!;
    private RegionRenderState _idle = null!;
    private RegionRenderState[] _hover = null!;
    private int _frame;

    [Params(100, 1000, 5000)]
    public int Shapes { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _surface = SKSurface.Create(new SKImageInfo(Scene.Width, Scene.Height));
        _renderer = new RegionOverlayRenderer();
        _regions = Scene.Build(Shapes);
        _idle = new RegionRenderState();
        // Hover moves between two shapes, which is what a pointer sweeping over the canvas asks for.
        _hover =
        [
            new RegionRenderState { HoveredRegionId = _regions[0].Id },
            new RegionRenderState { HoveredRegionId = _regions[1].Id },
        ];
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _renderer.Dispose();
        _surface.Dispose();
    }

    [Benchmark(Description = "Full render")]
    public void FullRender()
    {
        var canvas = _surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        _renderer.Render(canvas, _regions, _idle, Scene.Transform);
        canvas.Flush();
    }

    [Benchmark(Description = "Hover redraw")]
    public void HoverRedraw()
    {
        var canvas = _surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        _renderer.Render(canvas, _regions, _hover[_frame++ & 1], Scene.Transform);
        canvas.Flush();
    }
}
