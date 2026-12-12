// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Identifies the operation that could not complete normally.</summary>
public enum MarkdownFailureStage
{
    /// <summary>Reading the Markdown syntax.</summary>
    Parse,

    /// <summary>Mapping source to editable blocks.</summary>
    Projection,

    /// <summary>Applying a document command.</summary>
    Command,

    /// <summary>Committing typed or composed text.</summary>
    Input,

    /// <summary>Importing clipboard data.</summary>
    Paste,

    /// <summary>Measuring or arranging the document.</summary>
    Layout,

    /// <summary>Drawing text or building native elements.</summary>
    Rendering,

    /// <summary>Calling a host-supplied service or event.</summary>
    Host,

    /// <summary>Serving an accessibility client.</summary>
    Automation,
}

/// <summary>Describes the outcome after a failure.</summary>
public enum MarkdownRecovery
{
    /// <summary>The operation left the committed document unchanged.</summary>
    Rejected,

    /// <summary>The input was inserted as literal text.</summary>
    LiteralText,

    /// <summary>The affected region is shown as source.</summary>
    BlockSource,

    /// <summary>The visible document is shown as source.</summary>
    DocumentSource,

    /// <summary>The code has no syntax colors.</summary>
    PlainCode,

    /// <summary>An unavailable object has a placeholder.</summary>
    Placeholder,

    /// <summary>The failing operation was skipped.</summary>
    Skipped,

    /// <summary>The presentation was recreated.</summary>
    Rebuilt,
}

/// <summary>A diagnostic for one revision. Optional offsets and lengths count UTF-16 code units.</summary>
/// <param name="Code">Identifier for the failure, suitable for grouping reports.</param>
/// <param name="Stage">Part of the control that reported the failure.</param>
/// <param name="Operation">Name of the operation or host callback that failed.</param>
/// <param name="Recovery">Action taken to keep the document usable.</param>
/// <param name="Message">Description of the failure without document content or exception details.</param>
/// <param name="SourceStart">Zero-based offset in the reported revision, or null if unknown.</param>
/// <param name="SourceLength">Length of the affected source range, or null if unknown.</param>
public sealed record MarkdownDiagnostic(
    string Code,
    MarkdownFailureStage Stage,
    string Operation,
    MarkdownRecovery Recovery,
    string Message,
    int? SourceStart = null,
    int? SourceLength = null);

/// <summary>Describes a failure without exposing authored text or exception messages.</summary>
public sealed class MarkdownFailureEventArgs : EventArgs
{
    /// <summary>Gets the operation, source location and recovery result.</summary>
    public MarkdownDiagnostic Diagnostic { get; }

    /// <summary>Gets the exception type name when available.</summary>
    public string? ExceptionType { get; }

    internal MarkdownFailureEventArgs(MarkdownDiagnostic diagnostic, string? exceptionType)
    {
        this.Diagnostic = diagnostic;
        this.ExceptionType = exceptionType;
    }
}

public sealed partial class MarkdownEditor
{
    /// <summary>Occurs when diagnostics are added or cleared.</summary>
    public event EventHandler? DiagnosticsChanged;

    /// <summary>Reports an unexpected failure once per affected operation and location.</summary>
    public event EventHandler<MarkdownFailureEventArgs>? Failed;

    internal MarkdownRecoveryLog Recovery => this.Session.Recovery;

    /// <summary>Gets bounded, source-free diagnostics for the current revision.</summary>
    public IReadOnlyList<MarkdownDiagnostic> Diagnostics => this.Recovery.Items;

    private void ConnectRecovery()
    {
        this.Recovery.Changed = () => this.Recovery.Observe(
            this.DiagnosticsChanged, h => h(this, EventArgs.Empty), nameof(this.DiagnosticsChanged));
        this.Recovery.Failed = args =>
        {
            this.Recovery.Observe(this.Failed, h => h(this, args), nameof(this.Failed));
            if (this.Diagnostics.Contains(args.Diagnostic))
            {
                this.ShowRecoveryNotice(args.Diagnostic);
            }
        };
    }
}

public sealed partial class MarkdownViewer
{
    /// <summary>Occurs when diagnostics are added or cleared.</summary>
    public event EventHandler? DiagnosticsChanged;

    /// <summary>Reports an unexpected failure once per affected operation and location.</summary>
    public event EventHandler<MarkdownFailureEventArgs>? Failed;

    internal MarkdownRecoveryLog Recovery { get; } = new();

    /// <summary>Gets bounded, source-free diagnostics for the current revision.</summary>
    public IReadOnlyList<MarkdownDiagnostic> Diagnostics => this.Recovery.Items;

    private void ConnectRecovery()
    {
        this.Recovery.Changed = () => this.Recovery.Observe(
            this.DiagnosticsChanged, h => h(this, EventArgs.Empty), nameof(this.DiagnosticsChanged));
        this.Recovery.Failed = args =>
        {
            this.Recovery.Observe(this.Failed, h => h(this, args), nameof(this.Failed));
            if (this.Diagnostics.Contains(args.Diagnostic))
            {
                this._viewport?.ShowRecoveryNotice(args.Diagnostic);
            }
        };
    }
}

internal sealed class MarkdownRecoveryLog
{
    private MarkdownDocumentSnapshot? _revision;
    private bool _notifying;

    internal Action? Changed { get; set; }

    internal Action<MarkdownFailureEventArgs>? Failed { get; set; }

    internal Action<string, int?>? Probe { get; set; }

    internal IReadOnlyList<MarkdownDiagnostic> Items { get; private set; } = [];

    [field: ThreadStatic]
    internal static Action<MarkdownDiagnostic>? TestObserver { get; set; }

    internal static bool CanRecover(Exception error)
    {
        return error is not (OutOfMemoryException or AccessViolationException or StackOverflowException);
    }

    internal void Observe<T>(T? handlers, Action<T> invoke, string operation)
        where T : Delegate
    {
        if (handlers is null)
        {
            return;
        }

        foreach (T callback in handlers.GetInvocationList())
        {
            try
            {
                invoke(callback);
            }
            catch (Exception error) when (CanRecover(error))
            {
                this.Report(MarkdownFailureStage.Host, operation, MarkdownRecovery.Skipped, error);
            }
        }
    }

    internal void ReportProviderFailures(MarkdownDocumentSnapshot snapshot)
    {
        if (snapshot == this._revision && snapshot.EmojiError is { } type)
        {
            this.Report(Describe(MarkdownFailureStage.Host, "ResolveEmoji", MarkdownRecovery.Skipped), type);
        }

        if (snapshot == this._revision && snapshot.LinkTokenError is { } tokenError)
        {
            this.Report(Describe(MarkdownFailureStage.Host, "SelectLinkToken", MarkdownRecovery.Skipped), tokenError);
        }
    }

    internal void Begin(MarkdownDocumentSnapshot snapshot, bool reset = false)
    {
        if (snapshot == this._revision && !reset)
        {
            return;
        }

        this._revision = snapshot;
        if (this.Items.Count == 0)
        {
            return;
        }

        this.Items = [];
        this.Notify(null);
    }

    internal void Report(
        MarkdownFailureStage stage,
        string operation,
        MarkdownRecovery recovery,
        Exception? error,
        int? start = null,
        int? length = null)
    {
        this.Report(Describe(stage, operation, recovery, start, length), error?.GetType().Name);
    }

    internal static MarkdownDiagnostic Describe(
        MarkdownFailureStage stage,
        string operation,
        MarkdownRecovery recovery,
        int? start = null,
        int? length = null)
    {
        return new(
            "MD" + ((int)stage + 1).ToString("D3", System.Globalization.CultureInfo.InvariantCulture), stage, operation, recovery,
            recovery switch
            {
                MarkdownRecovery.BlockSource => "This block is displayed as Markdown source.",
                MarkdownRecovery.DocumentSource => "The document is displayed as Markdown source.",
                MarkdownRecovery.LiteralText => "Text was inserted without automatic formatting.",
                MarkdownRecovery.PlainCode => "Code is displayed without highlighting.",
                MarkdownRecovery.Placeholder => "A placeholder is displayed for unavailable content.",
                MarkdownRecovery.Rebuilt => "The presentation was rebuilt.",
                MarkdownRecovery.Skipped => "An optional operation was skipped.",
                _ => "The operation could not be applied."
            }, start, length);
    }

    internal void Report(MarkdownDiagnostic diagnostic, string? type)
    {
        TestObserver?.Invoke(diagnostic);
        if (this._notifying || this.Items.Count >= 64 || this.Items.Contains(diagnostic))
        {
            return;
        }

        this.Items = Array.AsReadOnly<MarkdownDiagnostic>([.. this.Items, diagnostic]);
        this.Notify(new(diagnostic, type));
    }

    private void Notify(MarkdownFailureEventArgs? failure)
    {
        if (this._notifying)
        {
            return;
        }

        this._notifying = true;
        try
        {
            try
            {
                this.Changed?.Invoke();
            }
            catch (Exception ex) when (CanRecover(ex))
            {
                System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
            }

            if (failure is null)
            {
                return;
            }

            System.Diagnostics.Debug.WriteLine($"{failure.Diagnostic.Code} {failure.Diagnostic.Operation}: {failure.Diagnostic.Recovery}");
            this.Failed?.Invoke(failure);
        }
        catch (Exception ex) when (CanRecover(ex))
        {
            System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
        }
        finally
        {
            this._notifying = false;
        }
    }
}
