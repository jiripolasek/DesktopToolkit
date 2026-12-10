// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownDocumentSnapshot
{
    private readonly Lazy<MarkdownResourceIndex> _resources;

    /// <summary>Gets this revision's resource inventory without resolving or loading any addresses.</summary>
    public MarkdownResourceIndex Resources => this._resources.Value;

    /// <summary>Exports a checked copy without changing this revision or the editor.</summary>
    /// <param name="decide">Called once per destination in source order until failure. Shared references receive one decision for all uses.</param>
    /// <param name="privatePrefixes">Nonempty set of reserved custom schemes, including the colon. Use <see cref="MarkdownResourceTransfer.PrivatePrefixes"/> for a draft.</param>
    /// <returns>The complete checked source on success. On failure, <see cref="MarkdownResourceRewriteResult.Text"/> is null and diagnostics explain why.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="ArgumentException">The set is empty, a scheme is invalid or a single letter, or a scheme is http:, https:, mailto:, file: or ms-appx:.</exception>
    /// <remarks>
    /// Replace active private addresses with percent-encoded URI references. Keep is valid only for public addresses.
    /// An incomplete index, an inactive private address, a change in binding or a private prefix anywhere in the output prevents export.
    /// A recoverable exception from the decision or encoder returns a DecisionFailed diagnostic.
    /// </remarks>
    public MarkdownResourceRewriteResult RewriteResources(
        Func<MarkdownResourceDestination, MarkdownResourceDecision> decide,
        IEnumerable<string> privatePrefixes)
    {
        ArgumentNullException.ThrowIfNull(decide);
        var prefixes = MarkdownPrivateAddresses.Validate(privatePrefixes);
        var index = this.Resources;
        if (!index.IsComplete)
        {
            return new(null, index.Diagnostics);
        }

        var edits = new List<ResourceEdit>();
        var offset = 0;
        var output = new StringBuilder(this.Text.Length);
        foreach (var item in index.Destinations)
        {
            var isPrivate = Contains(item.Address);
            if (isPrivate || Contains(item.RawText) || item.Uses.Any(use => Contains(use.Address)))
            {
                if (!MarkdownPrivateAddresses.IsAddress(prefixes, item.Address)
                    || item.Uses.Any(use => !string.Equals(use.Address, item.Address, StringComparison.Ordinal)))
                {
                    return Failure("PrivateAddressRemaining", item);
                }

                if (!item.IsActive)
                {
                    return Failure("InactivePrivateUse", item);
                }

                if (!item.CanRewrite)
                {
                    return Failure("NotRewritable", item);
                }
            }

            try
            {
                var decision = decide(item);
                if (decision is null || decision.Error is not null)
                {
                    return Failure(decision?.Error ?? "MissingDecision", item);
                }

                if (decision.Replacement is not { } value)
                {
                    if (isPrivate)
                    {
                        return Failure("PrivateAddressRemaining", item);
                    }

                    edits.Add(new(item, item.SourceStart + output.Length - offset, item.RawText, null));
                    continue;
                }

                if (Contains(value))
                {
                    return Failure("PrivateAddressRemaining", item);
                }

                if (!ValidUriReference(value) || item.Encode?.Invoke(value) is not { Length: > 0 } encoded)
                {
                    return Failure("InvalidReplacement", item);
                }

                output.Append(this.Text, offset, item.SourceStart - offset);
                edits.Add(new(item, output.Length, encoded, value));
                output.Append(encoded);
                offset = item.SourceStart + item.SourceLength;
            }
            catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
            {
                return Failure("DecisionFailed", item);
            }
        }

        var text = offset == 0 ? this.Text : output.Append(this.Text, offset, this.Text.Length - offset).ToString();
        if (Contains(text))
        {
            return Failure("PrivateAddressRemaining");
        }

        if (offset == 0)
        {
            return new(text, []);
        }

        var result = this.WithText(text).Resources;
        if (!result.IsComplete || result.Destinations.Count != edits.Count)
        {
            return Failure("BindingChanged");
        }

        for (var i = 0; i < edits.Count; i++)
        {
            var item = result.Destinations[i];
            var edit = edits[i];
            if (Contains(item.Address) || item.Uses.Any(use => Contains(use.Address)))
            {
                return Failure("PrivateAddressRemaining", edit.Original);
            }

            if (!edit.Matches(item))
            {
                return Failure("BindingChanged", edit.Original);
            }
        }

        return new(text, []);

        bool Contains(string value)
        {
            return MarkdownPrivateAddresses.Contains(prefixes, value);
        }

        static MarkdownResourceRewriteResult Failure(string code, MarkdownResourceDestination? item = null)
        {
            return new(null, Array.AsReadOnly(new[] { new MarkdownResourceDiagnostic(code, item?.SourceStart, item?.SourceLength ?? 0) }));
        }
    }

    private static bool ValidUriReference(string value)
    {
        if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value, UriKind.RelativeOrAbsolute, out _))
        {
            return false;
        }

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsControl(c)
                || char.IsWhiteSpace(c)
                || c is '\\' or '<' or '>'
                || c == '%' && (i + 2 >= value.Length || !Uri.IsHexDigit(value[i + 1]) || !Uri.IsHexDigit(value[i + 2])))
            {
                return false;
            }
        }

        return true;
    }

    private sealed record ResourceEdit(MarkdownResourceDestination Original, int Start, string Raw, string? Replacement)
    {
        internal bool Matches(MarkdownResourceDestination actual)
        {
            if (actual.SourceStart != this.Start
                || actual.RawText != this.Raw
                || actual.Syntax != this.Original.Syntax
                || actual.Address != (this.Replacement ?? this.Original.Address)
                || this.Original.Uses.Count != actual.Uses.Count)
            {
                return false;
            }

            for (var i = 0; i < actual.Uses.Count; i++)
            {
                var before = this.Original.Uses[i];
                var after = actual.Uses[i];
                if (before.Kind != after.Kind
                    || before.IsActive != after.IsActive
                    || after.Address != (this.Replacement ?? before.Address)
                    || (before.Owner as MarkdownBlock)?.Kind != (after.Owner as MarkdownBlock)?.Kind)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
