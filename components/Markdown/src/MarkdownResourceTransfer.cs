// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A selection about to leave its draft, including the fragment's resource bindings.</summary>
/// <param name="ResourceOwnerId">The source draft.</param>
/// <param name="Fragment">The selected Markdown, including its resource inventory.</param>
/// <param name="Text">The corresponding plain text.</param>
public sealed record MarkdownResourceCopyRequest(Guid ResourceOwnerId, MarkdownDocumentSnapshot Fragment, string Text);

/// <summary>A host-held selection available through an opaque, expiring handle.</summary>
/// <param name="Handle">A lookup key with no embedded authorization or private addresses.</param>
/// <param name="FallbackText">Optional public text for other applications.</param>
/// <param name="ImageContentType">Optional MIME type authorizing delayed image data for explicit image copies.</param>
public sealed record MarkdownResourceCopy(string Handle, string? FallbackText = null, string? ImageContentType = null);

/// <summary>An untrusted transfer handle offered to a destination draft.</summary>
/// <param name="ResourceOwnerId">Identifier of the destination draft that will receive the fragment.</param>
/// <param name="Handle">Opaque clipboard value. Validate its origin, expiry and permissions before importing.</param>
public sealed record MarkdownResourcePasteRequest(Guid ResourceOwnerId, string Handle);

/// <summary>Routes private media and clipboard transfers for controls sharing one configuration.</summary>
public sealed class MarkdownResourceTransfer
{
    private readonly Func<Guid, string, bool> _owns;

    /// <summary>Gets the schemes reserved for this policy, each including its colon.</summary>
    public IReadOnlyList<string> PrivatePrefixes { get; }

    /// <summary>Gets a read-only name for an owned image in Image properties, or null to omit it.</summary>
    /// <remarks>Called synchronously on the UI thread. The name is never stored in the document.</remarks>
    public Func<MarkdownImageRequest, string?>? GetImageDisplayName { get; init; }

    /// <summary>Prepares an expiring handle synchronously. Return null to deny copy.</summary>
    public Func<MarkdownResourceCopyRequest, MarkdownResourceCopy?>? PrepareCopy { get; init; }

    /// <summary>Validates the handle and imports a fragment for its new owner. Return null to decline.</summary>
    public Func<MarkdownResourcePasteRequest, CancellationToken, Task<string?>>? ImportAsync { get; init; }

    /// <summary>Reserves private schemes and supplies a synchronous ownership check for complete addresses.</summary>
    /// <param name="privatePrefixes">One or more custom URI schemes including the colon, such as <c>draft-asset:</c>. Comparisons ignore case.</param>
    /// <param name="ownsResource">Returns true if the specified draft owns the complete private address. A failure denies access.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ArgumentException">The set is empty or contains an invalid scheme, a drive letter or a built-in scheme.</exception>
    /// <remarks>Pass <see cref="PrivatePrefixes"/> to <see cref="MarkdownDocumentSnapshot.RewriteResources"/> when exporting the draft.</remarks>
    public MarkdownResourceTransfer(IEnumerable<string> privatePrefixes, Func<Guid, string, bool> ownsResource)
    {
        this.PrivatePrefixes = Array.AsReadOnly(MarkdownPrivateAddresses.Validate(privatePrefixes));
        this._owns = ownsResource ?? throw new ArgumentNullException(nameof(ownsResource));
    }

    internal bool Contains(string? address)
    {
        return address is not null && MarkdownPrivateAddresses.Contains(this.PrivatePrefixes, address);
    }

    internal bool CanRead(Guid? owner, string address)
    {
        if (!this.Contains(address))
        {
            return true;
        }

        if (owner is not { } id || !MarkdownPrivateAddresses.IsAddress(this.PrivatePrefixes, address))
        {
            return false;
        }

        try
        {
            return this._owns(id, address);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            return false;
        }
    }

    internal string? ImageDisplayName(MarkdownImageRequest request, MarkdownRecoveryLog recovery)
    {
        if (this.GetImageDisplayName is not { } getName
            || !this.Contains(request.Address)
            || !this.CanRead(request.ResourceOwnerId, request.Address))
        {
            return null;
        }

        try
        {
            var name = getName(request)?.Trim();
            return string.IsNullOrEmpty(name) || this.Contains(name) || name.Any(char.IsControl) ? null : name;
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            recovery.Report(MarkdownFailureStage.Host, nameof(this.GetImageDisplayName), MarkdownRecovery.Skipped, error);
            return null;
        }
    }

    internal bool Accepts(Guid? owner, MarkdownDocumentSnapshot fragment)
    {
        if (!fragment.Resources.IsComplete)
        {
            return false;
        }

        var from = 0;
        foreach (var entry in fragment.Resources.Destinations)
        {
            if (!this.CanRead(owner, entry.Address) || entry.Uses.Any(use => !this.CanRead(owner, use.Address)))
            {
                return false;
            }

            if (!this.Contains(entry.Address))
            {
                continue;
            }

            if (this.Contains(fragment.Text[from..entry.SourceStart]))
            {
                return false;
            }

            from = entry.SourceStart + entry.SourceLength;
        }

        return !this.Contains(fragment.Text[from..]);
    }
}

public sealed partial class MarkdownConfiguration
{
    private MarkdownResourceTransfer? _resourceTransfer;

    /// <summary>Gets or sets the shared private resource policy. Each control supplies its own owner ID.</summary>
    public MarkdownResourceTransfer? ResourceTransfer
    {
        get => this._resourceTransfer;
        set
        {
            if (this._resourceTransfer == value)
            {
                return;
            }

            this._resourceTransfer = value;
            this.Changed(nameof(this.ResourceTransfer));
        }
    }
}

public sealed partial class MarkdownEditor
{
    private Guid? _resourceOwnerId;

    /// <summary>Gets or sets the stable ID of the draft that owns private resources, independent of its base URI.</summary>
    /// <exception cref="ArgumentException">The value is <see cref="Guid.Empty"/>. Use null to detach the owner.</exception>
    public Guid? ResourceOwnerId
    {
        get => this._resourceOwnerId;
        set
        {
            if (value == Guid.Empty)
            {
                throw new ArgumentException("Use a nonempty owner ID.", nameof(value));
            }

            if (this._resourceOwnerId == value)
            {
                return;
            }

            this._resourceOwnerId = value;
            this.InvalidateTransfers();
            this.ResetGraphics();
        }
    }
}

public sealed partial class MarkdownViewer
{
    private Guid? _resourceOwnerId;

    /// <summary>Gets or sets the private resource owner shared with this draft's editor.</summary>
    /// <exception cref="ArgumentException">The value is <see cref="Guid.Empty"/>. Use null to detach the owner.</exception>
    public Guid? ResourceOwnerId
    {
        get => this._resourceOwnerId;
        set
        {
            if (value == Guid.Empty)
            {
                throw new ArgumentException("Use a nonempty owner ID.", nameof(value));
            }

            if (this._resourceOwnerId == value)
            {
                return;
            }

            this._resourceOwnerId = value;
            this.Render();
        }
    }
}
