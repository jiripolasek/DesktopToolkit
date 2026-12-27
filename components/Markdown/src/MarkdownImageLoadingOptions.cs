// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Controls document image requests in each <see cref="MarkdownViewer"/> using this configuration.</summary>
/// <remarks>
/// Each viewer applies these limits independently, even when viewers share a configuration.
/// Change the options on the UI thread. The editor and link icons use separate loaders.
/// </remarks>
public sealed class MarkdownImageLoadingOptions
{
    private int _maxConcurrentLoads = 4;
    private int _offscreenBitmapLimitInBytes = 64 * 1024 * 1024;
    private TimeSpan _timeout = TimeSpan.FromSeconds(30);

    internal ConditionalWeakTable<MarkdownConfiguration, Action> Owners { get; } = new();

    internal static MarkdownImageLoadingOptions Default { get; } = new();

    /// <summary>Gets or sets the maximum number of active image loads, including preloads. The default is 4.</summary>
    /// <remarks>Visible images take priority. Lowering the limit lets active visible requests finish.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The limit is less than one.</exception>
    public int MaxConcurrentLoads
    {
        get => this._maxConcurrentLoads;
        set => this.SetLimit(ref this._maxConcurrentLoads, value, value >= 1);
    }

    /// <summary>Gets or sets the per-viewer limit in bytes for offscreen decoded bitmaps. The default is 64 MiB.</summary>
    /// <remarks>
    /// Counts four bytes per decoded pixel. Visible images and up to two preloads are exempt.
    /// Zero releases other bitmaps while retaining their dimensions. Evicted images can be requested again.
    /// Use <see cref="MarkdownConfiguration.OpenImageAsync"/> to cache encoded data in the app.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The budget is negative.</exception>
    public int OffscreenBitmapLimitInBytes
    {
        get => this._offscreenBitmapLimitInBytes;
        set => this.SetLimit(ref this._offscreenBitmapLimitInBytes, value, value >= 0);
    }

    /// <summary>Gets or sets the time allowed for one image request and decode. The default is 30 seconds.</summary>
    /// <remarks>
    /// Use <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> to disable the viewer timeout.
    /// Queued time is excluded. Active requests keep their original timeout. Providers should honor cancellation
    /// even with an infinite timeout because scrolling away or changing the document can cancel a request.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The duration is neither infinite nor between 1 and 2147483647 milliseconds.</exception>
    public TimeSpan Timeout
    {
        get => this._timeout;
        set => this.SetLimit(ref this._timeout, value,
            value == System.Threading.Timeout.InfiniteTimeSpan || value.TotalMilliseconds is >= 1 and <= int.MaxValue);
    }

    private void SetLimit<T>(ref T field, T value, bool valid) where T : IEquatable<T>
    {
        if (!valid)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (field.Equals(value))
        {
            return;
        }

        field = value;
        foreach (var owner in this.Owners)
        {
            owner.Value();
        }
    }
}

/// <summary>Describes a document image in a <see cref="MarkdownViewer"/>.</summary>
public enum MarkdownImageLoadState
{
    /// <summary>The image has no entry in the viewer's load state snapshot.</summary>
    NotRequested = 0,

    /// <summary>The image is waiting for a loading slot.</summary>
    Queued = 1,

    /// <summary>The viewer is fetching or decoding the image.</summary>
    Loading = 2,

    /// <summary>The decoded bitmap is ready to draw.</summary>
    Ready = 3,

    /// <summary>The request or decode failed.</summary>
    Failed = 4,

    /// <summary>The request exceeded its time limit.</summary>
    TimedOut = 5,

    /// <summary>The viewer released the decoded bitmap to meet the offscreen limit and kept its dimensions.</summary>
    Evicted = 6,
}
