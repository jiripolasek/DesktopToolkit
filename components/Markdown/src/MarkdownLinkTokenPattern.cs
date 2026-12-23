// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Concurrent;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Matches an authored Markdown link destination to an inline token.</summary>
public sealed class MarkdownLinkTokenPattern
{
    /// <summary>Gets the case-insensitive pattern. Use * for any run of characters and ? for one character.</summary>
    public string Pattern { get; }

    /// <summary>Gets the fixed descriptor, or null for a style or callback rule.</summary>
    public MarkdownInlineToken? Token { get; }

    /// <summary>Gets the style applied to the original link label, if specified.</summary>
    public MarkdownInlineTokenStyle? Style { get; }

    internal Func<MarkdownResourceRequest, string, MarkdownInlineToken?>? Selector { get; private init; }

    private MarkdownLinkTokenPattern(string pattern)
    {
        ArgumentException.ThrowIfNullOrEmpty(pattern);
        this.Pattern = pattern;
    }

    /// <summary>Creates a rule that uses the same badge for every match.</summary>
    public MarkdownLinkTokenPattern(string pattern, MarkdownInlineToken token)
        : this(pattern)
    {
        ArgumentNullException.ThrowIfNull(token);
        this.Token = token;
    }

    /// <summary>Creates a rule that preserves the link label and destination and supplies the appearance.</summary>
    public MarkdownLinkTokenPattern(string pattern, MarkdownInlineTokenStyle style)
        : this(pattern)
    {
        ArgumentNullException.ThrowIfNull(style);
        this.Style = style;
    }

    /// <summary>Creates a rule that chooses a token from the authored address and plain-text label.</summary>
    /// <remarks>
    /// The selector runs when the document is projected, before host URI resolution. Use a fast, thread-safe lookup.
    /// Each snapshot caches the result for each distinct address and label. Return null to try the next rule.
    /// </remarks>
    public static MarkdownLinkTokenPattern FromCallback(
        string pattern,
        Func<MarkdownResourceRequest, string, MarkdownInlineToken?> selectToken)
    {
        ArgumentNullException.ThrowIfNull(selectToken);
        return new(pattern) { Selector = selectToken };
    }
}

public sealed partial class MarkdownConfiguration
{
    /// <summary>Gets or sets the ordered rules for showing Markdown links as atomic inline tokens.</summary>
    /// <remarks>
    /// The first rule to supply a token wins. A token without a target uses the original destination.
    /// Assign a new list to update text-bound controls when the host data changes.
    /// </remarks>
    public IReadOnlyList<MarkdownLinkTokenPattern> LinkTokenPatterns
    {
        get => this.Registry?.LinkTokenPatterns ?? [];
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(value, this.LinkTokenPatterns))
            {
                return;
            }

            var rules = value.ToArray();
            if (Array.Exists(rules, rule => rule is null))
            {
                throw new ArgumentException("Link token patterns cannot be null.", nameof(value));
            }

            this.Registry = MarkdownExtensionRegistry.Create(this.BlockExtensions, this.InlineTokens, Array.AsReadOnly(rules), this.MathRenderer);
            this.Changed(nameof(this.LinkTokenPatterns));
        }
    }
}

public sealed partial class MarkdownDocumentSnapshot
{
    private ConcurrentDictionary<(MarkdownLinkTokenPattern Rule, string Address, string Label), Lazy<MarkdownInlineToken?>>? _linkTokens;

    internal string? LinkTokenError { get; private set; }

    internal MarkdownInlineToken? MatchLinkToken(Inline link, string address)
    {
        string? label = null;
        foreach (var rule in this.Registry!.LinkTokenPatterns)
        {
            if (!MarkdownConfiguration.MatchesLinkPattern(rule.Pattern, address))
            {
                continue;
            }

            if (rule.Token is { } token)
            {
                return token;
            }

            label ??= link switch
            {
                AutolinkInline auto => auto.Url,
                LinkInline { FirstChild: LiteralInline { NextSibling: null } literal } => literal.Content.ToString(),
                LinkInline inline => MarkdownHeading.PlainText(inline),
                _ => string.Empty,
            };
            var cache = LazyInitializer.EnsureInitialized(ref this._linkTokens);
            var match = cache.GetOrAdd(
                (rule, address, label), static (key, snapshot) => new(() => snapshot.SelectLinkToken(key.Rule, key.Address, key.Label)),
                this);
            if (match.Value is { } result)
            {
                return result;
            }
        }

        return null;
    }

    private MarkdownInlineToken? SelectLinkToken(MarkdownLinkTokenPattern rule, string address, string label)
    {
        if (rule.Style is { } style)
        {
            return MarkdownInlineToken.IsValidLabel(label) ? new(label) { Style = style } : null;
        }

        try
        {
            return rule.Selector!(MarkdownMedia.Request(address, null), label);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.LinkTokenError = error.GetType().Name;
            return null;
        }
    }
}
