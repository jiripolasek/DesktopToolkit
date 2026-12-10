// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>The kind of a document block or the formatted block at the caret.</summary>
public enum MarkdownBlockKind
{
    /// <summary>A body paragraph.</summary>
    Paragraph,

    /// <summary>A heading of levels one through six.</summary>
    Heading,

    /// <summary>The text of a list item.</summary>
    ListItem,

    /// <summary>A quoted paragraph.</summary>
    BlockQuote,

    /// <summary>A GitHub alert paragraph.</summary>
    Alert,

    /// <summary>A fenced, indented, or HTML preformatted code block.</summary>
    CodeBlock,

    /// <summary>Ordinary text in a table cell.</summary>
    TableCell,

    /// <summary>The caption of a table.</summary>
    TableCaption,

    /// <summary>A collapsible details element, or its summary at the caret.</summary>
    CollapsibleSection,

    /// <summary>The term in a definition list.</summary>
    DefinitionTerm,

    /// <summary>A definition of a term.</summary>
    DefinitionDescription,

    /// <summary>The body of a footnote.</summary>
    Footnote,

    /// <summary>A horizontal rule.</summary>
    ThematicBreak,

    /// <summary>The YAML metadata at the start of the document.</summary>
    FrontMatter,

    /// <summary>A block displayed as literal Markdown or HTML source.</summary>
    Source,

    /// <summary>A list containing ordered, bulleted, or task items.</summary>
    List,

    /// <summary>A table of rows and cells.</summary>
    Table,

    /// <summary>A row in a table.</summary>
    TableRow,

    /// <summary>A block of authored HTML.</summary>
    Html,

    /// <summary>A list of terms and their definitions.</summary>
    DefinitionList,

    /// <summary>An entry within a definition list.</summary>
    DefinitionItem,

    /// <summary>The viewer's generated section containing referenced footnotes.</summary>
    FootnoteSection,

    /// <summary>A reference-style link definition.</summary>
    LinkDefinition,

    /// <summary>A host-defined leaf or container with its own Markdown delimiters.</summary>
    Custom,
}

/// <summary>The style of the innermost list item at the caret.</summary>
public enum MarkdownListStyle
{
    /// <summary>The caret is outside a list item.</summary>
    None,

    /// <summary>A bulleted list item.</summary>
    Unordered,

    /// <summary>A numbered list item.</summary>
    Ordered,

    /// <summary>A list item with a task checkbox.</summary>
    Task,
}

/// <summary>The five GitHub blockquote alert types.</summary>
public enum MarkdownAlertKind
{
    /// <summary>Useful information.</summary>
    Note,

    /// <summary>Helpful advice.</summary>
    Tip,

    /// <summary>Essential information.</summary>
    Important,

    /// <summary>A potential problem requiring attention.</summary>
    Warning,

    /// <summary>A risk with serious consequences.</summary>
    Caution,
}

/// <summary>Inline formatting available to the native canvas editor's toolbar.</summary>
[Flags]
public enum MarkdownTextFormat
{
    /// <summary>No inline formatting.</summary>
    None = 0,

    /// <summary>Strong emphasis.</summary>
    Bold = (int)MarkdownStyle.Bold,

    /// <summary>Italic emphasis.</summary>
    Italic = (int)MarkdownStyle.Italic,

    /// <summary>A literal inline code span.</summary>
    InlineCode = (int)MarkdownStyle.Code,

    /// <summary>A line through the text.</summary>
    Strikethrough = (int)MarkdownStyle.Strike,

    /// <summary>Raised text.</summary>
    Superscript = (int)MarkdownStyle.Superscript,

    /// <summary>Lowered text.</summary>
    Subscript = (int)MarkdownStyle.Subscript,

    /// <summary>Underlined text.</summary>
    Underline = (int)MarkdownStyle.Underline,

    /// <summary>All supported inline text formats.</summary>
    All = Bold | Italic | InlineCode | Strikethrough | Superscript | Subscript | Underline,
}

/// <summary>The formatting and commands at the editor's current selection.</summary>
public readonly record struct MarkdownFormattingState
{
    /// <summary>Gets the localized name of the block at the caret.</summary>
    public string ParagraphStyleName { get; internal init; }

    /// <summary>Gets the type of the active block, independently of its localized label.</summary>
    public MarkdownBlockKind BlockKind { get; internal init; }

    /// <summary>Gets the heading level from one through six, or zero outside a heading.</summary>
    public int HeadingLevel { get; internal init; }

    /// <summary>Gets the enclosing list style at the active end of the selection.</summary>
    public MarkdownListStyle ListStyle { get; internal init; }

    /// <summary>Gets the declared code language identifier, or null when no language is declared.</summary>
    public string? CodeLanguage { get; internal init; }

    /// <summary>Gets the recognized GitHub alert type enclosing the caret, if any.</summary>
    public MarkdownAlertKind? AlertKind { get; internal init; }

    /// <summary>Gets the authored open attribute of the enclosing collapsible section, or null outside a section.</summary>
    public bool? CollapsibleSectionOpenByDefault { get; internal init; }

    /// <summary>Gets the formats shared by the selected text or armed for typing at the caret.</summary>
    public MarkdownTextFormat ActiveFormats { get; internal init; }

    /// <summary>Gets the formats that can be changed at this selection.</summary>
    public MarkdownTextFormat AvailableFormats { get; internal init; }

    /// <summary>Gets whether the active paragraph can change style.</summary>
    public bool CanChangeParagraphStyle { get; internal init; }

    /// <summary>Gets whether list commands are available at the caret.</summary>
    public bool CanChangeListStyle { get; internal init; }

    /// <summary>Gets whether the current block can be made into an alert or its type changed.</summary>
    public bool CanChangeAlertKind { get; internal init; }

    /// <summary>Gets whether a footnote can be inserted at this position.</summary>
    public bool CanInsertFootnote { get; internal init; }

    /// <summary>Gets whether an edit can be undone.</summary>
    public bool CanUndo { get; internal init; }

    /// <summary>Gets whether an edit can be redone.</summary>
    public bool CanRedo { get; internal init; }
}
