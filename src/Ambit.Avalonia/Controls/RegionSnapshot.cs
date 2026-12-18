using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Ambit.Avalonia.Tests")]

namespace Ambit.Avalonia.Controls;

/// <summary>
/// Captures the identity and revision of a region list so redraw decisions are exact:
/// region instance references plus <see cref="IRegion.Revision"/> detect geometry, label and group changes,
/// while a small hash covers decoration state and style fields.
/// </summary>
internal sealed class RegionSnapshot
{
    private readonly IRegion[] _regions;
    private readonly int[] _revisions;
    private readonly int[] _stateHashes;

    private RegionSnapshot(IRegion[] regions, int[] revisions, int[] stateHashes)
    {
        _regions = regions;
        _revisions = revisions;
        _stateHashes = stateHashes;
    }

    /// <summary>Gets an empty snapshot.</summary>
    public static RegionSnapshot Empty { get; } = new([], [], []);

    /// <summary>Captures the current state of the supplied regions.</summary>
    public static RegionSnapshot Capture(IReadOnlyList<IRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        var count = regions.Count;
        var refs = new IRegion[count];
        var revisions = new int[count];
        var hashes = new int[count];
        for (var i = 0; i < count; i++)
        {
            var region = regions[i];
            refs[i] = region;
            revisions[i] = region.Revision;
            hashes[i] = ComputeStateHash(region);
        }

        return new RegionSnapshot(refs, revisions, hashes);
    }

    /// <summary>Returns <see langword="true"/> when the supplied regions are unchanged since this snapshot was captured.</summary>
    public bool Matches(IReadOnlyList<IRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        if (regions.Count != _regions.Length)
        {
            return false;
        }

        for (var i = 0; i < _regions.Length; i++)
        {
            var region = regions[i];
            if (!ReferenceEquals(region, _regions[i])
                || region.Revision != _revisions[i]
                || ComputeStateHash(region) != _stateHashes[i])
            {
                return false;
            }
        }

        return true;
    }

    private static int ComputeStateHash(IRegion region)
    {
        var hashCode = new HashCode();
        var style = region.Style;
        hashCode.Add(style.StrokeColorHex, StringComparer.Ordinal);
        hashCode.Add(style.StrokeThickness);
        hashCode.Add(style.FillColorHex, StringComparer.Ordinal);
        hashCode.Add(style.FillOpacity);
        if (style.StrokeDashPattern is not null)
        {
            for (var i = 0; i < style.StrokeDashPattern.Length; i++)
            {
                hashCode.Add(style.StrokeDashPattern[i]);
            }
        }

        if (style.LabelStyle is not null)
        {
            hashCode.Add(style.LabelStyle.TextColorHex, StringComparer.Ordinal);
            hashCode.Add(style.LabelStyle.BackgroundColorHex, StringComparer.Ordinal);
            hashCode.Add(style.LabelStyle.FontSize);
            if (style.LabelStyle.AnchorOverride is { } anchor)
            {
                hashCode.Add(anchor.X);
                hashCode.Add(anchor.Y);
            }
        }

        hashCode.Add(style.DefaultHandleStyle.FillColorHex, StringComparer.Ordinal);
        hashCode.Add(style.DefaultHandleStyle.StrokeColorHex, StringComparer.Ordinal);
        hashCode.Add(style.DefaultHandleStyle.RadiusPixels);

        var decorations = region.Decorations;
        hashCode.Add(decorations.Count);
        for (var i = 0; i < decorations.Count; i++)
        {
            var decoration = decorations[i];
            hashCode.Add(decoration.TypeId, StringComparer.Ordinal);
            hashCode.Add(decoration.Anchor.X);
            hashCode.Add(decoration.Anchor.Y);
            hashCode.Add(decoration.IsInteractive);
        }

        return hashCode.ToHashCode();
    }
}
