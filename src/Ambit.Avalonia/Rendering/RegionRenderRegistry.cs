namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Resolves region and decoration renderers by open-ended type identifier.
/// </summary>
public sealed class RegionRenderRegistry
{
    private readonly Dictionary<string, IRegionRenderer> _regionRenderers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IDecorationRenderer> _decorationRenderers = new(StringComparer.Ordinal);
    private int _version;

    /// <summary>
    /// Gets a counter bumped whenever a renderer is added or replaced, so cached drawings made with the old set are dropped.
    /// </summary>
    internal int Version => Volatile.Read(ref _version);

    /// <summary>
    /// Registers a region renderer.
    /// </summary>
    /// <param name="renderer">The renderer to register.</param>
    public void Register(IRegionRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        Register(renderer.TypeId, renderer, _regionRenderers, "region");
        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Registers a decoration renderer.
    /// </summary>
    /// <param name="renderer">The renderer to register.</param>
    public void Register(IDecorationRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        Register(renderer.TypeId, renderer, _decorationRenderers, "decoration");
        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Attempts to register a region renderer; returns <c>false</c> if already registered.
    /// </summary>
    public bool TryRegister(IRegionRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        if (string.IsNullOrWhiteSpace(renderer.TypeId)) throw new ArgumentException("Type identifier must be a non-empty string.", nameof(renderer));
        if (!_regionRenderers.TryAdd(renderer.TypeId, renderer)) return false;
        Interlocked.Increment(ref _version);
        return true;
    }

    /// <summary>
    /// Attempts to register a decoration renderer; returns <c>false</c> if already registered.
    /// </summary>
    public bool TryRegister(IDecorationRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        if (string.IsNullOrWhiteSpace(renderer.TypeId)) throw new ArgumentException("Type identifier must be a non-empty string.", nameof(renderer));
        if (!_decorationRenderers.TryAdd(renderer.TypeId, renderer)) return false;
        Interlocked.Increment(ref _version);
        return true;
    }

    /// <summary>
    /// Registers or replaces a region renderer.
    /// </summary>
    public void RegisterOrReplace(IRegionRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        _regionRenderers[renderer.TypeId] = renderer;
        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Registers or replaces a decoration renderer.
    /// </summary>
    public void RegisterOrReplace(IDecorationRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        _decorationRenderers[renderer.TypeId] = renderer;
        Interlocked.Increment(ref _version);
    }

    /// <summary>
    /// Resolves a region renderer by type identifier.
    /// </summary>
    /// <param name="typeId">The region type identifier.</param>
    /// <returns>The matching renderer.</returns>
    public IRegionRenderer GetRegionRenderer(string typeId)
    {
        return Get(typeId, _regionRenderers, "region");
    }

    /// <summary>
    /// Resolves a decoration renderer by type identifier.
    /// </summary>
    /// <param name="typeId">The decoration type identifier.</param>
    /// <returns>The matching renderer.</returns>
    public IDecorationRenderer GetDecorationRenderer(string typeId)
    {
        return Get(typeId, _decorationRenderers, "decoration");
    }

    private static void Register<TValue>(string typeId, TValue renderer, IDictionary<string, TValue> target, string category)
    {
        if (string.IsNullOrWhiteSpace(typeId))
        {
            throw new ArgumentException("Type identifier must be a non-empty string.", nameof(typeId));
        }

        if (!target.TryAdd(typeId, renderer))
        {
            throw new InvalidOperationException($"A {category} renderer is already registered for '{typeId}'.");
        }
    }

    private static TValue Get<TValue>(string typeId, IReadOnlyDictionary<string, TValue> source, string category)
    {
        if (string.IsNullOrWhiteSpace(typeId))
        {
            throw new ArgumentException("Type identifier must be a non-empty string.", nameof(typeId));
        }

        if (!source.TryGetValue(typeId, out var value))
        {
            throw new KeyNotFoundException($"No {category} renderer is registered for '{typeId}'.");
        }

        return value;
    }
}
