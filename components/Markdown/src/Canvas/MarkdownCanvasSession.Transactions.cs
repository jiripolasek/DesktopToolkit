// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasSession
{
    private bool _draft;
    private bool _changed;
    private bool _selectionChanged;
    private long _version;

    internal MarkdownRecoveryLog Recovery { get; set; } = new();

    private void Execute(Action<MarkdownCanvasSession> action, string? literal = null, [CallerMemberName] string operation = "")
    {
        this.Execute(
            draft =>
            {
                action(draft);
                return true;
            }, operation, literal);
    }

    private bool ExecuteEdit(Action<MarkdownCanvasSession> action, string? literal = null, [CallerMemberName] string operation = "")
    {
        return this.Execute(
            draft =>
            {
                var source = draft.Document.Source;
                action(draft);
                return draft.Document.Source != source;
            }, operation, literal, recoveredResult: true);
    }

    private T Execute<T>(
        Func<MarkdownCanvasSession, T> action,
        [CallerMemberName] string operation = "",
        string? literal = null,
        T recoveredResult = default!)
    {
        if (this._draft)
        {
            return action(this);
        }

        // History is persistent. A draft only allocates the changed path and cannot notify the live view.
        var version = this._version;
        var original = this.Document;
        var part = original.PartAt(this.Selection.Start);
        var stage = operation.StartsWith("Paste", StringComparison.Ordinal) ? MarkdownFailureStage.Paste :
            literal is not null || operation == nameof(this.Compose) ? MarkdownFailureStage.Input : MarkdownFailureStage.Command;
        var draft = this.Draft();
        T result;
        Exception? failure = null;
        var recoveredInput = false;
        try
        {
            this.Recovery.Probe?.Invoke(operation, part.From);
            result = action(draft);
            draft.Validate();
            this.Recovery.Probe?.Invoke("BeforeCommit", part.From);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            if (version != this._version)
            {
                return default!;
            }

            failure = error;
            result = default!;
            draft = this.Draft();
            if (operation == nameof(this.Compose))
            {
                draft.CancelComposition();
            }

            if (!string.IsNullOrEmpty(literal))
            {
                try
                {
                    this.Recovery.Probe?.Invoke("LiteralInput", part.From);
                    var baseline = draft.Document;
                    draft.Replace(literal, literalPaste: true);
                    draft.Validate();
                    recoveredInput = draft.Document != baseline;
                    if (recoveredInput)
                    {
                        result = recoveredResult;
                    }
                }
                catch (Exception retry) when (MarkdownRecoveryLog.CanRecover(retry))
                {
                    draft = this.Draft();
                    if (operation == nameof(this.Compose))
                    {
                        draft.CancelComposition();
                    }
                }
            }

            if (!draft._changed)
            {
                this.Recovery.Report(stage, operation, MarkdownRecovery.Rejected, failure, part.From, part.To - part.From);
                return default!;
            }
        }

        // A host callback may have loaded a different document during preparation.
        if (this._version != version)
        {
            return default!;
        }

        if (operation is nameof(this.Copy) or nameof(PrepareBlockMove))
        {
            return result;
        }

        this._version++;
        this.Document = draft.Document;
        this._selection = draft._selection;
        this.SelectedBlock = draft.SelectedBlock;
        this._wholeDocument = draft._wholeDocument;
        this._typing = draft._typing;
        this._typingFormat = draft._typingFormat;
        this._compositionBase = draft._compositionBase;
        this._compositionBlock = draft._compositionBlock;
        this._compositionFormat = draft._compositionFormat;
        this._compositionSelection = draft._compositionSelection;
        this._compositionWholeDocument = draft._compositionWholeDocument;
        this._writeFeatures = draft._writeFeatures;
        this.FormattingPolicy = draft.FormattingPolicy;
        this._undo = draft._undo;
        this._redo = draft._redo;

        if (draft._changed)
        {
            this.Recovery.Begin(this.Document.Snapshot);
            if (this.Document != draft.Document)
            {
                return result;
            }

            this.Notify(this.Changed, nameof(this.Changed));
            if (this.Document != draft.Document)
            {
                return result;
            }

            this.Recovery.ReportProviderFailures(this.Document.Snapshot);
            foreach (var issue in draft.Document.Issues)
            {
                if (this.Document != draft.Document)
                {
                    return result;
                }

                this.Recovery.Report(issue.Diagnostic, issue.Type);
            }
        }
        else if (draft._selectionChanged)
        {
            this.Notify(this.SelectionChanged, nameof(this.SelectionChanged));
        }

        if (failure is not null)
        {
            this.Recovery.Report(stage, operation, recoveredInput ? MarkdownRecovery.LiteralText : MarkdownRecovery.Rejected, failure);
        }

        return result;
    }

    internal void RebuildPresentation((int Start, int End)? raw = null)
    {
        this.Execute(draft =>
        {
            var doc = draft.Document;
            var next = MarkdownCanvasDocument.Build(
                doc.Snapshot, doc.Editing, draft.Recovery, doc.DetailsState, doc.ShowFrontMatter, raw: raw);
            draft.Reproject(next);
        });
    }

    private MarkdownCanvasSession Draft()
    {
        var next = (MarkdownCanvasSession)this.MemberwiseClone();
        next._draft = true;
        next.Changed = (_, _) => next._changed = true;
        next.SelectionChanged = (_, _) => next._selectionChanged = true;
        return next;
    }

    private void Validate()
    {
        if (this.Selection.Start < 0
            || this.Selection.End > this.Document.Text.Length
            || this.SelectedBlock is { } selected && selected.Document != this.Document
            || this.Document.Source != this.Document.Snapshot.Text)
        {
            throw new InvalidOperationException("Invalid Markdown edit.");
        }
    }

    private void Notify(EventHandler? handlers, string operation)
    {
        if (handlers is null)
        {
            return;
        }

        if (this._draft)
        {
            handlers(this, EventArgs.Empty);
            return;
        }

        this.Recovery.Observe(handlers, h => h(this, EventArgs.Empty), operation);
    }
}
