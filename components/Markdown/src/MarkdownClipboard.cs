// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed record MarkdownClipboard(
    string Text,
    string Markdown,
    string? ImageAddress = null,
    MarkdownImageSource? Picture = null,
    MarkdownTableClipboard? Table = null)
{
    internal const string TransferFormat = "JPSoftworks.DesktopToolkit.Markdown.ResourceTransfer";
    internal const string MarkdownFormat = "text/markdown";
    internal const string ImageSourceFormat = "JPSoftworks.DesktopToolkit.Markdown.ImageSource";

    internal static MarkdownClipboard Image(MarkdownElementEdit image)
    {
        return new(string.Empty, image.Markdown, ImageAddress: image.Address, Picture: image.Picture);
    }

    internal static IEnumerable<(string Key, Action Copy)> Commands(
        MarkdownElementEdit item,
        Uri? location,
        MarkdownFeatures features = MarkdownFeatures.GitHub,
        MarkdownConfiguration? configuration = null,
        FrameworkElement? owner = null)
    {
        var id = owner switch
        {
            MarkdownEditor editor => editor.ResourceOwnerId,
            MarkdownViewer viewer => viewer.ResourceOwnerId,
            _ => null
        };
        var policy = configuration?.ResourceTransfer;
        if (item.Picture?.EmojiShortcode is { } shortcode)
        {
            yield return ("CopyEmojiShortcode", () => CopyText(shortcode));
            yield break;
        }

        if (item.IsImage)
        {
            yield return ("CopyImage", async () => await Image(item).CopyAsync(location, features, configuration, owner?.ActualTheme, id));
            yield return ("CopyImageAsMarkdown", () =>
            {
                try
                {
                    Write(
                        new MarkdownClipboard(item.Markdown, item.Markdown).Package(
                            location, features, configuration?.EmojiProvider, configuration, id));
                }
                catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
                {
                }
            });
        }

        var address = item.IsImage && owner is not null ? item.Picture?.AddressFor(owner.ActualTheme) ?? item.Address : item.Address;
        if (policy?.Contains(address) != true)
        {
            yield return (item.IsImage ? "CopyImageAddress" : "CopyLinkAddress", () => CopyText(address));
        }

        if (item.IsImage && item.Label.Length != 0 && policy?.Contains(item.Label) != true)
        {
            yield return ("CopyAlternativeText", () => CopyText(item.Label));
        }

        if (item.Title.Length != 0 && policy?.Contains(item.Title) != true)
        {
            yield return ("CopyTitle", () => CopyText(item.Title));
        }
    }

    internal async Task<bool> CopyAsync(
        Uri? location,
        MarkdownFeatures features,
        MarkdownConfiguration? configuration,
        ElementTheme? theme = null,
        Guid? ownerId = null)
    {
        try
        {
            return Write(await this.PackageAsync(location, features, configuration, theme, ownerId));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return false;
        }
    }

    internal MarkdownClipboard ForTheme(ElementTheme theme)
    {
        return this.ImageAddress is not null && this.Picture?.AddressFor(theme) is { } selected && selected != this.ImageAddress
            ? this with { ImageAddress = selected }
            : this;
    }

    internal async Task<DataPackage> PackageAsync(
        Uri? location,
        MarkdownFeatures features,
        MarkdownConfiguration? configuration,
        ElementTheme? theme = null,
        Guid? ownerId = null)
    {
        var item = theme is { } active ? this.ForTheme(active) : this;
        var data = item.Package(location, features, configuration?.EmojiProvider, configuration, ownerId);
        if (item.ImageAddress is null || data.GetView().Contains(TransferFormat))
        {
            return data;
        }

        var picture = item.Picture ?? new(item.ImageAddress, "");
        var request = MarkdownMedia.ImageRequest(picture, location, item.ImageAddress, configuration, ownerId: ownerId);
        try
        {
            using var stream = await MarkdownMedia.OpenImageDataAsync(
                request, configuration?.OpenImageAsync, CancellationToken.None, transfer: configuration?.ResourceTransfer);
            if (stream is null)
            {
                return data;
            }

            if (await MarkdownMedia.IsSvgAsync(stream, CancellationToken.None))
            {
                data.SetData("image/svg+xml", stream.CloneStream());
            }
            else
            {
                data.SetBitmap(RandomAccessStreamReference.CreateFromStream(stream.CloneStream()));
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
        }

        return data;
    }

    internal DataPackage Package(
        Uri? location,
        MarkdownFeatures features = MarkdownFeatures.GitHub,
        IMarkdownEmojiProvider? emojiProvider = null,
        MarkdownConfiguration? configuration = null,
        Guid? ownerId = null)
    {
        var data = new DataPackage { RequestedOperation = DataPackageOperation.Copy };
        var policy = configuration?.ResourceTransfer;
        if (policy is not null)
        {
            var fragment = MarkdownDocumentSnapshot.Parse(this.Markdown, features, emojiProvider, configuration?.Registry);
            if (!policy.Accepts(ownerId, fragment))
            {
                throw new InvalidOperationException("Cannot transfer this fragment.");
            }

            if (policy.Contains(this.Markdown)
                || policy.Contains(this.Text)
                || policy.Contains(this.ImageAddress)
                || fragment.Resources.Destinations.Any(d => policy.Contains(d.Address)))
            {
                if (ownerId is not { } id
                    || policy.PrepareCopy?.Invoke(new(id, fragment, this.Text)) is not { } copy
                    || string.IsNullOrWhiteSpace(copy.Handle)
                    || copy.Handle.Length > 1024
                    || policy.Contains(copy.Handle))
                {
                    throw new InvalidOperationException("Private copy declined.");
                }

                SetMarkdown(TransferFormat, copy.Handle);
                if (!string.IsNullOrEmpty(copy.FallbackText) && !policy.Contains(copy.FallbackText))
                {
                    data.SetText(copy.FallbackText);
                }

                if (this.ImageAddress is { } address && copy.ImageContentType is { } mime)
                {
                    var request = MarkdownMedia.ImageRequest(
                        this.Picture ?? new(address, ""), location, address, configuration, ownerId: id);
                    OfferImage(data, request, mime, configuration!.OpenImageAsync, policy);
                }

                return data;
            }
        }

        if (this.ImageAddress is null)
        {
            data.SetText(this.Text);
            var html = this.Table?.Html(location, configuration, ownerId: ownerId)
                       ?? MarkdownSyntax.ClipboardHtml(this.Markdown, location, features, emojiProvider, configuration, ownerId);
            if (policy?.Contains(html) != true)
            {
                data.SetHtmlFormat(HtmlFormatHelper.CreateHtmlFormat(html));
            }
        }

        SetMarkdown(this.ImageAddress is null ? MarkdownFormat : ImageSourceFormat, this.Markdown);
        return data;

        void SetMarkdown(string format, string value)
        {
            using var buffer = new InMemoryRandomAccessStream();
            using (var output = buffer.GetOutputStreamAt(0).AsStreamForWrite())
            {
                output.Write(Encoding.UTF8.GetBytes(value));
                output.Flush();
            }

            data.SetData(format, buffer.CloneStream());
        }
    }

    private static void OfferImage(
        DataPackage data,
        MarkdownImageRequest request,
        string contentType,
        Func<MarkdownImageRequest, CancellationToken, Task<Stream?>>? provider,
        MarkdownResourceTransfer policy)
    {
        var svg = contentType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase);
        data.SetDataProvider(
            svg ? "image/svg+xml" : StandardDataFormats.Bitmap, async offered =>
            {
                try
                {
                    var deferral = offered.GetDeferral();
                    try
                    {
                        using var stream = await MarkdownMedia.OpenImageDataAsync(
                            request, provider, CancellationToken.None, transfer: policy);
                        if (stream is null || svg != await MarkdownMedia.IsSvgAsync(stream, CancellationToken.None))
                        {
                            return;
                        }

                        if (svg)
                        {
                            offered.SetData(stream.CloneStream());
                        }
                        else
                        {
                            offered.SetData(RandomAccessStreamReference.CreateFromStream(stream.CloneStream()));
                        }
                    }
                    finally
                    {
                        deferral.Complete();
                    }
                }
                catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
                {
                }
            });
    }

    internal static async Task<StorageFile> ImageFileAsync(Uri image, CancellationToken token)
    {
        if (image.IsFile)
        {
            if (!MarkdownMedia.IsLocalFile(image))
            {
                throw new UnauthorizedAccessException();
            }

            return await StorageFile.GetFileFromPathAsync(image.LocalPath).AsTask(token).ConfigureAwait(false);
        }

        if (MarkdownMedia.Resolve(image.OriginalString, null, true)?.Scheme != "ms-appx")
        {
            throw new UnauthorizedAccessException();
        }

        if (image.Host.Length == 0)
        {
            // Loose WinUI apps resolve ms-appx assets relative to the executable.
            var root = Path.GetFullPath(AppContext.BaseDirectory);
            var path = Path.GetFullPath(Uri.UnescapeDataString(image.AbsolutePath).TrimStart('/'), root);
            var relative = Path.GetRelativePath(root, path);
            if (Path.IsPathRooted(relative)
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || relative == "..")
            {
                throw new UnauthorizedAccessException();
            }

            if (File.Exists(path))
            {
                return await StorageFile.GetFileFromPathAsync(path).AsTask(token).ConfigureAwait(false);
            }
        }

        return await StorageFile.GetFileFromApplicationUriAsync(image).AsTask(token).ConfigureAwait(false);
    }

    internal static async Task<string?> ReadMarkdownAsync(DataPackageView data)
    {
        var format = data.Contains(ImageSourceFormat) ? ImageSourceFormat : MarkdownFormat;
        return await ReadFormatAsync(data, format);
    }

    internal static async Task<string?> ReadFormatAsync(DataPackageView data, string format)
    {
        var value = await data.GetDataAsync(format);
        if (value is string text)
        {
            return text;
        }

        if (value is not IRandomAccessStream stream || format == TransferFormat && stream.Size > 4096)
        {
            return null;
        }

        Stream input;
        try
        {
            input = stream.GetInputStreamAt(0).AsStreamForRead();
        }
        catch (NotSupportedException)
        {
            stream.Seek(0);
            using var original = new StreamReader(stream.AsStreamForRead(), Encoding.UTF8, leaveOpen: true);
            return await original.ReadToEndAsync();
        }

        using var reader = new StreamReader(input, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    internal static bool Write(DataPackage data)
    {
        try
        {
            Clipboard.SetContent(data);
            return true;
        }
        catch (Exception ex) when (Unavailable(ex))
        {
            return false;
        }
    }

    internal static bool Unavailable(Exception error)
    {
        return error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException
            or OperationCanceledException or System.Runtime.InteropServices.COMException;
    }

    internal static bool CopyText(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        return Write(data);
    }
}
