// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text.Json;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

internal sealed record GfmExample(int Number, string Section, string Markdown, string Html)
{
    internal static IReadOnlyList<GfmExample> All { get; } = Read();

    internal bool CompareBlocks => this.Section is not ("Raw HTML" or "HTML blocks" or "Disallowed Raw HTML (extension)");

    internal bool CompareInlines => this.Section is "Code spans" or "Soft line breaks" or "Hard line breaks" or "Textual content"
        or "Strikethrough (extension)" or "Emphasis and strong emphasis";

    private static List<GfmExample> Read()
    {
        using var file = new StreamReader(typeof(App).Assembly.GetManifestResourceStream("GfmExamples.jsonl")!);
        var examples = new List<GfmExample>();
        while (file.ReadLine() is { } line)
        {
            using var json = JsonDocument.Parse(line);
            var entry = json.RootElement;
            examples.Add(
                new(
                    entry.GetProperty("number").GetInt32(), entry.GetProperty("section").GetString()!,
                    entry.GetProperty("markdown").GetString()!, entry.GetProperty("html").GetString()!));
        }

        return examples;
    }
}
