// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Net;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static partial class MarkdownMedia
{
    internal const double InlineImageSize = 34;
    internal const double CellImageSize = 20;
    private static readonly HttpClient Images = new();

    internal static Size FitImage(Size natural, Size bounds)
    {
        if (natural is not { Width: > 0, Height: > 0 } || !double.IsFinite(natural.Width) || !double.IsFinite(natural.Height))
        {
            return bounds;
        }

        var scale = Math.Min(bounds.Width / natural.Width, bounds.Height / natural.Height);
        return new(natural.Width * scale, natural.Height * scale);
    }

    internal static MarkdownResourceRequest Request(
        string? address,
        Uri? location,
        MarkdownConfiguration? configuration = null,
        bool image = false,
        MarkdownRecoveryLog? recovery = null,
        Guid? ownerId = null)
    {
        if (configuration?.ResourceTransfer?.Contains(address) == true)
        {
            return new(image ? MarkdownResourceKind.Image : MarkdownResourceKind.Link, address!, location, null, ownerId);
        }

        Uri? uri = null;
        if (!string.IsNullOrWhiteSpace(address))
        {
            if (configuration?.RepositoryRoot is { } root && address.StartsWith('/') && !address.StartsWith("//", StringComparison.Ordinal))
            {
                var directory = new Uri(root.GetLeftPart(UriPartial.Path).TrimEnd('/') + "/");
                Uri.TryCreate(directory, "." + address, out uri);
            }
            else if (location?.IsAbsoluteUri == true)
            {
                // A raw Windows path as a base would escape percent-encoded relative URLs a second time.
                var basis = location.IsFile && !location.OriginalString.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
                    ? new Uri(location.AbsoluteUri)
                    : location;
                Uri.TryCreate(basis, address, out uri);
            }
            else
            {
                Uri.TryCreate(address, UriKind.Absolute, out uri);
            }
        }

        var request = new MarkdownResourceRequest(
            image ? MarkdownResourceKind.Image : MarkdownResourceKind.Link, address ?? "", location, uri, ownerId);
        if (configuration?.ResolveResource is not { } resolve)
        {
            return request;
        }

        try
        {
            var resolved = resolve(request);
            return request with
            {
                ResolvedUri = resolved is { IsAbsoluteUri: true }
                              && configuration.ResourceTransfer?.Contains(resolved.OriginalString) != true
                    ? resolved
                    : null
            };
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            recovery?.Report(MarkdownFailureStage.Host, "ResolveResource", MarkdownRecovery.Skipped, error);
            return request with { ResolvedUri = null };
        }
    }

    internal static Uri? Resolve(
        string? address,
        Uri? location,
        bool image = false,
        MarkdownConfiguration? configuration = null,
        Guid? ownerId = null)
    {
        return Allowed(Request(address, location, configuration, image, ownerId: ownerId).ResolvedUri, location, image, address);
    }

    private static Uri? Allowed(Uri? uri, Uri? location, bool image, string? address)
    {
        if (uri is null || uri.Scheme is "file" or "ms-appx" && !HasSafeSeparators(address.AsSpan()))
        {
            return null;
        }

        if (image
            && location is { IsAbsoluteUri: true, Scheme: "http" or "https" }
            && (uri.Scheme is not ("http" or "https")
                || uri.IsLoopback
                || uri.HostNameType == UriHostNameType.Dns && !uri.IdnHost.TrimEnd('.').Contains('.')
                || IPAddress.TryParse(uri.IdnHost, out var ip) && !IsPublicImageAddress(ip)))
        {
            return null;
        }

        return uri.Scheme switch
        {
            "http" or "https" => uri,
            "mailto" when !image => uri,
            "ms-appx" when image && HasSafeSeparators(uri.OriginalString) => uri,
            "file" when image && location is { IsAbsoluteUri: true, IsFile: true } && IsLocalFile(location) && IsLocalFile(uri) => uri,
            _ => null,
        };
    }

    private static bool HasSafeSeparators(ReadOnlySpan<char> path)
    {
        // File URIs normalize encoded separators before exposing AbsolutePath.
        var suffix = path.IndexOfAny('?', '#');
        if (suffix >= 0)
        {
            path = path[..suffix];
        }

        return !path.Contains("%2f", StringComparison.OrdinalIgnoreCase) && !path.Contains("%5c", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsLocalFile(Uri uri)
    {
        return uri.IsFile
               && !uri.IsUnc
               && HasSafeSeparators(uri.OriginalString)
               && uri.LocalPath is [var drive, ':', '\\' or '/', ..]
               && char.IsAsciiLetter(drive);
    }

    // Win2D callbacks can enter the UI thread without installing a XAML synchronization context.
    internal static Task StartOnUI(Microsoft.UI.Dispatching.DispatcherQueue queue, Func<Task> action)
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(queue));
        try
        {
            return action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    internal static (string? Fragment, Uri? External) LinkDestination(MarkdownResourceRequest request, MarkdownConfiguration? configuration)
    {
        if (configuration?.ResourceTransfer?.Contains(request.Address) == true)
        {
            return default;
        }

        if (request.ResolvedUri is { Fragment.Length: > 0 } resolved && resolved.Equals(request.DocumentUri))
        {
            return (resolved.Fragment, null);
        }

        if (request.Address.StartsWith('#')
            && (configuration?.ResolveResource is null || request.ResolvedUri is null && request.DocumentUri is null))
        {
            return (request.Address, null);
        }

        return (null, Allowed(request.ResolvedUri, request.DocumentUri, false, request.Address));
    }

    internal static MarkdownResourceRequest? LinkRequest(
        string address,
        Uri? location,
        MarkdownConfiguration? configuration,
        MarkdownRecoveryLog? recovery,
        Guid? ownerId)
    {
        if (configuration?.ResourceTransfer is { } transfer && transfer.Contains(address))
        {
            return transfer.CanRead(ownerId, address) ? new(MarkdownResourceKind.Link, address, location, null, ownerId) : null;
        }

        return Request(address, location, configuration, recovery: recovery, ownerId: ownerId);
    }

    internal static async Task ActivateLinkAsync(
        string address,
        Uri? location,
        MarkdownConfiguration? configuration,
        Action<string> fragment,
        MarkdownRecoveryLog? recovery = null,
        Guid? ownerId = null)
    {
        if (LinkRequest(address, location, configuration, recovery, ownerId) is not { } request)
        {
            return;
        }

        try
        {
            if (configuration?.HandleLink?.Invoke(request) == true)
            {
                return;
            }

            var target = LinkDestination(request, configuration);
            if (target.Fragment is { } anchor)
            {
                fragment(anchor);
            }
            else if (target.External is { } uri)
            {
                await Launcher.LaunchUriAsync(uri);
            }
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            recovery?.Report(MarkdownFailureStage.Host, "ActivateLink", MarkdownRecovery.Skipped, error);
        }
    }

    internal static FrameworkElement Image(
        string? address,
        Uri? location,
        string alternative,
        string? title,
        bool thumbnail = false,
        double? maxSize = null,
        MarkdownImageSource? dimensions = null,
        double? previewHeight = null,
        MarkdownConfiguration? configuration = null,
        MarkdownImagePlacement? placement = null,
        FrameworkElement? themeOwner = null,
        MarkdownRecoveryLog? recovery = null,
        Guid? ownerId = null)
    {
        var image = dimensions ?? new(address, alternative, title ?? "");
        var label = string.IsNullOrEmpty(alternative) ? WinUIResourceStrings.Get("Image") : alternative;
        var sized = placement.HasValue || image.Width.Length != 0 || image.Height.Length != 0 || configuration is not null;
        Panel host = sized
            ? new ImageFrame(
                image, maxSize ?? InlineImageSize, previewHeight, placement ?? MarkdownImagePlacement.Inline, configuration, recovery)
            : new Grid();
        host.HorizontalAlignment = HorizontalAlignment.Left;
        var provider = configuration?.OpenImageAsync;
        var picture = sized
            ? new Image { Stretch = image.EmojiShortcode is not null ? Stretch.Uniform : Stretch.Fill }
            : new Image
            {
                Stretch = Stretch.Uniform,
                MaxWidth = maxSize ?? double.PositiveInfinity,
                MaxHeight = previewHeight ?? maxSize ?? 300,
                HorizontalAlignment = HorizontalAlignment.Left
            };
        if (sized)
        {
            picture.ImageOpened += (_, _) => host.InvalidateMeasure();
        }

        AutomationProperties.SetName(picture, label);
        host.Children.Add(picture);
        if (!string.IsNullOrWhiteSpace(title))
        {
            ToolTipService.SetToolTip(host, title);
        }

        string? requestedAddress = null;
        bool requested = false;
        bool isSvg = false;
        MarkdownSvgDocument? vectorDocument = null;
        IMarkdownSvgRenderer? renderedWith = null;
        CancellationTokenSource? loading = null;
        var owner = themeOwner ?? host;
        ElementLifetime.Observe(host, Attach, Detach, StartLoad);
        return host;

        void Attach()
        {
            if (image.PictureSources != default)
            {
                owner.ActualThemeChanged += ThemeChanged;
            }

            if (configuration is not null)
            {
                configuration.PropertyChanged += RendererChanged;
            }
        }

        void Detach()
        {
            if (image.PictureSources != default)
            {
                owner.ActualThemeChanged -= ThemeChanged;
            }

            if (configuration is not null)
            {
                configuration.PropertyChanged -= RendererChanged;
            }

            var previous = loading;
            if (previous is null)
            {
                return;
            }

            // A reused inline can still be waiting for layout when the dispatcher runs.
            host.DispatcherQueue.TryEnqueue(() =>
            {
                if (ElementLifetime.IsConnected(host) || !ReferenceEquals(loading, previous))
                {
                    return;
                }

                loading = null;
                requested = false;
                previous.Cancel();
            });
        }

        void StartLoad()
        {
            _ = StartOnUI(host.DispatcherQueue, Load);
        }

        void ThemeChanged(FrameworkElement sender, object args)
        {
            StartLoad();
        }

        void RendererChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (isSvg && args.PropertyName is nameof(MarkdownConfiguration.SvgRenderer) or nameof(MarkdownConfiguration.MeasureImage))
            {
                requested = false;
                StartLoad();
            }
        }

        async Task Load()
        {
            var selected = image.PictureSources == default ? address : image.AddressFor(owner.ActualTheme);
            if (requested && requestedAddress == selected && (!isSvg || ReferenceEquals(renderedWith, configuration?.SvgRenderer)))
            {
                return;
            }

            requested = true;
            if (host is ImageFrame loadingFrame)
            {
                loadingFrame.LoadFailed = false;
            }

            if (requestedAddress != selected)
            {
                vectorDocument = null;
            }

            requestedAddress = selected;
            isSvg = false;
            loading?.Cancel();
            using var attempt = new CancellationTokenSource();
            loading = attempt;
            try
            {
                var request = ImageRequest(image, location, selected, configuration, recovery, ownerId);
                if (configuration?.ResourceTransfer?.CanRead(ownerId, request.Address) == false)
                {
                    ShowFallback();
                    return;
                }

                var uri = Allowed(request.ResolvedUri, location, true, request.Address);
                using var supplied = provider is null || vectorDocument is not null
                    ? null
                    : await OpenOverrideAsync(provider, request, attempt.Token, recovery);
                using var original = vectorDocument is null && supplied is null ? await OpenUriAsync(uri, location, attempt.Token) : null;
                var stream = supplied ?? original;
                if (attempt.IsCancellationRequested)
                {
                    return;
                }

                if (stream is null && vectorDocument is null)
                {
                    ShowFallback();
                    return;
                }

                ImageSource decoded;
                Size natural;
                var vector = vectorDocument is not null || await IsSvgAsync(stream!, attempt.Token);
                if (attempt.IsCancellationRequested)
                {
                    return;
                }

                isSvg = vector;
                if (isSvg)
                {
                    renderedWith = configuration?.SvgRenderer;
                    var parsed = vectorDocument ?? await MarkdownSvgDocument.ReadAsync(stream!, attempt.Token);
                    attempt.Token.ThrowIfCancellationRequested();
                    vectorDocument = parsed;
                    var svg = await parsed.RenderAsync(
                        renderedWith, request, owner.XamlRoot?.RasterizationScale ?? 1, owner.ActualWidth, attempt.Token,
                        configuration?.MeasureImage, placement ?? MarkdownImagePlacement.Inline, maxSize ?? InlineImageSize, recovery);
                    if (attempt.IsCancellationRequested)
                    {
                        return;
                    }

                    natural = svg.IntrinsicSize;
                    decoded = svg.ToImageSource();
                }
                else
                {
                    var header = await MarkdownContentLimits.ReadBitmapHeaderAsync(stream!, attempt.Token);
                    natural = new(header.OrientedPixelWidth, header.OrientedPixelHeight);
                    if (supplied is null && uri?.Scheme is "file" or "ms-appx")
                    {
                        var bitmap = new BitmapImage(uri);
                        bitmap.ImageFailed += (_, _) =>
                        {
                            if (requestedAddress == selected && ReferenceEquals(picture.Source, bitmap))
                            {
                                ShowFallback();
                            }
                        };
                        decoded = bitmap;
                    }
                    else
                    {
                        var bitmap = new BitmapImage();
                        await bitmap.SetSourceAsync(stream!).AsTask(attempt.Token);
                        decoded = bitmap;
                    }
                }

                if (attempt.IsCancellationRequested)
                {
                    return;
                }

                if (host is ImageFrame frame)
                {
                    frame.Intrinsic = natural;
                }

                ShowPicture(decoded);
                host.InvalidateMeasure();
            }
            catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
            {
                if (!attempt.IsCancellationRequested)
                {
                    ShowFallback();
                }
            }
            finally
            {
                if (ReferenceEquals(loading, attempt))
                {
                    loading = null;
                }
            }
        }

        void ShowPicture(ImageSource source)
        {
            if (!ReferenceEquals(picture.Source, source))
            {
                picture.Source = source;
            }

            if (!host.Children.Contains(picture))
            {
                host.Children.Clear();
                host.Children.Add(picture);
            }
        }

        void ShowFallback()
        {
            if (host is ImageFrame frame)
            {
                frame.Intrinsic = null;
                frame.LoadFailed = true;
            }

            picture.Source = null;
            var detail = configuration?.ResourceTransfer?.Contains(requestedAddress) == true ? null : requestedAddress;
            if (image.EmojiShortcode is { } shortcode)
            {
                host.Children.Clear();
                host.Children.Add(new TextBlock { Text = shortcode, FontSize = maxSize ?? 16 });
            }
            else if (host.Children.FirstOrDefault() is MarkdownImageFallback existing)
            {
                existing.Describe(image, detail);
            }
            else
            {
                var fallback = new MarkdownImageFallback(image, detail);
                if (thumbnail)
                {
                    fallback.MaxWidth = fallback.MaxHeight = maxSize ?? InlineImageSize;
                }

                host.Children.Clear();
                host.Children.Add(fallback);
            }

            host.InvalidateMeasure();
        }
    }

    internal static async Task<bool> IsSvgAsync(IRandomAccessStream stream, CancellationToken token)
    {
        if (stream.Size > MarkdownContentLimits.ImageBytes)
        {
            throw new InvalidDataException("Image exceeds the encoded size limit.");
        }

        // SVG can start with a byte order mark, whitespace, or an XML prolog.
        var input = stream.AsStreamForRead(0);
        try
        {
            using var reader = new StreamReader(input, System.Text.Encoding.UTF8, true, 256, leaveOpen: true);
            var prefix = new char[64];
            int length;
            while ((length = await reader.ReadAsync(prefix.AsMemory(), token)) > 0)
            {
                for (var i = 0; i < length; i++)
                {
                    if (char.IsWhiteSpace(prefix[i]))
                    {
                        continue;
                    }

                    if (prefix[i] != '<')
                    {
                        return false;
                    }

                    input.Position = 0;
                    using var xml = System.Xml.XmlReader.Create(
                        input,
                        new System.Xml.XmlReaderSettings
                        {
                            Async = true,
                            DtdProcessing = System.Xml.DtdProcessing.Ignore,
                            XmlResolver = null,
                            MaxCharactersInDocument = MarkdownContentLimits.SvgCharacters
                        });
                    return await xml.MoveToContentAsync() == System.Xml.XmlNodeType.Element && xml.LocalName == "svg";
                }
            }

            return false;
        }
        finally
        {
            input.Position = 0;
        }
    }

    internal static async Task<IRandomAccessStream?> OpenImageDataAsync(
        MarkdownImageRequest request,
        Func<MarkdownImageRequest, CancellationToken, Task<Stream?>>? provider,
        CancellationToken token,
        MarkdownRecoveryLog? recovery = null,
        MarkdownResourceTransfer? transfer = null)
    {
        if (!CanReadImage(request, transfer, token))
        {
            return null;
        }

        return (await OpenAuthorizedImageDataAsync(request, provider, token, recovery)).Stream;
    }

    internal static async Task<(IRandomAccessStream? Stream, bool FromProvider)> OpenAuthorizedImageDataAsync(
        MarkdownImageRequest request,
        Func<MarkdownImageRequest, CancellationToken, Task<Stream?>>? provider,
        CancellationToken token,
        MarkdownRecoveryLog? recovery = null,
        Func<ValueTask<bool>>? stillNeeded = null)
    {
        token.ThrowIfCancellationRequested();
        if (stillNeeded is not null && !await stillNeeded())
        {
            return default;
        }

        if (provider is not null && await OpenOverrideAsync(provider, request, token, recovery, stillNeeded) is { } supplied)
        {
            return (supplied, true);
        }

        if (stillNeeded is not null && !await stillNeeded())
        {
            return default;
        }

        var uri = Allowed(request.ResolvedUri, request.DocumentUri, true, request.Address);
        return (await OpenUriAsync(uri, request.DocumentUri, token), false);
    }

    internal static bool CanReadImage(MarkdownImageRequest request, MarkdownResourceTransfer? transfer, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var allowed = transfer?.CanRead(request.ResourceOwnerId, request.Address) != false;
        token.ThrowIfCancellationRequested();
        return allowed;
    }

    private static async Task<IRandomAccessStream?> OpenUriAsync(Uri? uri, Uri? documentUri, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (uri is null)
        {
            return null;
        }

        if (uri.Scheme is "file" or "ms-appx")
        {
            // Shell file lookup can pump messages and reenter an active XAML layout pass on the UI thread.
            return await Task.Run(
                async () =>
                {
                    var file = await MarkdownClipboard.ImageFileAsync(uri, token).ConfigureAwait(false);
                    return await file.OpenReadAsync().AsTask(token).ConfigureAwait(false);
                }, token).ConfigureAwait(false);
        }

        var client = documentUri is { IsAbsoluteUri: true, Scheme: "http" or "https" } ? PublicImages : Images;
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MarkdownContentLimits.ImageBytes)
        {
            throw new InvalidDataException("Image exceeds the encoded size limit.");
        }

        using var body = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return await CopyImageAsync(body, token).ConfigureAwait(false);
    }

    internal static MarkdownImageRequest ImageRequest(
        MarkdownImageSource image,
        Uri? location,
        string? selectedAddress,
        MarkdownConfiguration? configuration = null,
        MarkdownRecoveryLog? recovery = null,
        Guid? ownerId = null)
    {
        var resource = Request(selectedAddress ?? image.Url, location, configuration, image: true, recovery: recovery, ownerId: ownerId);
        return new(image, resource.Address, location, resource.ResolvedUri, ownerId);
    }

    internal static async Task<IRandomAccessStream?> OpenOverrideAsync(
        Func<MarkdownImageRequest, CancellationToken, Task<Stream?>> provider,
        MarkdownImageRequest request,
        CancellationToken token,
        MarkdownRecoveryLog? recovery = null,
        Func<ValueTask<bool>>? stillNeeded = null)
    {
        Stream? source;
        Task<Stream?>? pending = null;
        try
        {
            pending = provider(request, token);
            source = await pending.WaitAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested && pending is not null)
        {
            // A noncooperative provider must not retain the viewer through its await continuation.
            _ = DisposeLateStreamAsync(pending);
            throw;
        }
        catch (Exception error) when (!token.IsCancellationRequested && MarkdownRecoveryLog.CanRecover(error))
        {
            recovery?.Report(MarkdownFailureStage.Host, "OpenImageAsync", MarkdownRecovery.Placeholder, error);
            throw;
        }

        if (source is null)
        {
            return null;
        }

        using (source)
        {
            token.ThrowIfCancellationRequested();
            if (stillNeeded is not null && !await stillNeeded())
            {
                return null;
            }

            if (source.CanSeek)
            {
                if (source.Length > MarkdownContentLimits.ImageBytes)
                {
                    throw new InvalidDataException("Image exceeds the encoded size limit.");
                }

                source.Position = 0;
            }

            return await CopyImageAsync(source, token).ConfigureAwait(false);
        }
    }

    private static async Task DisposeLateStreamAsync(Task<Stream?> pending)
    {
        try
        {
            using var stream = await pending.ConfigureAwait(false);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            // The request has already been canceled.
        }
    }

    private static async Task<IRandomAccessStream> CopyImageAsync(Stream input, CancellationToken token)
    {
        var output = new InMemoryRandomAccessStream();
        try
        {
            using var writer = output.GetOutputStreamAt(0).AsStreamForWrite();
            var buffer = new byte[81920];
            long total = 0;
            while (true)
            {
                // A stream can ignore cancellation. Leave the outstanding read its own buffer.
                var read = input.ReadAsync(buffer, token);
                var count = read.IsCompletedSuccessfully ? read.Result : await read.AsTask().WaitAsync(token).ConfigureAwait(false);
                if (count == 0)
                {
                    break;
                }

                total += count;
                if (total > MarkdownContentLimits.ImageBytes)
                {
                    throw new InvalidDataException("Image exceeds the encoded size limit.");
                }

                await writer.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
            }

            await writer.FlushAsync(token).ConfigureAwait(false);
            output.Seek(0);
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    internal static bool IsFailedImage(FrameworkElement element)
    {
        return element is ImageFrame { LoadFailed: true };
    }

    private sealed partial class ImageFrame(
        MarkdownImageSource image,
        double thumbnail,
        double? previewHeight,
        MarkdownImagePlacement placement,
        MarkdownConfiguration? configuration,
        MarkdownRecoveryLog? recovery) : Panel
    {
        internal Size? Intrinsic { get; set; }

        internal bool LoadFailed { get; set; }

        [WinRT.DynamicWindowsRuntimeCast(typeof(Image))]
        protected override Size MeasureOverride(Size availableSize)
        {
            var measure = configuration?.MeasureImage;
            var child = this.Children[0];
            if (image.EmojiShortcode is not null)
            {
                if (child is not Microsoft.UI.Xaml.Controls.Image)
                {
                    child.Measure(availableSize);
                    return child.DesiredSize;
                }

                var square = image.Measure(this.Intrinsic, availableSize.Width, thumbnail, placement);
                child.Measure(square);
                return square;
            }

            var intrinsic = this.Intrinsic.GetValueOrDefault();
            if (this.Intrinsic is null && child is Image)
            {
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                intrinsic = child.DesiredSize;
            }

            var percent = image.Width.TrimEnd().EndsWith('%');
            var available = double.IsFinite(availableSize.Width) ? availableSize.Width :
                percent ? Math.Max(thumbnail, intrinsic.Width) : 32768;
            if (double.IsFinite(this.MaxWidth))
            {
                available = measure is not null || percent ? this.MaxWidth : Math.Min(available, this.MaxWidth);
            }

            var size = image.Measure(
                intrinsic.Width > 0 && intrinsic.Height > 0 ? intrinsic : null, available, thumbnail, placement, measure,
                unavailable: child is MarkdownImageFallback, recovery: recovery);
            var fit = previewHeight is { } max && size.Height > max ? max / size.Height : 1;
            size = new(size.Width * fit, size.Height * fit);
            child.Measure(size);
            return size;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            this.Children[0].Arrange(new Rect(new Point(), finalSize));
            return finalSize;
        }
    }
}
