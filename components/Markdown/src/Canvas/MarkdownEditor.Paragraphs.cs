// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    /// <summary>Occurs when a selection, edit, or policy change affects the formatting toolbar.</summary>
    public event EventHandler? FormattingChanged;

    private MarkdownFormattingState? _formatting;

    /// <summary>Gets the current formatting and available commands for a host toolbar.</summary>
    public MarkdownFormattingState Formatting => this._formatting ??= this.ReadFormatting();

    private void NotifyFormattingChanged()
    {
        this.NotifyFormattingChanged(this._formatting);
    }

    private void NotifyFormattingChanged(MarkdownFormattingState? previous)
    {
        this._formatting = null;
        if ((this.FormattingChanged is not null || this.PropertyChanged is not null) && this.Formatting != previous)
        {
            this.Recovery.Observe(this.PropertyChanged, h => h(this, new(nameof(this.Formatting))), nameof(this.PropertyChanged));
            this.Recovery.Observe(this.FormattingChanged, h => h(this, EventArgs.Empty), nameof(this.FormattingChanged));
        }
    }

    private MarkdownFormattingState ReadFormatting()
    {
        var part = this.Session.Document.PartAt(this.Session.Selection.Active);
        var alertKind = part.Alert is { } alert ? MarkdownBlockFormat.AlertKind(alert.Kind.ToString()) : null;
        var kind = GetBlockKind(part);
        var list = GetListStyle(part);
        var label = kind == MarkdownBlockKind.Heading
            ? WinUIResourceStrings.FormatDefault("HeadingFormat", part.Heading)
            : WinUIResourceStrings.Get(
                kind switch
                {
                    MarkdownBlockKind.FrontMatter => "MetadataStyle",
                    MarkdownBlockKind.ListItem when list == MarkdownListStyle.Task => "TaskList",
                    MarkdownBlockKind.ListItem when list == MarkdownListStyle.Ordered => "Numbered",
                    MarkdownBlockKind.ListItem => "Bullets",
                    MarkdownBlockKind.CodeBlock => "CodeBlock",
                    MarkdownBlockKind.BlockQuote => "Quote",
                    MarkdownBlockKind.Alert => alertKind?.ToString() ?? "AlertBlock",
                    MarkdownBlockKind.DefinitionTerm => "DefinitionTerm",
                    MarkdownBlockKind.DefinitionDescription => "DefinitionDescription",
                    MarkdownBlockKind.Footnote => "Footnote",
                    MarkdownBlockKind.ThematicBreak => "ThematicBreak",
                    MarkdownBlockKind.Source or MarkdownBlockKind.Custom => "Syntax",
                    MarkdownBlockKind.TableCell => "CellText",
                    _ => "Paragraph",
                });
        var (active, allowed) = this.Session.InlineState();
        var edit = !this.IsReadOnly;
        var canChangeAlert = edit && this.Session.CanSetAlertKind(part);
        var canStyle = CanStyle(part) || this.Session.CanStylePipeCell(part);
        return new()
        {
            ParagraphStyleName = label,
            BlockKind = kind,
            HeadingLevel = kind == MarkdownBlockKind.Heading ? part.Heading : 0,
            ListStyle = list,
            CodeLanguage = kind == MarkdownBlockKind.CodeBlock && part.FenceInfo is { Length: > 0 } language ? language : null,
            AlertKind = alertKind,
            CollapsibleSectionOpenByDefault = this.Session.DisclosureAround(this.CaretBlockSource)?.InitiallyOpen,
            ActiveFormats = (MarkdownTextFormat)active,
            AvailableFormats = edit ? (MarkdownTextFormat)allowed : MarkdownTextFormat.None,
            CanChangeParagraphStyle = edit && (canStyle || part.Alert is not null || this.Session.CanAlignBlock() || canChangeAlert),
            CanChangeListStyle
                = edit && (canStyle && BlockStyle.Lists.Any(style => this.CanApplyStyle(style, part)) || part.Definition is not null),
            CanChangeAlertKind = canChangeAlert,
            CanInsertFootnote = edit && this.Session.CanInsertFootnote(),
            CanUndo = edit && this.Session.CanUndo,
            CanRedo = edit && this.Session.CanRedo,
        };
    }

    private static MarkdownBlockKind GetBlockKind(CanvasParagraph part)
    {
        return part.Kind switch
        {
            _ when part.Block?.Syntax is ExtensionLeaf => MarkdownBlockKind.Custom,
            _ when part.Block?.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock => MarkdownBlockKind.FrontMatter,
            _ when part.IsSummary => MarkdownBlockKind.CollapsibleSection,
            _ when part.CaptionFor is not null => MarkdownBlockKind.TableCaption,
            CanvasParagraphKind.Heading => MarkdownBlockKind.Heading,
            CanvasParagraphKind.List => MarkdownBlockKind.ListItem,
            CanvasParagraphKind.Code => MarkdownBlockKind.CodeBlock,
            CanvasParagraphKind.Quote => MarkdownBlockKind.BlockQuote,
            CanvasParagraphKind.Alert => MarkdownBlockKind.Alert,
            CanvasParagraphKind.DefinitionTerm => MarkdownBlockKind.DefinitionTerm,
            CanvasParagraphKind.DefinitionDescription => MarkdownBlockKind.DefinitionDescription,
            CanvasParagraphKind.Footnote => MarkdownBlockKind.Footnote,
            CanvasParagraphKind.Rule => MarkdownBlockKind.ThematicBreak,
            CanvasParagraphKind.Source => MarkdownBlockKind.Source,
            _ => part.Cell is null ? MarkdownBlockKind.Paragraph : MarkdownBlockKind.TableCell,
        };
    }

    private static MarkdownListStyle GetListStyle(CanvasParagraph part)
    {
        if (part.TaskOffset >= 0)
        {
            return MarkdownListStyle.Task;
        }

        for (var block = part.HtmlItem ?? part.Block; block is not null; block = block.Parent)
        {
            if (block.HtmlTag?.Name == "ul")
            {
                return MarkdownListStyle.Unordered;
            }

            if (block.HtmlTag?.Name == "ol")
            {
                return MarkdownListStyle.Ordered;
            }

            if (block.HtmlTag?.Name == "table" || block.Syntax is Markdig.Extensions.Tables.Table)
            {
                break;
            }

            if (block.Syntax is ListItemBlock { Parent: ListBlock } item)
            {
                return MarkdownBlock.StyleOf(item);
            }
        }

        return part.Kind == CanvasParagraphKind.List ? MarkdownListStyle.Unordered : MarkdownListStyle.None;
    }

    /// <summary>Toggles superscript on the selection or for subsequent typing.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleSuperscript()
    {
        return this.ToggleStyle(MarkdownStyle.Superscript);
    }

    /// <summary>Toggles subscript on the selection or for subsequent typing.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleSubscript()
    {
        return this.ToggleStyle(MarkdownStyle.Subscript);
    }

    /// <summary>Toggles underline on the selection or for subsequent typing.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleUnderline()
    {
        return this.ToggleStyle(MarkdownStyle.Underline);
    }

    /// <summary>Toggles strikethrough on the selection or for subsequent typing.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleStrikethrough()
    {
        return this.ToggleStyle(MarkdownStyle.Strike);
    }

    /// <summary>Toggles inline code on the selection or for subsequent typing.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleInlineCode()
    {
        return this.ToggleStyle(MarkdownStyle.Code);
    }

    private bool ToggleStyle(MarkdownStyle style)
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.ToggleStyle(style))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    /// <summary>Creates commands for additional inline text formats.</summary>
    /// <returns>A new flyout of inline formatting commands for the current selection.</returns>
    public MenuFlyout CreateInlineFormattingFlyout()
    {
        var menu = this.CreateEditorMenu();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            this.AddInlineFormats(menu.Items);
        };
        return menu;
    }

    private void AddInlineFormats(IList<MenuFlyoutItemBase> items)
    {
        var state = this.Formatting;
        Add("Code", MarkdownStyle.Code, this.ToggleInlineCode, MarkdownEditorCommand.InlineCode);
        Add("Strike", MarkdownStyle.Strike, this.ToggleStrikethrough);
        Add("Superscript", MarkdownStyle.Superscript, this.ToggleSuperscript);
        Add("Subscript", MarkdownStyle.Subscript, this.ToggleSubscript);
        Add("Underline", MarkdownStyle.Underline, this.ToggleUnderline, MarkdownEditorCommand.Underline);

        void Add(string key, MarkdownStyle style, Func<bool> toggle, MarkdownEditorCommand? command = null)
        {
            var item = new ToggleMenuFlyoutItem
            {
                Text = WinUIResourceStrings.Get(key),
                IsEnabled = state.AvailableFormats.HasFlag((MarkdownTextFormat)style),
                IsChecked = state.ActiveFormats.HasFlag((MarkdownTextFormat)style)
            };
            AutomationProperties.SetAutomationId(item, key);
            if (command is { } shortcut)
            {
                this.SetShortcutText(item, shortcut);
            }

            item.RegisterPropertyChangedCallback(ToggleMenuFlyoutItem.IsCheckedProperty, (_, _) => toggle());
            items.Add(item);
        }
    }

    /// <summary>Creates a definition list, using the current paragraph as its first term where possible.</summary>
    /// <returns>True if the definition list was inserted.</returns>
    public bool InsertDefinitionList()
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.InsertDefinitionList())
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    /// <summary>Changes the selected paragraphs to a heading, or to body text when level is zero. Unlike the shortcuts, this never toggles.</summary>
    /// <param name="level">Heading level from 1 to 6, or zero for an ordinary paragraph.</param>
    /// <exception cref="ArgumentOutOfRangeException">The level is outside 0 to 6.</exception>
    /// <returns>True if at least one selected paragraph changed style.</returns>
    public bool SetHeadingLevel(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, 6);
        return this.ApplyParagraphStyle(BlockStyle.Paragraphs[level], toggle: false);
    }

    /// <summary>Creates a paragraph-style picker, optionally including list styles.</summary>
    /// <param name="includeLists">True to offer list styles alongside paragraph styles.</param>
    /// <returns>A new flyout whose commands are refreshed when it opens.</returns>
    public MenuFlyout CreateParagraphStyleFlyout(bool includeLists = true)
    {
        var menu = this.CreateEditorMenu();
        menu.Opening += (_, _) =>
        {
            this.FlushInput();
            menu.Items.Clear();
            this.AddParagraphStyles(menu.Items, includeLists);
        };
        return menu;
    }

    /// <summary>Creates a list picker. Choosing the current list style returns the item to body text.</summary>
    /// <returns>A new flyout of list styles for the current selection.</returns>
    public MenuFlyout CreateListStyleFlyout()
    {
        var menu = this.CreateEditorMenu();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            var part = this.Session.Document.PartAt(this.Session.Selection.Active);
            this.AddListStyles(menu.Items, part);
            this.AddTaskCommand(menu.Items, part);
            this.AddDefinitionStyles(menu.Items, part);
        };
        return menu;
    }

    private void AddTaskCommand(IList<MenuFlyoutItemBase> items, CanvasParagraph part)
    {
        var document = this.Session.Document;
        if (this.IsReadOnly || document.TaskFor(part) is not { } task)
        {
            return;
        }

        var command = new ToggleMenuFlyoutItem
        {
            Text = WinUIResourceStrings.Get("ToggleTask"), IsChecked = document.Source[task.TaskOffset] != ' ',
        };
        AutomationProperties.SetAutomationId(command, "ToggleTask");
        this.SetShortcutText(command, MarkdownEditorCommand.ToggleTask);
        command.RegisterPropertyChangedCallback(
            ToggleMenuFlyoutItem.IsCheckedProperty, (_, _) =>
            {
                if (this.IsReadOnly || this.Session.Document != document)
                {
                    return;
                }

                this.Session.ToggleTask(task);
                this.FocusDocument();
            });
        items.Add(command);
    }

    private void AddListStyles(IList<MenuFlyoutItemBase> items, CanvasParagraph part)
    {
        part = this.ListStyleTarget(part);
        foreach (var style in BlockStyle.Lists)
        {
            this.AddStyleItem(items, part, style);
        }
    }

    private CanvasParagraph ListStyleTarget(CanvasParagraph part)
    {
        return part is { Kind: CanvasParagraphKind.List, Marker.Length: 0, Item: { } item }
            ? this.Session.Document.Parts.FirstOrDefault(p => p.Item == item && p.Kind == CanvasParagraphKind.List && p.Marker.Length > 0)
              ?? part
            : part;
    }

    private bool CanApplyStyle(BlockStyle style, CanvasParagraph part)
    {
        return !this.IsReadOnly
               && this.Session.FormattingPolicy.AllowsPrefix(style.Prefix)
               && (CanStyle(part)
                   || style.Id != "TaskList" && this.Session.CanStylePipeCell(part, style.Prefix)
                   || style == BlockStyle.Quote && part.Kind == CanvasParagraphKind.Alert && part.Alert is not null)
               && (style.Id != "TaskList" || part.TaskOffset >= 0 || this.Session.CanAuthor(MarkdownFeatures.TaskLists));
    }

    private void AddStyleItem(IList<MenuFlyoutItemBase> items, CanvasParagraph part, BlockStyle style, bool previewHeading = false)
    {
        var item = new ToggleMenuFlyoutItem
        {
            Text = style.Label, IsChecked = style.IsActive(part), IsEnabled = this.CanApplyStyle(style, part)
        };
        if (previewHeading && style.Heading > 0)
        {
            item.FontSize = Math.Max(14, 22 - style.Heading * 2);
            item.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        }

        AutomationProperties.SetAutomationId(item, style.Id);
        this.SetShortcutText(item, style.Command);
        item.RegisterPropertyChangedCallback(ToggleMenuFlyoutItem.IsCheckedProperty, (_, _) => this.ApplyParagraphStyle(style));
        items.Add(item);
    }

    private void AddParagraphStyles(IList<MenuFlyoutItemBase> items, bool includeLists = true, bool includeAlertTypes = true)
    {
        var part = this.Session.Document.PartAt(this.Session.Selection.Active);
        var alertPicker = includeAlertTypes
                          && !this.IsReadOnly
                          && part.Alert is not null
                          && (part.Kind == CanvasParagraphKind.Alert || !CanStyle(part));
        if (alertPicker)
        {
            this.AddAlertChoices(items, part);
            if (!CanStyle(part))
            {
                return;
            }

            items.Add(new MenuFlyoutSeparator());
            var other = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("OtherBlockStyles") };
            AutomationProperties.SetAutomationId(other, "OtherBlockStyles");
            items.Add(other);
            items = other.Items;
        }

        foreach (var style in BlockStyle.Paragraphs)
        {
            this.AddStyleItem(items, part, style, previewHeading: !includeLists);
        }

        if (includeLists || !alertPicker)
        {
            items.Add(new MenuFlyoutSeparator());
        }

        if (includeLists)
        {
            this.AddListStyles(items, part);
        }

        if (!alertPicker)
        {
            this.AddStyleItem(items, part, BlockStyle.Quote);
        }

        if (includeAlertTypes && !alertPicker)
        {
            this.AddAlertTypeMenu(items, part);
        }

        if (!this.IsReadOnly && this.Session.CanAlignBlock())
        {
            var alignment = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("BlockAlignment") };
            var current = MarkdownBlockFormat.ToTextAlignment(this.Session.Document.HtmlBlockAt(this.Session.Selection)?.Alignment);
            AddAlignment("DefaultAlignment", null);
            AddAlignment("AlignLeft", TextAlignment.Left);
            AddAlignment("AlignCenter", TextAlignment.Center);
            AddAlignment("AlignRight", TextAlignment.Right);
            items.Add(alignment);

            void AddAlignment(string resource, TextAlignment? value)
            {
                var option = new ToggleMenuFlyoutItem { Text = WinUIResourceStrings.Get(resource), IsChecked = current == value };
                AutomationProperties.SetAutomationId(option, resource);
                option.Click += (_, _) => this.SetBlockAlignment(value);
                alignment.Items.Add(option);
            }
        }

        if (includeLists)
        {
            this.AddDefinitionStyles(items, part);
        }

        if (!this.IsReadOnly && this.Session.CanChangeQuoteDepth(part, false))
        {
            items.Add(new MenuFlyoutSeparator());
            AddQuoteLevel(false);
            AddQuoteLevel(true);
        }

        void AddQuoteLevel(bool decrease)
        {
            var key = decrease ? "DecreaseQuoteLevel" : "IncreaseQuoteLevel";
            var action = new MenuFlyoutItem
            {
                Text = WinUIResourceStrings.Get(key), IsEnabled = this.Session.CanChangeQuoteDepth(part, decrease)
            };
            AutomationProperties.SetAutomationId(action, key);
            this.SetShortcutText(action, decrease ? MarkdownEditorCommand.DecreaseQuoteLevel : MarkdownEditorCommand.IncreaseQuoteLevel);
            action.Click += (_, _) =>
            {
                if (!this.IsReadOnly)
                {
                    this.Session.ChangeQuoteDepth(decrease);
                    this.FocusDocument();
                }
            };
            items.Add(action);
        }
    }

    /// <summary>Aligns the current block to the left, center or right. Null clears its explicit HTML alignment.</summary>
    /// <param name="alignment">Left, center or right alignment, or null to remove explicit alignment.</param>
    /// <returns>True if the Markdown source changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested alignment cannot be expressed with an HTML align attribute.</exception>
    public bool SetBlockAlignment(TextAlignment? alignment)
    {
        var value = alignment switch
        {
            null => null,
            TextAlignment.Left => "left",
            TextAlignment.Center => "center",
            TextAlignment.Right => "right",
            _ => throw new ArgumentOutOfRangeException(nameof(alignment)),
        };
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.AlignBlock(value))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    private void AddDefinitionStyles(IList<MenuFlyoutItemBase> items, CanvasParagraph part)
    {
        items.Add(new MenuFlyoutSeparator());
        var definition = new MenuFlyoutItem
        {
            Text = WinUIResourceStrings.Get("DefinitionList"),
            IsEnabled = !this.IsReadOnly
                        && part.Definition is null
                        && (this.Session.CanAuthor(MarkdownFeatures.DefinitionLists) || this.Session.CanAuthor(MarkdownFeatures.Html))
        };
        AutomationProperties.SetAutomationId(definition, "DefinitionList");
        definition.Click += (_, _) => this.InsertDefinitionList();
        items.Add(definition);
        if (part.Definition is not null)
        {
            AddField("AddDefinitionTerm", true);
            AddField("AddDefinitionDescription", false);
        }

        void AddField(string id, bool term)
        {
            var item = new MenuFlyoutItem { Text = WinUIResourceStrings.Get(id), IsEnabled = !this.IsReadOnly };
            AutomationProperties.SetAutomationId(item, id);
            item.Click += (_, _) =>
            {
                if (this.IsReadOnly)
                {
                    return;
                }

                this.FlushInput();
                if (this.Session.Document.PartAt(this.Session.Selection.Active).Definition is { } field)
                {
                    this.Session.AddDefinitionField(field, term);
                }

                this.FocusDocument();
            };
            items.Add(item);
        }
    }

    private static bool CanStyle(CanvasParagraph part)
    {
        return (!part.IsHtml || part.IsHtmlProse)
               && part.Table is null
               && (part.Kind is CanvasParagraphKind.Paragraph or CanvasParagraphKind.Heading or CanvasParagraphKind.List
                       or CanvasParagraphKind.Quote
                   || part.Kind == CanvasParagraphKind.Alert && part.Quote is { Parent: null } quote && quote.First == quote.Last);
    }

    // Toggles a style on every selected block: blocks without it get it first; once all have it, all return to body text.
    private bool ApplyParagraphStyle(BlockStyle style, bool toggle = true)
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        var targets = this.StyleTargets(style);
        if (targets.Count == 0)
        {
            return false;
        }

        // Lists and quotes always toggled; headings toggle only for shortcuts and menus, not SetHeadingLevel.
        var clear = style.Prefix.Length > 0 && (toggle || style.Heading == 0) && targets.All(style.IsActive);
        if (!clear && BlockStyle.Lists.Contains(style))
        {
            targets = this.ListLevels(targets, style);
        }

        var changing = clear ? targets : targets.Where(part => !style.IsActive(part)).ToList();
        // A style shortcut still handles its key when normal text is already active.
        if (changing.Count == 0)
        {
            return toggle;
        }

        if (!this.Session.SetParagraphStyles(changing.Select(part => part.Start).ToList(), clear ? "" : style.Prefix))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    // Switching a list type converts every item on the selected items' levels, as in word processors.
    private List<CanvasParagraph> ListLevels(List<CanvasParagraph> targets, BlockStyle style)
    {
        var lists = targets.Where(part => part.Item?.Parent is ListBlock && !style.IsActive(part)).Select(part => part.Item!.Parent)
            .ToHashSet();
        if (lists.Count == 0)
        {
            return targets;
        }

        var result = new List<CanvasParagraph>(targets);
        foreach (var part in this.Session.Document.Parts)
        {
            if (part is { Kind: CanvasParagraphKind.List, Marker.Length: > 0, Item.Parent: { } list }
                && lists.Contains(list)
                && !result.Contains(part)
                && this.CanApplyStyle(style, part))
            {
                result.Add(part);
            }
        }

        return result;
    }

    // Blocks touched by the selection that can take the style. A selection ending at a block start leaves that block out.
    private List<CanvasParagraph> StyleTargets(BlockStyle style)
    {
        var doc = this.Session.Document;
        var selection = this.Session.Selection;
        var first = doc.PartAt(selection.Start);
        var last = selection.Empty ? first : doc.PartAt(selection.End - 1);
        var listTarget = style.Id is "Paragraph" or "Numbered" or "Bullets" or "TaskList";
        var targets = new List<CanvasParagraph>();
        foreach (var candidate in doc.Parts.Skip(doc.Parts.IndexOf(first)).TakeWhile(p => p.Start <= last.Start))
        {
            var part = listTarget ? this.ListStyleTarget(candidate) : candidate;
            if (!targets.Contains(part) && this.CanApplyStyle(style, part))
            {
                targets.Add(part);
            }
        }

        return targets;
    }

    private sealed record BlockStyle(string Id, string Prefix, MarkdownEditorCommand Command, int Heading = 0)
    {
        internal static readonly BlockStyle[] Paragraphs =
        [
            new("Paragraph", "", MarkdownEditorCommand.NormalText),
            .. Enumerable.Range(1, 6).Select(level => new BlockStyle(
                "Heading" + level, new string('#', level) + " ", MarkdownEditorCommand.Heading1 + level - 1, level)),
        ];

        internal static readonly BlockStyle[] Lists =
        [
            new("Bullets", "- ", MarkdownEditorCommand.BulletedList),
            new("Numbered", "1. ", MarkdownEditorCommand.NumberedList),
            new("TaskList", "- [ ] ", MarkdownEditorCommand.TaskList),
        ];

        internal static readonly BlockStyle Quote = new("Quote", "> ", MarkdownEditorCommand.Quote);

        internal string Label => this.Heading == 0
            ? WinUIResourceStrings.Get(this.Id)
            : WinUIResourceStrings.FormatDefault("HeadingFormat", this.Heading);

        internal static BlockStyle? For(MarkdownEditorCommand command)
        {
            return Paragraphs.Concat(Lists).Append(Quote).FirstOrDefault(style => style.Command == command);
        }

        internal bool IsActive(CanvasParagraph part)
        {
            return this.Id switch
            {
                "Paragraph" => part.Kind == CanvasParagraphKind.Paragraph,
                "Bullets" => GetListStyle(part) == MarkdownListStyle.Unordered,
                "Numbered" => GetListStyle(part) == MarkdownListStyle.Ordered,
                "TaskList" => GetListStyle(part) == MarkdownListStyle.Task,
                "Quote" => part.Kind == CanvasParagraphKind.Quote,
                _ => part.Heading == this.Heading,
            };
        }
    }
}
