// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>The source syntax that owns an address.</summary>
public enum MarkdownResourceSyntax
{
    /// <summary>An inline Markdown destination.</summary>
    Markdown,

    /// <summary>A Markdown destination enclosed in angle brackets.</summary>
    AngleBracket,

    /// <summary>A shared reference definition.</summary>
    Definition,

    /// <summary>An address that is also the visible label.</summary>
    AutoLink,

    /// <summary>An HTML link or image attribute.</summary>
    HtmlAttribute,

    /// <summary>A single responsive image candidate.</summary>
    SourceSet,

    /// <summary>A token supplied by a registered block scanner.</summary>
    Custom,
}

/// <summary>A resource issue. Offsets refer to the original UTF-16 source.</summary>
/// <param name="Code">Reason discovery or export failed, including a code supplied by the host.</param>
/// <param name="SourceStart">Zero-based offset in the original document, or null if no location is available.</param>
/// <param name="SourceLength">Number of UTF-16 code units in the affected range, or zero if unknown.</param>
public sealed record MarkdownResourceDiagnostic(string Code, int? SourceStart = null, int SourceLength = 0);

/// <summary>One authored use, before host URI resolution.</summary>
/// <param name="Owner">Node in the snapshot that contains this use.</param>
/// <param name="SourceStart">Zero-based UTF-16 offset of the use in the document. A definition can be elsewhere.</param>
/// <param name="SourceLength">Length of the use in UTF-16 code units.</param>
/// <param name="Kind">Whether the use is a link or an image.</param>
/// <param name="Address">Decoded destination before host resolution.</param>
/// <param name="IsActive">Whether the use is reachable in this revision, including inside collapsed sections.</param>
/// <param name="Attributes">Attributes associated with the use, or an empty dictionary if none are available.</param>
public sealed record MarkdownResourceReference(
    MarkdownNode Owner,
    int SourceStart,
    int SourceLength,
    MarkdownResourceKind Kind,
    string Address,
    bool IsActive,
    IReadOnlyDictionary<string, string> Attributes);

/// <summary>One address token. Shared definitions can have several uses or none.</summary>
public sealed class MarkdownResourceDestination
{
    /// <summary>Gets the zero-based UTF-16 offset of the address.</summary>
    public int SourceStart { get; }

    /// <summary>Gets the number of UTF-16 code units in the address.</summary>
    public int SourceLength => this.RawText.Length;

    /// <summary>Gets the address exactly as written, excluding surrounding delimiters.</summary>
    public string RawText { get; }

    /// <summary>Gets the decoded address before host URI resolution.</summary>
    public string Address { get; }

    /// <summary>Gets the source context of this address.</summary>
    public MarkdownResourceSyntax Syntax { get; }

    /// <summary>Gets semantic uses in source order.</summary>
    public IReadOnlyList<MarkdownResourceReference> Uses { get; }

    /// <summary>Indicates whether any use is reachable in this revision.</summary>
    public bool IsActive => this.Uses.Any(use => use.IsActive);

    /// <summary>Indicates whether the token has a source-preserving encoder.</summary>
    public bool CanRewrite => this.Encode is not null;

    internal Func<string, string?>? Encode { get; }

    internal MarkdownResourceDestination(
        int start,
        string raw,
        string address,
        MarkdownResourceSyntax syntax,
        IReadOnlyList<MarkdownResourceReference> uses,
        Func<string, string?>? encode)
    {
        this.SourceStart = start;
        this.RawText = raw;
        this.Address = address;
        this.Syntax = syntax;
        this.Uses = uses;
        this.Encode = encode;
    }
}

/// <summary>An immutable inventory. An incomplete inventory cannot authorize publication.</summary>
public sealed class MarkdownResourceIndex
{
    /// <summary>Gets the distinct address tokens in source order.</summary>
    public IReadOnlyList<MarkdownResourceDestination> Destinations { get; }

    /// <summary>Gets resource issues without exposing untrusted text.</summary>
    public IReadOnlyList<MarkdownResourceDiagnostic> Diagnostics { get; }

    /// <summary>Indicates whether discovery accounted for all recognized syntax.</summary>
    public bool IsComplete => this.Diagnostics.Count == 0;

    internal MarkdownResourceIndex(List<MarkdownResourceDestination> destinations, List<MarkdownResourceDiagnostic> issues)
    {
        (this.Destinations, this.Diagnostics) = (destinations.AsReadOnly(), issues.AsReadOnly());
    }
}

/// <summary>One explicit decision for a destination and all its uses.</summary>
public sealed class MarkdownResourceDecision
{
    /// <summary>Preserves an ordinary public address.</summary>
    public static MarkdownResourceDecision Keep { get; } = new(null, null);

    internal string? Replacement { get; }

    internal string? Error { get; }

    private MarkdownResourceDecision(string? replacement, string? error)
    {
        (this.Replacement, this.Error) = (replacement, error);
    }

    /// <summary>Supplies a percent-encoded URI reference before Markdown or HTML escaping.</summary>
    /// <param name="uriReference">Percent-encoded URI reference before Markdown or HTML escaping.</param>
    /// <returns>A decision that replaces the destination for all its uses.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uriReference"/> is null.</exception>
    public static MarkdownResourceDecision Replace(string uriReference)
    {
        return new(uriReference ?? throw new ArgumentNullException(nameof(uriReference)), null);
    }

    /// <summary>Rejects the export with a host-defined diagnostic code.</summary>
    /// <param name="code">Diagnostic identifier without user data. Blank values use <c>Rejected</c>.</param>
    /// <returns>A decision that stops export and withholds the output.</returns>
    public static MarkdownResourceDecision Fail(string code)
    {
        return new(null, string.IsNullOrWhiteSpace(code) ? "Rejected" : code);
    }
}

/// <summary>Exported text is available only after all checks succeed.</summary>
public sealed class MarkdownResourceRewriteResult
{
    /// <summary>Indicates whether the checked source is available.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(Text))]
    public bool Succeeded => this.Text is not null;

    /// <summary>Gets the complete exported source or null on failure.</summary>
    public string? Text { get; }

    /// <summary>Gets resource issues without exposing untrusted text.</summary>
    public IReadOnlyList<MarkdownResourceDiagnostic> Diagnostics { get; }

    internal MarkdownResourceRewriteResult(string? text, IReadOnlyList<MarkdownResourceDiagnostic> diagnostics)
    {
        (this.Text, this.Diagnostics) = (text, diagnostics);
    }
}

/// <summary>An extension scanner receives an unmodified segment of the source.</summary>
/// <param name="Text">Exact source to scan, including any original line endings.</param>
/// <param name="SourceStart">Zero-based UTF-16 offset of the segment in the complete document.</param>
public sealed record MarkdownResourceSlice(string Text, int SourceStart);

/// <summary>Offsets are relative to the supplied slice. Without an encoder the token is read-only.</summary>
/// <param name="Start">Zero-based UTF-16 offset of the address within the slice.</param>
/// <param name="Length">Number of UTF-16 code units occupied by the address in the slice.</param>
/// <param name="Address">Decoded address before URI resolution.</param>
/// <param name="Kind">Whether the token represents a link or an image.</param>
/// <param name="Encode">Pure function that escapes a replacement URI for this syntax and returns null if it cannot be encoded. Omit to prevent rewriting.</param>
public sealed record MarkdownResourceToken(
    int Start,
    int Length,
    string Address,
    MarkdownResourceKind Kind,
    Func<string, string?>? Encode = null);

internal static class MarkdownPrivateAddresses
{
    internal static string[] Validate(IEnumerable<string> privatePrefixes)
    {
        ArgumentNullException.ThrowIfNull(privatePrefixes);
        var result = privatePrefixes.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (result.Length == 0
            || result.Any(p =>
                string.IsNullOrEmpty(p)
                || p.Length < 3
                || !p.EndsWith(':')
                || !Uri.CheckSchemeName(p[..^1])
                || p.ToLowerInvariant() is "http:" or "https:" or "mailto:" or "file:" or "ms-appx:"))
        {
            throw new ArgumentException("Specify one or more private URI schemes ending in a colon.", nameof(privatePrefixes));
        }

        return result;
    }

    internal static bool Contains(IReadOnlyList<string> prefixes, string value)
    {
        return prefixes.Any(prefix => value.Contains(prefix, StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsAddress(IReadOnlyList<string> prefixes, string value)
    {
        return prefixes.Any(prefix =>
            value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && value.Length > prefix.Length
            && !Contains(prefixes, value[prefix.Length..])
            && !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)));
    }
}
