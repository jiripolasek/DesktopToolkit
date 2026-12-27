// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Controls how built-in categorical palettes wrap after their last color.</summary>
public enum ChartPaletteCycleMode
{
    /// <summary>Use the original colors and two lightness variations before repeating.</summary>
    Adaptive,

    /// <summary>Repeat the base colors exactly.</summary>
    Repeat,
}

/// <summary>Assigns stable, zero-based palette indices to an ordered snapshot of series keys.</summary>
/// <remarks>Share one map across charts. Keys are ordinal and case-sensitive. Missing keys use the source index.</remarks>
public sealed class ChartPaletteMap
{
    private readonly Dictionary<string, int> _indices = new(StringComparer.Ordinal);

    /// <summary>Copies the keys in palette order. An empty map leaves all source indices unchanged.</summary>
    /// <exception cref="ArgumentNullException">The array is null.</exception>
    /// <exception cref="ArgumentException">A key is blank or duplicated.</exception>
    public ChartPaletteMap(string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        for (var index = 0; index < keys.Length; index++)
        {
            if (string.IsNullOrWhiteSpace(keys[index]) || !this._indices.TryAdd(keys[index], index))
            {
                throw new ArgumentException("Palette keys must be nonempty and unique.", nameof(keys));
            }
        }
    }

    /// <summary>Gets the assigned index before cycling. Returns false for a null or unknown key.</summary>
    public bool TryGetIndex(string? key, out int index)
    {
        index = 0;
        return key is not null && this._indices.TryGetValue(key, out index);
    }

    internal int Resolve(string? key, int fallback)
    {
        return this.TryGetIndex(key, out var index) ? index : fallback;
    }
}
