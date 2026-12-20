// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Identifies one inline token in the current document.</summary>
public sealed class MarkdownTokenContext
{
    /// <summary>Gets the complete marker ID or the authored destination for a link shown as a token.</summary>
    public string Id { get; }

    /// <summary>Gets the part of the ID before its first colon, or null if unqualified.</summary>
    public string? Type { get; }

    /// <summary>Gets the host descriptor used for this occurrence.</summary>
    public MarkdownInlineToken Token { get; }

    /// <summary>Gets the activation address before URI resolution, or null for a passive token.</summary>
    public string? Target { get; }

    /// <summary>Gets the original link destination, or null for an explicit marker.</summary>
    public string? LinkAddress { get; }

    /// <summary>Gets the UTF-16 source offset of the entire marker or link.</summary>
    public int SourceStart { get; }

    /// <summary>Gets the UTF-16 length of the entire marker or link.</summary>
    public int SourceLength { get; }

    internal MarkdownTokenContext(CanvasMarkup mark, string source)
    {
        this.SourceStart = mark.From;
        this.SourceLength = mark.To - mark.From;
        this.Token = mark.Token!;
        this.Target = mark.TokenTarget;
        this.LinkAddress = mark.LinkAddress;
        this.Id = mark.LinkAddress ?? source[(mark.From + 2)..(mark.To - 2)];
        var separator = this.Id.IndexOf(':');
        this.Type = separator > 0 ? this.Id[..separator] : null;
    }
}

/// <summary>Describes a token activation before normal link handling.</summary>
public sealed class MarkdownTokenInvokedEventArgs : EventArgs
{
    /// <summary>Gets the activated token.</summary>
    public MarkdownTokenContext Context { get; }

    /// <summary>Gets or sets whether to suppress link resolution and navigation.</summary>
    public bool Handled { get; set; }

    internal MarkdownTokenInvokedEventArgs(MarkdownTokenContext context)
    {
        this.Context = context;
    }
}

public sealed partial class MarkdownConfiguration
{
    /// <summary>Occurs when a user invokes an actionable token in either control.</summary>
    /// <remarks>Validate untrusted destinations before acting. Set Handled to prevent normal link handling.</remarks>
    public event EventHandler<MarkdownTokenInvokedEventArgs>? TokenInvoked;

    private Action<MarkdownTokenContext, IList<MenuFlyoutItemBase>>? _addTokenContextMenuItems;

    /// <summary>Appends host commands to the context menu of an active or passive token in either control.</summary>
    public Action<MarkdownTokenContext, IList<MenuFlyoutItemBase>>? AddTokenContextMenuItems
    {
        get => this._addTokenContextMenuItems;
        set => this.SetCallback(ref this._addTokenContextMenuItems, value);
    }

    internal bool InvokeToken(CanvasMarkup mark, string source, MarkdownRecoveryLog recovery)
    {
        if (this.TokenInvoked is not { } handler)
        {
            return false;
        }

        try
        {
            var args = new MarkdownTokenInvokedEventArgs(new(mark, source));
            handler(this, args);
            return args.Handled;
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            recovery.Report(MarkdownFailureStage.Host, nameof(this.TokenInvoked), MarkdownRecovery.Skipped, error);
            return true;
        }
    }
}
