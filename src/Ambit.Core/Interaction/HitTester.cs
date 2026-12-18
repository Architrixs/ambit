namespace Ambit;

/// <summary>
/// Resolves which element lies under a control-space point.
/// Priority: interactive decorations, handles, region bodies, background.
/// Works against the generic region contract only (<see cref="IRegion.IsOpenPath"/>, <see cref="IRegion.Area"/>).
/// </summary>
public sealed class HitTester
{
    private const double MinOpenPathTolerancePixels = 10.0;

    /// <summary>
    /// Gets or sets the body hit-test tolerance in control pixels.
    /// Open paths use at least 10 pixels because they are thin and hard to grab.
    /// </summary>
    public double BodyHitTolerancePixels { get; set; } = 10.0;

    /// <summary>
    /// Performs a hit test.
    /// </summary>
    /// <param name="regions">The regions to test; later entries are considered on top.</param>
    /// <param name="transform">The coordinate transform between control and normalized space.</param>
    /// <param name="controlPoint">The point in control-pixel space.</param>
    /// <param name="handleRadiusPixels">The grab radius for handles and decoration anchors, in control pixels.</param>
    /// <param name="isVisible">An optional filter; regions it rejects are ignored entirely.</param>
    /// <returns>The hit test result.</returns>
    public HitTestResult HitTest(
        IReadOnlyList<IEditableRegion> regions,
        ICoordinateTransform transform,
        ControlPoint controlPoint,
        double handleRadiusPixels,
        Func<IRegion, bool>? isVisible = null)
    {
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(transform);

        var normalizedPoint = transform.ToNormalizedSpace(controlPoint);
        var bodyTolerance = ComputeNormalizedTolerance(BodyHitTolerancePixels, transform);
        var openPathRadius = Math.Max(BodyHitTolerancePixels, MinOpenPathTolerancePixels);
        var handleRadiusSq = handleRadiusPixels * handleRadiusPixels;

        // Closest decoration/handle within radius wins so a small shape inside a large one stays targetable.
        HitTestResult? bestDecoration = null;
        var bestDecorationDistSq = double.MaxValue;
        HitTestResult? bestHandle = null;
        var bestHandleDistSq = double.MaxValue;
        IEditableRegion? bestClosed = null;
        var bestArea = double.MaxValue;
        IEditableRegion? bestOpen = null;
        var bestOpenDistSq = double.MaxValue;

        for (var regionIndex = regions.Count - 1; regionIndex >= 0; regionIndex--)
        {
            var region = regions[regionIndex];
            if (isVisible is not null && !isVisible(region)) continue;

            for (var i = 0; i < region.Decorations.Count; i++)
            {
                var decoration = region.Decorations[i];
                if (!decoration.IsInteractive) continue;
                var distSq = DistanceSquared(controlPoint, transform.ToControlSpace(decoration.Anchor));
                if (distSq <= handleRadiusSq && distSq < bestDecorationDistSq)
                {
                    bestDecorationDistSq = distSq;
                    bestDecoration = HitTestResult.DecorationHit(region, decoration, i);
                }
            }

            var handles = region.GetHandles();
            for (var i = 0; i < handles.Count; i++)
            {
                var distSq = DistanceSquared(controlPoint, transform.ToControlSpace(handles[i].Position));
                if (distSq <= handleRadiusSq && distSq < bestHandleDistSq)
                {
                    bestHandleDistSq = distSq;
                    bestHandle = HitTestResult.Handle(region, handles[i].Index);
                }
            }

            if (region.IsOpenPath)
            {
                var distSq = DistanceSquaredToPath(controlPoint, region.PathPoints, transform);
                if (distSq <= openPathRadius * openPathRadius && (bestOpen is null || distSq < bestOpenDistSq - 1e-9))
                {
                    bestOpen = region;
                    bestOpenDistSq = distSq;
                }

                continue;
            }

            if (!ExpandedBoundsContain(region.Bounds, bodyTolerance, normalizedPoint)) continue;

            if (region.HitTestBody(normalizedPoint, bodyTolerance))
            {
                var area = region.Area;
                if (bestClosed is null || area < bestArea - 1e-12)
                {
                    bestClosed = region;
                    bestArea = area;
                }
            }
        }

        if (bestDecoration is not null) return bestDecoration;
        if (bestHandle is not null) return bestHandle;
        // Thin open paths sit visually on top of filled shapes, so they win body ties.
        if (bestOpen is not null) return HitTestResult.Body(bestOpen);
        if (bestClosed is not null) return HitTestResult.Body(bestClosed);
        return HitTestResult.Background();
    }

    private static bool ExpandedBoundsContain(NormalizedBounds b, double tolerance, NormalizedPoint p) =>
        p.X >= Math.Max(0, b.Left - tolerance) && p.X <= Math.Min(1, b.Right + tolerance) &&
        p.Y >= Math.Max(0, b.Top - tolerance) && p.Y <= Math.Min(1, b.Bottom + tolerance);

    private static double DistanceSquared(ControlPoint a, ControlPoint b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    private static double DistanceSquaredToPath(ControlPoint p, IReadOnlyList<NormalizedPoint> vertices, ICoordinateTransform transform)
    {
        if (vertices.Count == 0) return double.MaxValue;
        if (vertices.Count == 1) return DistanceSquared(p, transform.ToControlSpace(vertices[0]));

        var best = double.MaxValue;
        var a = transform.ToControlSpace(vertices[0]);
        for (var i = 1; i < vertices.Count; i++)
        {
            var b = transform.ToControlSpace(vertices[i]);
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var lenSq = dx * dx + dy * dy;
            var t = lenSq > double.Epsilon ? Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq, 0d, 1d) : 0d;
            var d = DistanceSquared(p, new ControlPoint(a.X + t * dx, a.Y + t * dy));
            if (d < best) best = d;
            a = b;
        }

        return best;
    }

    private static double ComputeNormalizedTolerance(double pixelRadius, ICoordinateTransform transform)
    {
        var origin = transform.ToNormalizedSpace(new ControlPoint(0, 0));
        var offset = transform.ToNormalizedSpace(new ControlPoint(pixelRadius, pixelRadius));
        return Math.Max(Math.Abs(offset.X - origin.X), Math.Abs(offset.Y - origin.Y));
    }
}
