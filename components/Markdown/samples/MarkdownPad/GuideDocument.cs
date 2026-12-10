// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

/// <summary>A short Markdown reference that doubles as a feature tour of the editor.</summary>
internal static class GuideDocument
{
    internal const string Text = """
                                 # Markdown guide

                                 Markdown Pad edits **GitHub Flavored Markdown** directly. Type the syntax or use the toolbar, menus and shortcuts.
                                 Switch to *View > Markdown source* (Ctrl+Shift+M) at any time to see the text that will be saved.

                                 > [!TIP]
                                 > Open a `README.md` from a local clone. Images and links resolve like on GitHub, and links to other Markdown files open here.

                                 ## Text

                                 | Style | Markdown | Shortcut |
                                 | :--- | :--- | :--- |
                                 | **Bold** | `**text**` | Ctrl+B |
                                 | *Italic* | `*text*` | Ctrl+I |
                                 | <ins>Underline</ins> | `<ins>text</ins>` | Ctrl+U |
                                 | ~~Strikethrough~~ | `~~text~~` | |
                                 | `Code` | `` `text` `` | Ctrl+E |
                                 | [Link](https://github.com) | `[text](url)` | Ctrl+K |

                                 Water is H<sub>2</sub>O and the area is 4 m<sup>2</sup>. Emoji shortcodes work too :rocket:

                                 ## Paragraphs

                                 Use Ctrl+Alt+1 to Ctrl+Alt+6 for headings and Ctrl+Alt+0 for normal text.

                                 - Bulleted item
                                   - Nested item
                                 1. Numbered item
                                 2. Another item
                                 - [x] Finished task
                                 - [ ] Open task

                                 > A quotation. Change it to a callout from *Format > Callout*.

                                 > [!WARNING]
                                 > Callouts come in five kinds: note, tip, important, warning and caution.

                                 ## Code

                                 ```csharp
                                 var editor = new MarkdownEditor { Text = "# Hello" };
                                 ```

                                 ```mermaid
                                 flowchart LR
                                     Open --> Edit --> Save
                                 ```

                                 ## More

                                 <details>
                                 <summary>Collapsible section</summary>

                                 Hidden until expanded.

                                 </details>

                                 Footnotes keep references tidy.[^1]

                                 ---

                                 [^1]: Insert one from *Insert > Footnote*.
                                 """;
}
