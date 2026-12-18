namespace Ambit;

/// <summary>
/// A region whose tail can be attached to another region, so it follows that region when it moves.
/// <see cref="RegionEditController"/> re-snaps attached tails after every change that can move a region.
/// </summary>
public interface IAttachingRegion : IEditableRegion
{
    /// <summary>
    /// Gets or sets the identifier of the region the tail is attached to, or <see langword="null"/> when detached.
    /// Setting a different value increments <see cref="IRegion.Revision"/>.
    /// </summary>
    Guid? TailAttachedRegionId { get; set; }

    /// <summary>
    /// Gets the normalized gap kept between the tail and the edge of the target's bounds.
    /// </summary>
    double TailGap { get; }

    /// <summary>
    /// Moves the tail onto the edge of <paramref name="target"/>, plus <see cref="TailGap"/> outward.
    /// </summary>
    /// <param name="target">The bounds of the attached region.</param>
    /// <returns><see langword="true"/> if the tail moved; <see langword="false"/> if it was already in place.</returns>
    bool SnapTailTo(NormalizedBounds target);
}
