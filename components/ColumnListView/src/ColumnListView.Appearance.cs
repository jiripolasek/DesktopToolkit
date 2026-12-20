// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class ColumnListView
{
    /// <summary>Identifies the <see cref="ColumnHeaderStyle" /> dependency property.</summary>
    public static readonly DependencyProperty ColumnHeaderStyleProperty = RegisterStyle(nameof(ColumnHeaderStyle));

    /// <summary>Identifies the <see cref="ItemContainerStyle" /> dependency property.</summary>
    public static readonly DependencyProperty ItemContainerStyleProperty = RegisterStyle(nameof(ItemContainerStyle));

    /// <summary>Identifies the <see cref="CellTextStyle" /> dependency property.</summary>
    public static readonly DependencyProperty CellTextStyleProperty = RegisterStyle(nameof(CellTextStyle));

    /// <summary>Identifies the <see cref="InlineEditorStyle" /> dependency property.</summary>
    public static readonly DependencyProperty InlineEditorStyleProperty = RegisterStyle(nameof(InlineEditorStyle));

    /// <summary>Gets or sets the button style for column headers. Null uses the default.</summary>
    public Style? ColumnHeaderStyle
    {
        get => this.GetStyle(ColumnHeaderStyleProperty);
        set => this.SetValue(ColumnHeaderStyleProperty, value);
    }

    /// <summary>Gets or sets the style of the list's row containers. Null uses the default.</summary>
    public Style? ItemContainerStyle
    {
        get => this.GetStyle(ItemContainerStyleProperty);
        set => this.SetValue(ItemContainerStyleProperty, value);
    }

    /// <summary>Gets or sets the text block style for cells that use a text delegate. Null uses the default.</summary>
    public Style? CellTextStyle
    {
        get => this.GetStyle(CellTextStyleProperty);
        set => this.SetValue(CellTextStyleProperty, value);
    }

    /// <summary>Gets or sets the text box style for inline editing. Null uses the default.</summary>
    public Style? InlineEditorStyle
    {
        get => this.GetStyle(InlineEditorStyleProperty);
        set => this.SetValue(InlineEditorStyleProperty, value);
    }

    internal Style EffectiveCellTextStyle => this.CellTextStyle ?? this.GetDefaultStyle("ColumnListViewCellTextStyle");

    internal Style EffectiveInlineEditorStyle => this.InlineEditorStyle ?? this.GetDefaultStyle("ColumnListViewInlineEditorStyle");

    private Style EffectiveColumnHeaderStyle => this.ColumnHeaderStyle ?? this.GetDefaultStyle("ColumnListViewColumnHeaderStyle");

    private static DependencyProperty RegisterStyle(string name)
    {
        return DependencyProperty.Register(
            name, typeof(Style), typeof(ColumnListView),
            new PropertyMetadata(null, static (owner, _) => ((ColumnListView)owner).UpdateStyles()));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private Style? GetStyle(DependencyProperty property)
    {
        return (Style?)this.GetValue(property);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private Style GetDefaultStyle(string key)
    {
        return (Style)this.Resources[key];
    }

    private void UpdateStyles()
    {
        this.Items.ItemContainerStyle = this.ItemContainerStyle ?? this.GetDefaultStyle("ColumnListViewItemContainerStyle");
        this.Header.UpdateButtonStyle(this.EffectiveColumnHeaderStyle);
        foreach (var row in this._rows)
        {
            row.UpdateStyles();
        }

        this.QueueChromeMeasure();
    }

    private void UpdateLocalizedStrings()
    {
        WinUIResourceStrings.SetDefaultAutomationName(this.SelectAllBox, WinUIResourceStrings.Get("ColumnListSelectAll"));
        ToolTipService.SetToolTip(this.SelectAllBox, WinUIResourceStrings.Get("ColumnListSelectAllHelp"));
        this.UpdateSort();
        this.RefreshColumnLabels();
        foreach (var row in this._rows)
        {
            row.UpdateAutomationName();
        }

        this.CompactAutomationNameChanged?.Invoke();
    }

    private void RefreshColumnLabels()
    {
        this.Header.RefreshLabels();
        this._edit?.Row.UpdateEditorName();
    }

    private void ObserveColumnLabels(bool observe)
    {
        foreach (var column in this._declared)
        {
            column.LabelChanged -= this.RefreshColumnLabels;
            if (observe)
            {
                column.LabelChanged += this.RefreshColumnLabels;
            }
        }
    }
}
