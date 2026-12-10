// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class MarkdownCanvasDocument
{
    internal IReadOnlyList<(MarkdownDiagnostic Diagnostic, string? Type)> Issues { get; private set; } = [];

    internal bool IsSourceFallback { get; private set; }

    internal static string VisibleSource(MarkdownDocumentSnapshot snapshot, bool showFrontMatter)
    {
        if (showFrontMatter || !snapshot.ReadFeatures.HasFlag(MarkdownFeatures.FrontMatter))
        {
            return snapshot.Text;
        }

        if (snapshot.SyntaxTree?.FirstOrDefault() is Markdig.Extensions.Yaml.YamlFrontMatterBlock header)
        {
            return snapshot.Text[Math.Clamp(header.Span.End + 1, 0, snapshot.Text.Length)..].TrimStart('\r', '\n');
        }

        return snapshot.SyntaxTree is null ? snapshot.Text[UnparsedBodyStart(snapshot.Text)..] : snapshot.Text;
    }

    // When the parser is unavailable, keep a fenced preamble out of the visible source.
    internal static int UnparsedBodyStart(string text)
    {
        var start = 0;
        var opening = true;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            if (opening && line.TrimEnd() is not "---")
            {
                return 0;
            }

            start += line.Length;
            if (start < text.Length && text[start] == '\r')
            {
                start++;
            }

            if (start < text.Length && text[start] == '\n')
            {
                start++;
            }

            if (!opening && line.TrimEnd() is "---" or "...")
            {
                if (start < text.Length && text[start] == '\r')
                {
                    start++;
                }

                if (start < text.Length && text[start] == '\n')
                {
                    start++;
                }

                return start;
            }

            opening = false;
        }

        return 0;
    }

    internal static MarkdownCanvasDocument Build(
        MarkdownDocumentSnapshot snapshot,
        bool editing,
        MarkdownRecoveryLog log,
        MarkdownDetailsState? detailsState = null,
        bool showFrontMatter = true,
        bool sourceOnly = false,
        (int Start, int End)? raw = null)
    {
        var attempt = new ProjectionAttempt { Probe = log.Probe, SourceOnly = sourceOnly };
        if (raw is { } region)
        {
            attempt.Skipped[region.Start] = region.End;
        }

        while (true)
        {
            try
            {
                if (!attempt.SourceOnly)
                {
                    attempt.Probe?.Invoke("ProjectDocument", null);
                    if (snapshot.SyntaxTree is null)
                    {
                        attempt.SourceOnly = true;
                        attempt.Issues.Add(
                            (MarkdownRecoveryLog.Describe(MarkdownFailureStage.Parse, "Parse", MarkdownRecovery.DocumentSource),
                                snapshot.ParseError));
                    }
                }

                return new(snapshot, editing, detailsState: detailsState, showFrontMatter: showFrontMatter, recovery: attempt)
                {
                    IsSourceFallback = attempt.SourceOnly, Issues = attempt.Issues
                };
            }
            catch (Exception error) when (!attempt.SourceOnly && MarkdownRecoveryLog.CanRecover(error))
            {
                // Discard partial indexes, tables and wrappers, then rebuild without the failing region.
                if (attempt.Active is { } range
                    && range.End > range.Start
                    && attempt.Skipped.Count < 4
                    && attempt.Skipped.TryAdd(range.Start, range.End))
                {
                    attempt.Issues.Add(
                        (MarkdownRecoveryLog.Describe(MarkdownFailureStage.Projection, "ProjectBlock", MarkdownRecovery.BlockSource, range.Start, range.End - range.Start),
                            error.GetType().Name));
                }
                else
                {
                    attempt.SourceOnly = true;
                    attempt.Issues.Clear();
                    attempt.Issues.Add(
                        (MarkdownRecoveryLog.Describe(MarkdownFailureStage.Projection, "ProjectDocument", MarkdownRecovery.DocumentSource),
                            error.GetType().Name));
                }

                attempt.Active = null;
            }
        }
    }

    internal sealed class ProjectionAttempt
    {
        internal readonly Dictionary<int, int> Skipped = [];
        internal readonly List<(MarkdownDiagnostic Diagnostic, string? Type)> Issues = [];
        internal (int Start, int End)? Active;
        internal Action<string, int?>? Probe;
        internal bool SourceOnly;
        internal int BodyStart;
    }
}
