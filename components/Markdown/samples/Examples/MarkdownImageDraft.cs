// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

/// <summary>One in-memory draft. History retains access to the original encoded bytes.</summary>
internal sealed class MarkdownImageDraft
{
    internal const string Prefix = "draft-asset:";
    private const long MaxBytes = 64 * 1024 * 1024;
    private const int MaxImages = 256;
    private static readonly SemaphoreSlim SaveGate = new(1);
    private static WeakReference<MarkdownImageDraft>? _clipboard;
    private readonly Dictionary<string, ImageData> _images = new(StringComparer.Ordinal);
    private Offer? _offer;
    private long _used;
    private long _reserved;
    private int _imports;
    private bool _discarded;

    internal Guid Id { get; } = Guid.NewGuid();

    internal int Count => this._images.Count;

    internal long ByteCount => this._used;

    internal MarkdownResourceTransfer Transfer { get; }

    internal MarkdownImageDraft()
    {
        this.Transfer = new(new[] { Prefix }, this.Owns)
        {
            GetImageDisplayName
                = request => request.ResourceOwnerId == this.Id ? this._images.GetValueOrDefault(request.Address)?.OriginalName : null,
            PrepareCopy = this.PrepareCopy,
            ImportAsync = this.ImportAsync,
        };
    }

    internal string? ExportPath(string address)
    {
        return this._images.GetValueOrDefault(address)?.Path;
    }

    internal void Discard()
    {
        this._discarded = true;
        this._offer = null;
        this._images.Clear();
        this._used = 0;
    }

    private bool Owns(Guid owner, string address)
    {
        return owner == this.Id && this._images.ContainsKey(address);
    }

    internal Task<Stream?> OpenAsync(MarkdownImageRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult<Stream?>(
            request.ResourceOwnerId == this.Id && this._images.TryGetValue(request.Address, out var image)
                ? new MemoryStream(image.Bytes, writable: false)
                : null);
    }

    internal async Task<MarkdownImageSource?> StageAsync(MarkdownImageImportRequest request, CancellationToken token)
    {
        if (this._discarded || request.ResourceOwnerId != this.Id)
        {
            return null;
        }

        token.ThrowIfCancellationRequested();
        var extension = request.ContentType.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/svg+xml" => ".svg",
            "image/gif" => ".gif",
            "image/bmp" => ".bmp",
            "image/webp" => ".webp",
            "image/tiff" => ".tif",
            "image/avif" => ".avif",
            "image/heic" => ".heic",
            "image/x-icon" or "image/vnd.microsoft.icon" => ".ico",
            _ => throw new InvalidDataException("This image format cannot be saved by the sample."),
        };
        this.CheckCapacity(1, 0);
        this._imports++;
        long reserved = 0;
        try
        {
            var input = request.Content;
            byte[] bytes;
            if (input.CanSeek)
            {
                var length = input.Length - input.Position;
                if (length <= 0)
                {
                    throw new InvalidDataException("The image is empty.");
                }

                Reserve(length);
                bytes = GC.AllocateUninitializedArray<byte>((int)length);
                await input.ReadExactlyAsync(bytes, token);
                if (input.Position != input.Length)
                {
                    throw new IOException("The image changed while being read.");
                }
            }
            else
            {
                using var copy = new MemoryStream();
                var buffer = new byte[81920];
                int count;
                while ((count = await input.ReadAsync(buffer, token)) > 0)
                {
                    Reserve(count);
                    copy.Write(buffer, 0, count);
                }

                if (copy.Length == 0)
                {
                    throw new InvalidDataException("The image is empty.");
                }

                bytes = copy.ToArray();
            }

            token.ThrowIfCancellationRequested();
            if (this._discarded)
            {
                return null;
            }

            var address = Prefix + Guid.NewGuid().ToString("N");
            var originalName = Path.GetFileName(request.FileName);
            var label = Path.GetFileNameWithoutExtension(originalName);
            var stem = new string(label.Take(40).Select(c => char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '-').ToArray()).Trim('-');
            this._images.Add(address, new(bytes, request.ContentType, originalName, stem.Length == 0 ? "image" : stem, extension));
            this._used += bytes.Length;
            return new(address, label);
        }
        finally
        {
            this._reserved -= reserved;
            this._imports--;
        }

        void Reserve(long count)
        {
            this.CheckCapacity(0, count);
            this._reserved += count;
            reserved += count;
        }
    }

    private void CheckCapacity(int count, long bytes)
    {
        if (this.Count + this._imports + count > MaxImages || bytes > MaxBytes - this._used - this._reserved)
        {
            throw new IOException(
                "This draft can hold 256 images or 64 MB, including undo history. Save a copy and reopen it to free memory.");
        }
    }

    internal int ActiveCount(MarkdownDocumentSnapshot document)
    {
        return document.Resources.Destinations.Where(d => d.IsActive && this._images.ContainsKey(d.Address)).Select(d => d.Address)
            .Distinct(StringComparer.Ordinal).Count();
    }

    private MarkdownResourceCopy? PrepareCopy(MarkdownResourceCopyRequest request)
    {
        if (this._discarded || request.ResourceOwnerId != this.Id)
        {
            return null;
        }

        var handle = Guid.NewGuid().ToString("N");
        this._offer = new(handle, request.Fragment, DateTimeOffset.UtcNow.AddMinutes(5));
        _clipboard = new(this);
        var tokens = request.Fragment.Resources.Destinations;
        var type = tokens.Count == 1 && this._images.TryGetValue(tokens[0].Address, out var image) ? image.Type : null;
        return new(handle, request.Text.Length == 0 ? "Image" : request.Text, type);
    }

    private Task<string?> ImportAsync(MarkdownResourcePasteRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (this._discarded
            || request.ResourceOwnerId != this.Id
            || _clipboard is null
            || !_clipboard.TryGetTarget(out var source)
            || source._offer is not { } offer
            || offer.Handle != request.Handle
            || offer.Expires <= DateTimeOffset.UtcNow)
        {
            return Task.FromResult<string?>(null);
        }

        // A user paste between two live Gallery drafts explicitly copies the immutable buffers.
        if (source == this)
        {
            return Task.FromResult<string?>(offer.Fragment.Text);
        }

        var pending = new Dictionary<string, (string Address, ImageData Image)>();
        var text = new StringBuilder(offer.Fragment.Text);
        foreach (var entry in offer.Fragment.Resources.Destinations.Reverse())
        {
            if (!entry.Address.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!entry.CanRewrite || !source._images.TryGetValue(entry.Address, out var data))
            {
                return Task.FromResult<string?>(null);
            }

            if (!pending.TryGetValue(entry.Address, out var imported))
            {
                imported = (Prefix + Guid.NewGuid().ToString("N"),
                    new(data.Bytes, data.Type, data.OriginalName, data.Stem, data.Extension));
                pending.Add(entry.Address, imported);
            }

            text.Remove(entry.SourceStart, entry.SourceLength).Insert(entry.SourceStart, imported.Address);
        }

        this.CheckCapacity(pending.Count, pending.Values.Sum(item => item.Image.Bytes.LongLength));
        foreach (var item in pending.Values)
        {
            this._images.Add(item.Address, item.Image);
            this._used += item.Image.Bytes.Length;
        }

        return Task.FromResult<string?>(text.ToString());
    }

    internal async Task<int> SaveAsync(StorageFile file, MarkdownDocumentSnapshot document)
    {
        var writes = new Dictionary<string, ImageData>(StringComparer.Ordinal);
        var result = document.RewriteResources(
            entry =>
            {
                if (!entry.Address.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return MarkdownResourceDecision.Keep;
                }

                if (!this._images.TryGetValue(entry.Address, out var image))
                {
                    return MarkdownResourceDecision.Fail("MissingAsset");
                }

                writes.TryAdd(image.FileName, image);
                return MarkdownResourceDecision.Replace(image.Path);
            }, this.Transfer.PrivatePrefixes);
        if (!result.Succeeded)
        {
            var reason = result.Diagnostics[0].Code switch
            {
                "InactivePrivateUse" => "Reference the unused footnote or remove its image or unused definition.",
                "MissingAsset" => "An image is missing or belongs to a different draft. Paste it again.",
                "PrivateAddressRemaining" => "Remove private image addresses from examples, metadata or unsupported markup.",
                "IncompleteScan" => "Some resource locations could not be identified. Check the document markup.",
                _ => "An image address could not be rewritten safely. Check the document source.",
            };
            throw new IOException(reason);
        }

        await SaveGate.WaitAsync();
        try
        {
            if (writes.Count != 0)
            {
                var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(file.Path)!, "assets"));
                if (folder.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint))
                {
                    throw new IOException("Choose a folder without a redirected assets directory.");
                }

                foreach (var (name, data) in writes)
                {
                    await WriteAssetAsync(Path.Combine(folder.FullName, name), data.Bytes);
                }
            }

            using var update = await file.OpenTransactedWriteAsync();
            using var output = update.Stream.AsStreamForWrite();
            output.SetLength(0);
            await output.WriteAsync(Encoding.UTF8.GetBytes(result.Text));
            await output.FlushAsync();
            await update.CommitAsync();
            return writes.Count;
        }
        finally
        {
            SaveGate.Release();
        }
    }

    private static async Task WriteAssetAsync(string path, byte[] bytes)
    {
        if (File.Exists(path))
        {
            var file = new FileInfo(path);
            if (!file.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint)
                && file.Length == bytes.Length
                && (await File.ReadAllBytesAsync(path)).AsSpan().SequenceEqual(bytes))
            {
                return;
            }

            throw new IOException("An existing image has different contents. Choose another folder.");
        }

        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes);
            File.Move(temporary, path);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private sealed record ImageData(byte[] Bytes, string Type, string OriginalName, string Stem, string Extension)
    {
        internal string FileName { get; } = Stem + "-" + Guid.NewGuid().ToString("N")[..12] + Extension;

        internal string Path => "assets/" + this.FileName;
    }

    private sealed record Offer(string Handle, MarkdownDocumentSnapshot Fragment, DateTimeOffset Expires);
}
