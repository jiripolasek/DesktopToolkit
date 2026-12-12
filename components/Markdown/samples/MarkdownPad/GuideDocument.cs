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
                                 Try editing the [Mermaid diagram](#mermaid-diagrams) to see the preview change.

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

                                 Choose *... > Line numbers* in the code block header. The editor and preview pane each have their own setting.
                                 Numbering starts at 1 in each code block outside tables. Wrapped lines keep one number.
                                 In the editor, turn off *... > Word wrap* to scroll a wide block sideways with Shift and the mouse wheel.

                                 ```csharp
                                 var editor = new MarkdownEditor
                                 {
                                     Text = "# Hello",
                                     ShowCodeLineNumbers = true,
                                 };
                                 ```

                                 ## Mermaid diagrams

                                 Choose *Insert > Mermaid diagram* to start a flowchart. For an existing code block, choose *Mermaid* in its header to enable highlighting and a diagram.

                                 In a flowchart, `A[Draft]` draws a box, `B{Ready?}` draws a decision and `A --> B` connects them.
                                 Try changing `TD` to `LR` below to switch from top-down to left-to-right layout.

                                 Turn on *View > Preview pane* to see the diagram beside its source. Use the Copy button above the diagram to copy the Mermaid code.

                                 ```mermaid
                                 flowchart TD
                                     accTitle: Reviewing a draft
                                     accDescr: Edit the draft until it passes review, then save and share it.
                                     Open[Open draft] --> Edit[Edit text]
                                     Edit --> Review{Ready to publish?}
                                     Review -->|No| Edit
                                     Review -->|Yes| Save[Save changes]
                                     Save --> Share[Share link]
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
