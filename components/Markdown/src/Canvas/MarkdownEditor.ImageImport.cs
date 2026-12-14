// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private CancellationTokenSource? _imageImport;
    private CancellationTokenSource? _resourceImport;
    private long _transferVersion;
    private Task<ImageFile?>? _draggedImageFile;

    private void InvalidateTransfers()
    {
        this._transferVersion++;
        CancelImport(this._resourceImport);
        CancelImport(this._imageImport);
    }

    private static void CancelImport(CancellationTokenSource? pending)
    {
        try
        {
            pending?.Cancel();
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
        }
    }

    private void ConnectImageImport()
    {
        this._extent.AllowDrop = true;
        this._extent.DragEnter += async (_, args) =>
        {
            this._draggedImageFile = null;
            if (this.Configuration?.ImportImageAsync is null
                || this.IsReadOnly
                || !args.DataView.Contains(StandardDataFormats.StorageItems))
            {
                return;
            }

            var wait = args.GetDeferral();
            try
            {
                await (this._draggedImageFile = FindImageFileAsync(args.DataView, CancellationToken.None));
            }
            finally
            {
                wait.Complete();
            }
        };
        this._extent.DragLeave += (_, _) => this._draggedImageFile = null;
        this._extent.DragOver += (sender, args) =>
        {
            if (!this.CanDropImage(args, out _, out _))
            {
                return;
            }

            args.AcceptedOperation = DataPackageOperation.Copy;
            args.Handled = true;
        };
        this._extent.Drop += async (_, args) =>
        {
            this.FlushInput();
            var accepted = this.CanDropImage(args, out var position, out var trailing);
            var file = this._draggedImageFile;
            this._draggedImageFile = null;
            if (!accepted)
            {
                return;
            }

            args.Handled = true;
            var wait = args.GetDeferral();
            try
            {
                var result = await this.TryImportImageAsync(args.DataView, position, trailing, file);
                args.AcceptedOperation = result == ImageImportResult.Inserted ? DataPackageOperation.Copy : DataPackageOperation.None;
            }
            finally
            {
                wait.Complete();
            }
        };
        ElementLifetime.OnDetached(
            this, () =>
            {
                this._draggedImageFile = null;
                this.InvalidateTransfers();
            });
        this.Session.Changed += (_, _) => this.InvalidateTransfers();
        this.Session.SelectionChanged += (_, _) => this.InvalidateTransfers();
    }

    private bool CanDropImage(DragEventArgs args, out int position, out bool trailing)
    {
        position = 0;
        trailing = false;
        if (this.Configuration?.ImportImageAsync is null
            || this.IsReadOnly
            || this._arranged != this.Session.Document
            || this._layout is not { } layout
            || !args.DataView.Contains(StandardDataFormats.Bitmap)
            && this._draggedImageFile is not { IsCompletedSuccessfully: true, Result: not null })
        {
            return false;
        }

        (position, trailing, _) = layout.Hit(args.GetPosition(this._extent));
        return this.Session.ImageImportTarget(position, trailing) is not null;
    }

    internal async Task<bool> ImportImageAsync(DataPackageView data, int? dropPosition = null, bool trailing = false)
    {
        return await this.TryImportImageAsync(data, dropPosition, trailing) == ImageImportResult.Inserted;
    }

    /// <summary>Imports an image file through <see cref="MarkdownConfiguration.ImportImageAsync"/> and inserts it at the caret.</summary>
    /// <param name="file">An image file, for example from a file picker.</param>
    /// <returns><see langword="true"/> when the image was inserted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    public Task<bool> InsertImageAsync(StorageFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var package = new DataPackage();
        package.SetStorageItems(new List<IStorageItem> { file }, readOnly: true);
        return this.ImportImageAsync(package.GetView());
    }

    private async Task<ImageImportResult> TryImportImageAsync(
        DataPackageView data,
        int? dropPosition,
        bool trailing,
        Task<ImageFile?>? draggedFile = null)
    {
        this.FlushInput();
        var doc = this.Session.Document;
        var selection = this.Session.Selection;
        var location = this.DocumentUri;
        var ownerId = this.ResourceOwnerId;
        if (this.IsReadOnly
            || this.Configuration?.ImportImageAsync is not { } import
            || !(data.Contains(StandardDataFormats.StorageItems) || data.Contains(StandardDataFormats.Bitmap))
            || this.Session.ImageImportTarget(dropPosition, trailing) is not { } target)
        {
            return ImageImportResult.Unsupported;
        }

        CancelImport(this._imageImport);
        using var pending = new CancellationTokenSource();
        this._imageImport = pending;
        var requested = false;
        try
        {
            var token = pending.Token;
            var file = draggedFile is null ? await FindImageFileAsync(data, token) : await draggedFile;
            using var input = await OpenImportAsync(data, file, token);
            token.ThrowIfCancellationRequested();
            if (input is null)
            {
                return ImageImportResult.Unsupported;
            }

            using var bytes = input.Data.AsStreamForRead();
            var request = new MarkdownImageImportRequest(bytes, input.Name, input.ContentType, input.Source, location, ownerId);
            requested = true;
            var image = await import(request, token);
            if (token.IsCancellationRequested
                || image is null
                || string.IsNullOrWhiteSpace(image.Url)
                || this.ResourceOwnerId != ownerId
                || this.Configuration?.ResourceTransfer?.CanRead(ownerId, image.Url) == false
                || image.Url.AsSpan().IndexOfAny('\r', '\n') >= 0
                || this.IsReadOnly
                || this.DocumentUri != location
                || this.Session.Document != doc
                || this.Session.Selection != selection
                || this.Configuration?.ImportImageAsync != import
                || this.Session.ImageImportTarget(dropPosition, trailing) != target)
            {
                return ImageImportResult.Canceled;
            }

            this._imageImport = null;
            return this.Session.InsertImportedImage(target, image) ? ImageImportResult.Inserted : ImageImportResult.Canceled;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return requested || pending.IsCancellationRequested ? ImageImportResult.Canceled : ImageImportResult.Unsupported;
        }
        finally
        {
            if (this._imageImport == pending)
            {
                this._imageImport = null;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(StorageFile))]
    private static async Task<ImageFile?> FindImageFileAsync(DataPackageView data, CancellationToken token)
    {
        if (!data.Contains(StandardDataFormats.StorageItems))
        {
            return null;
        }

        try
        {
            var items = await data.GetStorageItemsAsync().AsTask(token);
            if (items is not [StorageFile file])
            {
                return null;
            }

            var type = file.ContentType;
            if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                if (file.FileType.Equals(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    type = "image/svg+xml";
                }
                else if (type is "" or "application/octet-stream")
                {
                    type = BitmapDecoder.GetDecoderInformationEnumerator()
                               .FirstOrDefault(d => d.FileExtensions.Contains(file.FileType, StringComparer.OrdinalIgnoreCase))?.MimeTypes
                               .FirstOrDefault(t => t.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                           ?? "";
                }

                if (!type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
            }

            return new(file, type);
        }
        catch (Exception error) when (error is not OutOfMemoryException && !token.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task<ImportData?> OpenImportAsync(DataPackageView data, ImageFile? image, CancellationToken token)
    {
        if (image is { File: var file })
        {
            try
            {
                var stream = await file.OpenReadAsync().AsTask(token);
                if (stream.Size <= MarkdownContentLimits.ImageBytes)
                {
                    return new(stream, file.Name, image.ContentType, Uri.TryCreate(file.Path, UriKind.Absolute, out var uri) ? uri : null);
                }

                stream.Dispose();
            }
            catch (Exception error) when (error is not OutOfMemoryException && !token.IsCancellationRequested)
            {
            }
        }

        if (!data.Contains(StandardDataFormats.Bitmap))
        {
            return null;
        }

        var bitmap = await data.GetBitmapAsync().AsTask(token);
        using var original = await bitmap.OpenReadAsync().AsTask(token);
        var decoder = await MarkdownContentLimits.ReadBitmapHeaderAsync(original, token);
        using var pixels = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(token);
        var png = new InMemoryRandomAccessStream();
        try
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, png).AsTask(token);
            encoder.SetSoftwareBitmap(pixels);
            await encoder.FlushAsync().AsTask(token);
            if (png.Size > MarkdownContentLimits.ImageBytes)
            {
                throw new InvalidDataException("Imported image exceeds the encoded size limit.");
            }

            png.Seek(0);
            return new(png, "screenshot.png", "image/png", null);
        }
        catch
        {
            png.Dispose();
            throw;
        }
    }

    private enum ImageImportResult { Unsupported, Canceled, Inserted }

    private sealed partial record ImageFile(StorageFile File, string ContentType);

    private sealed partial record ImportData(IRandomAccessStream Data, string Name, string ContentType, Uri? Source) : IDisposable
    {
        public void Dispose()
        {
            this.Data.Dispose();
        }
    }
}
