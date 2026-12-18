using Xunit;

namespace Ambit.Core.Tests;

/// <summary>
/// Exercises the controller with test-only region types and drawing tools, with no reference to any built-in region.
/// </summary>
public class ControllerExtensibilityTests
{
    private const string BoxType = "x-box";
    private const string PathType = "x-path";
    private const string PinType = "x-pin";

    private sealed class XRegion : IEditableRegion
    {
        private NormalizedPoint[] _v;

        public XRegion(string typeId, IEnumerable<NormalizedPoint> vertices, bool openPath, Guid? id = null)
        {
            TypeId = typeId;
            IsOpenPath = openPath;
            _v = vertices.ToArray();
            Id = id ?? Guid.NewGuid();
        }

        public Guid Id { get; }
        public string TypeId { get; }
        public IReadOnlyList<NormalizedPoint> Vertices => _v;
        public IReadOnlyList<IDecoration> Decorations => Array.Empty<IDecoration>();
        public RegionStyle Style => RegionStyle.Default;
        public string? Label => null;
        public int Revision { get; private set; }
        public Guid? GroupId { get; set; }
        public bool IsOpenPath { get; }
        public NormalizedBounds Bounds => GeometryUtilities.GetBounds(_v);
        public double Area => IsOpenPath ? 0 : Bounds.Width * Bounds.Height;

        public IReadOnlyList<RegionHandle> GetHandles() =>
            _v.Select((p, i) => new RegionHandle(i, p, "vertex")).ToArray();

        public bool HitTestBody(NormalizedPoint p, double tol) =>
            p.X >= Bounds.Left - tol && p.X <= Bounds.Right + tol && p.Y >= Bounds.Top - tol && p.Y <= Bounds.Bottom + tol;

        public void MoveHandle(int handleIndex, NormalizedPoint newPosition)
        {
            _v[handleIndex] = newPosition;
            Revision++;
        }

        public void Translate(NormalizedVector d)
        {
            _v = _v.Select(p => new NormalizedPoint(p.X + d.Dx, p.Y + d.Dy)).ToArray();
            Revision++;
        }
    }

    private sealed class XTool(string typeId, DrawingGesture gesture, int min, bool open) : IDrawingTool
    {
        public string TypeId => typeId;
        public DrawingGesture Gesture => gesture;
        public int MinVertices => min;

        public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
            new XRegion(typeId, points, open, id);
    }

    private static RegionEditController Create()
    {
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.DrawingTools.Register(new XTool(BoxType, DrawingGesture.DragBox, 2, false));
        c.DrawingTools.Register(new XTool(PathType, DrawingGesture.ClickVertices, 2, true));
        c.DrawingTools.Register(new XTool(PinType, DrawingGesture.SingleClick, 1, false));
        return c;
    }

    private static ControlPoint P(double x, double y) => new(x, y);

    private static void DrawBox(RegionEditController c, double x1, double y1, double x2, double y2)
    {
        c.ActiveDrawTypeId = BoxType;
        c.OnPointerPressed(P(x1, y1));
        c.OnPointerMoved(P(x2, y2));
        c.OnPointerReleased(P(x2, y2));
        c.ActiveDrawTypeId = null;
    }

    [Fact]
    public void DragBox_Tool_DrawsAndRaisesAdded()
    {
        var c = Create();
        RegionsChangedEventArgs? args = null;
        c.RegionsChanged += (_, e) => args = e;

        DrawBox(c, 200, 200, 600, 600);

        var region = Assert.Single(c.Regions);
        Assert.Equal(BoxType, region.TypeId);
        Assert.Equal(RegionsChangeKind.Added, args!.Kind);
        Assert.Equal(region.Id, Assert.Single(args.RegionIds));
        Assert.Equal(region.Id, c.SelectedRegionId);
    }

    [Fact]
    public void ClickVertices_Tool_CommitsViaCommitDrawing()
    {
        var c = Create();
        c.ActiveDrawTypeId = PathType;
        c.OnPointerPressed(P(100, 100));
        c.OnPointerReleased(P(100, 100));
        c.OnPointerMoved(P(500, 100));
        c.OnPointerPressed(P(500, 100));
        c.OnPointerReleased(P(500, 100));
        Assert.Empty(c.Regions);

        c.CommitDrawing();

        var region = Assert.Single(c.Regions);
        Assert.True(region.IsOpenPath);
        Assert.Equal(RegionEditState.Idle, c.State);
    }

    [Fact]
    public void SingleClick_Tool_CommitsOnPress()
    {
        var c = Create();
        c.ActiveDrawTypeId = PinType;

        c.OnPointerPressed(P(300, 400));

        var region = Assert.Single(c.Regions);
        Assert.Equal(PinType, region.TypeId);
        Assert.Equal(RegionEditState.Idle, c.State);
        Assert.Equal(region.Id, c.SelectedRegionId);
    }

    [Fact]
    public void HitTest_OpenPath_UsesPixelDistance()
    {
        var c = Create();
        c.SetRegions([new XRegion(PathType, [new(0.1, 0.5), new(0.9, 0.5)], true)]);

        Assert.Equal(HitTestKind.Body, c.HitTest(P(500, 505)).Kind);
        Assert.Equal(HitTestKind.Background, c.HitTest(P(500, 540)).Kind);
    }

    [Fact]
    public void HitTest_Closed_SmallestAreaWins_AndOpenPathBeatsFill()
    {
        var c = Create();
        var big = new XRegion(BoxType, [new(0.1, 0.1), new(0.9, 0.9)], false);
        var small = new XRegion(BoxType, [new(0.4, 0.4), new(0.6, 0.6)], false);
        c.SetRegions([small, big]);
        Assert.Same(small, c.HitTest(P(500, 500)).Region);

        var path = new XRegion(PathType, [new(0.0, 0.5), new(1.0, 0.5)], true);
        c.SetRegions([big, path]);
        Assert.Same(path, c.HitTest(P(500, 500)).Region);
    }

    [Fact]
    public void Drag_Select_Delete_WorkWithCustomRegions()
    {
        var c = Create();
        DrawBox(c, 200, 200, 400, 400);
        var region = c.Regions[0];
        var before = region.Bounds.Left;
        RegionsChangedEventArgs? args = null;
        c.RegionsChanged += (_, e) => args = e;

        c.OnPointerPressed(P(300, 300));
        c.OnPointerMoved(P(400, 300));
        c.OnPointerReleased(P(400, 300));

        Assert.Equal(before + 0.1, region.Bounds.Left, 6);
        Assert.Equal(RegionsChangeKind.Modified, args!.Kind);

        Assert.True(c.DeleteSelected());
        Assert.Empty(c.Regions);
        Assert.Equal(RegionsChangeKind.Removed, args.Kind);
        Assert.Equal(region.Id, Assert.Single(args.RegionIds));
    }

    [Fact]
    public void Drag_MovesAllSelectedRegions()
    {
        var c = Create();
        var a = new XRegion(BoxType, [new(0.1, 0.1), new(0.3, 0.3)], false);
        var b = new XRegion(BoxType, [new(0.6, 0.6), new(0.8, 0.8)], false);
        c.SetRegions([a, b]);
        c.Select(a.Id);
        c.Select(b.Id, additive: true);

        c.OnPointerPressed(P(700, 700));
        c.OnPointerMoved(P(700, 800));
        c.OnPointerReleased(P(700, 800));

        Assert.Equal(0.2, a.Bounds.Top, 6);
        Assert.Equal(0.7, b.Bounds.Top, 6);
        Assert.Equal(2, c.SelectedRegionIds.Count);
    }

    [Fact]
    public void Selection_Api_OrdersAndAliasesPrimary()
    {
        var c = Create();
        var a = new XRegion(BoxType, [new(0.1, 0.1), new(0.2, 0.2)], false);
        var b = new XRegion(BoxType, [new(0.5, 0.5), new(0.6, 0.6)], false);
        c.SetRegions([a, b]);

        c.Select(a.Id);
        c.Select(b.Id, additive: true);
        Assert.Equal([a.Id, b.Id], c.SelectedRegionIds);
        Assert.Equal(b.Id, c.SelectedRegionId);

        c.ToggleSelection(b.Id);
        Assert.Equal([a.Id], c.SelectedRegionIds);

        c.SelectedRegionId = b.Id;
        Assert.Equal([b.Id], c.SelectedRegionIds);
        Assert.True(c.BuildRenderState().IsSelected(b.Id));

        c.ClearSelection();
        Assert.Empty(c.SelectedRegionIds);
        Assert.Null(c.SelectedRegionId);
    }

    [Fact]
    public void SetRegions_RaisesReset()
    {
        var c = Create();
        RegionsChangedEventArgs? args = null;
        c.RegionsChanged += (_, e) => args = e;
        c.SetRegions([]);
        Assert.Equal(RegionsChangeKind.Reset, args!.Kind);
    }

    [Fact]
    public void HitTest_UsesLargerRadiusForTouch()
    {
        var c = Create();
        c.SetRegions([new XRegion(BoxType, [new(0.4, 0.4), new(0.6, 0.6)], false)]);
        var nearHandle = P(400 - 20, 400);

        Assert.NotEqual(HitTestKind.Handle, c.HitTest(nearHandle).Kind);
        Assert.Equal(HitTestKind.Handle, c.HitTest(nearHandle, PointerKind.Touch).Kind);
        Assert.Equal(HitTestKind.Handle, c.HitTest(P(400 - 15, 400), PointerKind.Pen).Kind);
    }

    [Fact]
    public void FactoryFallback_DrawsRegistryType()
    {
        var registry = new RegionTypeRegistry();
        registry.Register(new XFactory());
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default, RegionTypeRegistry = registry };
        c.ActiveDrawTypeId = BoxType;

        c.OnPointerPressed(P(100, 100));
        c.OnPointerMoved(P(500, 500));
        c.OnPointerReleased(P(500, 500));

        Assert.Equal(BoxType, Assert.Single(c.Regions).TypeId);
    }

    private sealed class XFactory : IRegionFactory
    {
        public string TypeId => BoxType;

        public IEditableRegion Create(RegionDto dto, IReadOnlyList<IDecoration> decorations) =>
            new XRegion(BoxType, dto.Vertices, false, dto.Id);

        public RegionDto ToDto(IRegion region, IReadOnlyList<DecorationDto> decorations) =>
            throw new NotSupportedException();
    }
}
