// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

/// <summary>Shows the planned file paths for the images referenced when source editing began.</summary>
internal sealed class MarkdownDraftSource
{
    private readonly Dictionary<string, string> _bindings = new(StringComparer.Ordinal);

    internal MarkdownDocumentSnapshot Document { get; }

    internal string Text { get; }

    internal int Caret { get; }

    internal MarkdownDraftSource(MarkdownImageDraft draft, MarkdownDocumentSnapshot document, int caret)
    {
        this.Document = document;
        this.Text = document.Text;
        this.Caret = caret;
        if (draft.Count == 0)
        {
            return;
        }

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        var destinations = document.Resources.Destinations;
        var used = destinations.Select(d => d.Address).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in destinations)
        {
            if (paths.ContainsKey(entry.Address) || draft.ExportPath(entry.Address) is not { } path)
            {
                continue;
            }

            // An existing public reference must never become a reference to staged bytes.
            while (!used.Add(path))
            {
                path = "./" + path;
            }

            paths.Add(entry.Address, path);
            this._bindings.Add(path, entry.Address);
        }

        this.Text = Rewrite(document, paths, ref caret);
        this.Caret = caret;
    }

    internal bool RestoreBindings(MarkdownConfiguration configuration, ref string text, ref int caret)
    {
        if (this._bindings.Count == 0)
        {
            return true;
        }

        var edited = MarkdownDocumentSnapshot.Parse(text, configuration);
        if (!edited.Resources.IsComplete)
        {
            return false;
        }

        text = Rewrite(edited, this._bindings, ref caret);
        return true;
    }

    private static string Rewrite(MarkdownDocumentSnapshot document, Dictionary<string, string> paths, ref int caret)
    {
        if (paths.Count == 0)
        {
            return document.Text;
        }

        var output = new StringBuilder(document.Text.Length);
        var offset = 0;
        var originalCaret = caret;
        foreach (var token in document.Resources.Destinations)
        {
            if (!paths.TryGetValue(token.Address, out var path))
            {
                continue;
            }

            output.Append(document.Text, offset, token.SourceStart - offset);
            offset = token.SourceStart + token.SourceLength;
            if (originalCaret >= offset)
            {
                caret += path.Length - token.SourceLength;
            }
            else if (originalCaret > token.SourceStart)
            {
                caret = output.Length + Math.Min(originalCaret - token.SourceStart, path.Length);
            }

            output.Append(path);
        }

        return output.Append(document.Text, offset, document.Text.Length - offset).ToString();
    }
}
