// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

internal static class DocumentResourceTests
{
    private static readonly string[] Prefixes = ["draft-asset:"];

    [ModuleInitializer]
    internal static void RunBeforeWinUI()
    {
        if (Environment.GetCommandLineArgs() is not [_, "--headless-resources"])
        {
            return;
        }

        try
        {
            DocumentResources();
            ResourceArguments();
            ResourceExtensions();
            Environment.Exit(0);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Environment.Exit(1);
        }
    }

    private static void Require(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    internal static void DocumentResources()
    {
        const string source = "![Front][p] [Download][p] ![Detail](<draft-asset:x>)\r\n\r\n[p]: draft-asset:x \"Title\"\r\n";
        var doc = MarkdownDocumentSnapshot.Parse(source);
        var index = doc.Resources;
        Require(
            index.IsComplete && index.Destinations.Count == 2 && index.Destinations.Sum(d => d.Uses.Count) == 3,
            "Shared definition lost its uses.");
        Require(
            index.Destinations[1].Uses.Select(u => u.Kind).SequenceEqual(new[] { MarkdownResourceKind.Image, MarkdownResourceKind.Link }),
            "Shared use kinds changed.");
        var visits = 0;
        var export = doc.RewriteResources(
            d =>
            {
                Require(ReferenceEquals(d, index.Destinations[visits++]), "Destination identity changed.");
                return MarkdownResourceDecision.Replace("assets/x%20y.png");
            }, Prefixes);
        Require(
            visits == 2 && export.Text == source.Replace("draft-asset:x", "assets/x%20y.png") && doc.Text == source,
            "Source-preserving export failed.");
        Parallel.For(
            0, 12,
            _ => Require(
                doc.RewriteResources(_ => MarkdownResourceDecision.Replace("photo.png"), Prefixes).Succeeded, "Concurrent export failed."));
        var duplicate = MarkdownDocumentSnapshot.Parse("![A][My Photo]\n\n[my   photo]: a.png\n[My Photo]: draft-asset:b");
        Require(
            duplicate.Resources.Destinations.Count == 2
            && duplicate.Resources.Destinations[0].Uses.Count == 1
            && duplicate.Resources.Destinations[1].Uses.Count == 0, "Shadowed definition was counted.");
        Reject(duplicate, "InactivePrivateUse");
        var footnote = MarkdownDocumentSnapshot.Parse("Visible\n\n[^n]: ![note](draft-asset:x)");
        Reject(footnote, "InactivePrivateUse");
        var used = MarkdownDocumentSnapshot.Parse("Visible[^n]\n\n[^n]: ![note](draft-asset:x)");
        Require(used.Resources.Destinations.Single().IsActive, "Reachable footnote was inactive.");
        var nested = MarkdownDocumentSnapshot.Parse("Start[^a]\n\n[^a]: next[^b]\n\n[^b]: ![inner](draft-asset:x) loop[^a]");
        Require(nested.Resources.Destinations.Single().IsActive, "A transitive footnote was not reachable exactly once.");
        var picture = MarkdownDocumentSnapshot.Parse(
            "<picture>\n<source type='image/avif' media='print' srcset='draft-asset:a 1x, draft-asset:b 2x'>\n<img src=\"draft-asset:c\" alt='x'>\n</picture>");
        Require(picture.Resources.IsComplete && picture.Resources.Destinations.Count == 3, "Picture lost candidates.");
        var images = picture.RewriteResources(d => MarkdownResourceDecision.Replace("assets/" + d.Address[^1] + "?x=1&y=2"), Prefixes);
        Require(
            images.Succeeded && images.Text.Contains("assets/a?x=1&amp;y=2 1x, assets/b?x=1&amp;y=2 2x") && images.Text.Contains("alt='x'"),
            "HTML export lost descriptors or escaping.");
        const string table = "| A |\n| --- |\n| \U0001F680 <p><img src='draft-asset:x' width='32'></p> |";
        var cell = MarkdownDocumentSnapshot.Parse(table, MarkdownFeatures.GitHub | MarkdownFeatures.HtmlBlocksInPipeTableCells);
        Require(
            cell.Resources.Destinations.Single().SourceStart == table.IndexOf("draft-asset:", StringComparison.Ordinal)
            && cell.RewriteResources(_ => MarkdownResourceDecision.Replace("image.png"), Prefixes).Text
            == table.Replace("draft-asset:x", "image.png"), "Table offsets are not document relative.");
        foreach (var text in new[]
                 {
                     "---\nimage: draft-asset:x\n---", "~~~\ndraft-asset:x\n~~~", "<video poster='draft-asset:x'></video>",
                     "[query](https://example.org/?next=DRAFT-asset:x)", "<img src='draft&#45;asset:x'>"
                 })
        {
            Reject(MarkdownDocumentSnapshot.Parse(text), "PrivateAddressRemaining");
        }

        Reject(MarkdownDocumentSnapshot.Parse("<draft-asset:x>"), "NotRewritable");
        Require(
            !doc.RewriteResources(_ => null!, Prefixes).Succeeded
            && !doc.RewriteResources(_ => throw new IOException(), Prefixes).Succeeded
            && !doc.RewriteResources(_ => MarkdownResourceDecision.Replace("draft-asset:x"), Prefixes).Succeeded
            && !picture.RewriteResources(_ => MarkdownResourceDecision.Replace(",ambiguous"), Prefixes).Succeeded,
            "Invalid decision published output.");
        var ordinary = MarkdownDocumentSnapshot.Parse("[a](before) and [b](https://example.org/)");
        Require(
            ordinary.RewriteResources(
                d => d.Address == "before" ? MarkdownResourceDecision.Replace("a(b)") : MarkdownResourceDecision.Keep, Prefixes).Text
            == "[a](a\\(b\\)) and [b](https://example.org/)", "Escaped destination did not round-trip.");
        const string disclosure = "<details><summary>Hidden</summary>![plot](draft-asset:x)</details>";
        var collapsed = MarkdownDocumentSnapshot.Parse(disclosure);
        Require(
            collapsed.Resources.Destinations.Count == 1
            && collapsed.RewriteResources(_ => MarkdownResourceDecision.Replace("x.png"), Prefixes).Text
            == disclosure.Replace("draft-asset:x", "x.png"), "An image immediately following the summary was missing.");
        var reference = MarkdownDocumentSnapshot.Parse("<details><summary>Details</summary>![alt][img]</details>\n\n[img]: draft-asset:x");
        Require(
            reference.Resources.Destinations.Single().Uses.Count == 1
            && reference.RewriteResources(_ => MarkdownResourceDecision.Replace("x.png"), Prefixes).Succeeded,
            "An image reference in a collapsed section did not bind to the outer definition.");
        Console.WriteLine("PASS DocumentResources");

        static void Reject(MarkdownDocumentSnapshot snapshot, string code)
        {
            var result = snapshot.RewriteResources(_ => MarkdownResourceDecision.Keep, Prefixes);
            Require(
                !result.Succeeded && result.Text is null && result.Diagnostics[0].Code == code,
                $"{code} expected for {snapshot.Text}, got {result.Diagnostics.FirstOrDefault()?.Code}.");
        }
    }

    internal static void ResourceArguments()
    {
        var doc = MarkdownDocumentSnapshot.Parse("![Photo](image.png)");
        foreach (var prefix in new[] { "", "x:", "draft", "bad scheme:", "file:", "https:", "HTTP:", "ms-appx:", "mailto:" })
        {
            var invalid = prefix.Length == 0 ? Array.Empty<string>() : new[] { prefix };
            Invalid(() => doc.RewriteResources(_ => MarkdownResourceDecision.Keep, invalid), "privatePrefixes");
            Invalid(() => new MarkdownResourceTransfer(invalid, (_, _) => true), "privatePrefixes");
        }

        Invalid(() => doc.RewriteResources(null!, Prefixes), "decide", true);
        Invalid(() => doc.RewriteResources(_ => MarkdownResourceDecision.Keep, null!), "privatePrefixes", true);
        Invalid(() => new MarkdownResourceTransfer(null!, (_, _) => true), "privatePrefixes", true);
        Invalid(() => new MarkdownResourceTransfer(Prefixes, null!), "ownsResource", true);
        var policy = new MarkdownResourceTransfer(new[] { "draft:", "DRAFT:" }, (_, _) => true);
        Require(
            policy.PrivatePrefixes.Count == 1
            && doc.RewriteResources(_ => MarkdownResourceDecision.Keep, policy.PrivatePrefixes).Text == doc.Text,
            "A valid policy failed to preserve an ordinary resource.");
        var failed = doc.RewriteResources(_ => throw new IOException(), Prefixes);
        Require(
            !failed.Succeeded && failed.Text is null && failed.Diagnostics is [{ Code: "DecisionFailed" }],
            "A failed export callback did not return a diagnostic with no output.");

        static void Invalid(Action invoke, string parameter, bool isNull = false)
        {
            try
            {
                invoke();
            }
            catch (ArgumentException error)
            {
                Require(
                    error.ParamName == parameter && (error is ArgumentNullException) == isNull, $"Unexpected validation error: {error}");
                return;
            }

            throw new InvalidOperationException($"Accepted invalid {parameter}.");
        }
    }

    internal static void ResourceExtensions()
    {
        static MarkdownDocumentSnapshot Read(string text, MarkdownBlockSyntax syntax)
        {
            return MarkdownDocumentSnapshot.Parse(
                text, new MarkdownConfiguration { BlockExtensions = new[] { new MarkdownBlockExtension("sample", syntax) } });
        }

        static IEnumerable<MarkdownResourceToken> Scan(MarkdownResourceSlice slice)
        {
            var from = slice.Text.IndexOf("draft-asset:", StringComparison.Ordinal);
            if (from < 0)
            {
                from = slice.Text.IndexOf("photo.png", StringComparison.Ordinal);
            }

            if (from >= 0)
            {
                var address = slice.Text[from..].Split('\r', '\n', ' ', '"')[0];
                yield return new(from, address.Length, address, MarkdownResourceKind.Image, value => value);
            }
        }

        var syntax = MarkdownBlockSyntax.SingleLine("::photo");
        const string leaf = "::photo draft-asset:x";
        Require(!Read(leaf, syntax).Resources.IsComplete, "An opaque extension silently disappeared.");
        Require(!Read(leaf, syntax.WithResources(s => Scan(s).Concat(Scan(s)))).Resources.IsComplete, "Overlapping tokens accepted.");
        Require(
            !Read(leaf, syntax.WithResources(_ => new[] { new MarkdownResourceToken(0, 999, "x", MarkdownResourceKind.Link) })).Resources
                .IsComplete, "Invalid range accepted.");
        Require(
            Read(leaf, syntax.WithoutResources()).Resources is { IsComplete: true, Destinations.Count: 0 },
            "No-resource declaration failed.");
        foreach (var (text, rule) in new[]
                 {
                     (leaf, syntax), ("~~~diagram\ndraft-asset:x\n~~~", MarkdownBlockSyntax.CodeFence("diagram")),
                     (":::photo\ndraft-asset:x\n:::", MarkdownBlockSyntax.Delimited(":::photo", ":::")),
                     ("<photo src=\"draft-asset:x\" />", MarkdownBlockSyntax.HtmlElement("photo"))
                 })
        {
            var result = Read(text, rule.WithResources(Scan))
                .RewriteResources(_ => MarkdownResourceDecision.Replace("photo.png"), Prefixes);
            Require(result.Text == text.Replace("draft-asset:x", "photo.png"), $"Custom rewrite failed for {text}");
        }

        var container = Read(
            ":::visit draft-asset:a\n\n![B](draft-asset:b)\n\n:::", MarkdownBlockSyntax.Container(":::visit", ":::").WithResources(Scan));
        Require(container.Resources.IsComplete && container.Resources.Destinations.Count == 2, "Container child missing or duplicated.");
        var readOnly = Read(leaf, syntax.WithResources(slice => Scan(slice).Select(t => t with { Encode = null })));
        Require(
            readOnly.Resources.Destinations.Single().CanRewrite == false
            && !readOnly.RewriteResources(_ => MarkdownResourceDecision.Replace("photo.png"), Prefixes).Succeeded,
            "An inspect-only resource was rewritten.");
        Require(
            !Read(leaf, syntax.WithResources(_ => throw new IOException())).Resources.IsComplete, "A failing scanner did not stop export.");
        Console.WriteLine("PASS ResourceExtensions");
    }
}
