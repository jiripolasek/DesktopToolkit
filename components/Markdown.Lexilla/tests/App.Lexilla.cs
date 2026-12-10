// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Microsoft.UI.Xaml;
using WinUIEditor;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task WinUIEditHighlightParity()
    {
        const string snippet = "/* \U0001f331 */ return \"bloom\"; // TODO: count\r\n"
                               + "public int Read() => 12;\r\n/* multi\r\nline */\r\n/// <summary>Field</summary>";
        var provider = new LexillaCodeHighlighter();
        Check(
            provider.Highlight("mermaid", snippet).Count == 0 && provider.Highlight("cs", "").Count == 0,
            "Plain and empty code should have no tokens.");
        (string Name, string Alias, string Body)[] examples =
        [
            ("csharp", "CS", snippet),
            ("cpp", "c++", "#include <vector>\nint main() { /* count */ return 3; }"),
            ("javascript", "js", "const count = 2;\n// flowers\nif (count) return \"open\";"),
            ("json", "jsonc", "{\"count\": 12, \"open\": true, \"url\": \"https://example.com/a\", /* flowers */ \"note\": \"a\\\\tb\"}"),
            ("xml", "XAML", "<?xml version='1.0'?><Grid Width=\"42\"><!-- field --><Text>seed</Text></Grid>"),
            ("html", "htm", "<p title='field'>&amp;</p><script>const x = 1; if (x) return true;</script>"),
            ("yaml", "yml", "---\r\n# field\r\nname: \u00e9tude\r\nopen: true\r\ncount: 12\r\nlines: |\r\n  a\r\n  b\r\n"),
            ("html", "html",
                "<!DOCTYPE html><div data-n=\"1 > 0\"><br/><script>function f(v) { if (v) return true; else throw v; }</script></div>"),
            ("xml", "xml", "<Page x:Name=\"Demo\"><Grid/><TextBlock Text=\"\u82b1 \U0001F331\" /></Page>"),
            ("csharp", "c#", "var name = \"\u00e9\U0001F331\";\r\n// FIXME: rename\r\nif (name != null) return name;"),
            ("cpp", "cxx", "#define VALUE 0x20\n// TODO: \u03b1\nconst char *s = R\"(a\\b)\";\nreturn VALUE;"),
            ("javascript", "javascript", "let text = '\u20ac';\nif (/a+b/.test(text)) { return false; }"),
            ("json", "json", "{ \"@id\": \"urn:test\", \"message\": \"\u82b1\U0001F331\", \"value\": -12.5e+1, \"flags\": [true, null] }"),
            ("yaml", "yaml", "defaults: &a\n  enabled: yes\ncopy: *a\nlist:\n  - 123\n  - \"\u82b1\"\n"),
        ];
        Check(
            provider.Languages.Select(l => l.Id).ToHashSet().SetEquals(examples.Select(e => e.Name)),
            "Every advertised language needs a WinUIEdit reference fixture.");
        foreach (var language in provider.Languages)
        {
            var sample = examples.First(e => e.Name == language.Id).Body;
            var expected = provider.Highlight(language.Id, sample);
            foreach (var alias in language.Aliases ?? [])
            {
                Check(
                    expected.SequenceEqual(provider.Highlight(alias.ToUpperInvariant(), sample)),
                    $"Lexilla alias {alias} diverged from {language.Id}.");
            }
        }

        foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
        {
            var reference = new CodeEditorControl { RequestedTheme = theme, HighlightingLanguage = "csharp", Height = 140 };
            this._window.Content = reference;
            await WaitFor(
                () => reference.IsLoaded
                      && reference.ActualTheme == theme
                      && (reference.Editor.StyleGetFore(1) & 0xFFFFFF) == (theme == ElementTheme.Light ? 0x008000 : 0x55996A),
                () => $"WinUIEdit did not apply {theme} syntax colors (comment {reference.Editor.StyleGetFore(1):X8}).");
            foreach (var example in examples)
            {
                var spans = await Task.Run(() => provider.Highlight(example.Alias, example.Body));
                Check(
                    spans.Count > 1 && spans[^1].Start + spans[^1].Length == example.Body.Length, $"Missing {example.Name} highlighting.");
                reference.HighlightingLanguage = example.Name;
                reference.ResetLexer();
                reference.Editor.SetText(example.Body);
                reference.Editor.Colourise(0, -1);
                var position = 0;
                var bytes = 0;
                foreach (var rune in example.Body.EnumerateRunes())
                {
                    var style = spans.Single(s => position >= s.Start && position < s.Start + s.Length).Style;
                    var native = reference.Editor.GetStyleIndexAt(bytes);
                    var color = theme == ElementTheme.Dark ? style.Dark : style.Light;
                    var expected = color.R | color.G << 8 | color.B << 16;
                    var actual = reference.Editor.StyleGetFore(native) & 0xFFFFFF;
                    Check(
                        actual == expected
                        && reference.Editor.StyleGetBold(native) == style.Bold
                        && reference.Editor.StyleGetItalic(native) == style.Italic
                        && reference.Editor.StyleGetUnderline(native) == style.Underline,
                        $"WinUIEdit {example.Name} {theme} at UTF-16 {position}, style {native}: expected {expected:X6} ({style.ResourceKey}), got {actual:X6}.");
                    bytes += rune.Utf8SequenceLength;
                    position += rune.Utf16SequenceLength;
                }
            }
        }
    }
}
