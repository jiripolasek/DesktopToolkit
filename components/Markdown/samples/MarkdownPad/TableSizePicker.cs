// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

/// <summary>Grid of cells for picking a table shape with the pointer or arrow keys.</summary>
internal sealed partial class TableSizePicker : UserControl
{
    /// <summary>Raised with the chosen columns and rows (header included).</summary>
    public event EventHandler<(int Columns, int Rows)>? Picked;

    /// <summary>Raised when the user asks for the custom size dialog.</summary>
    public event EventHandler? CustomRequested;

    private const int Size = 8;
    private const double Cell = 18;
    private readonly Border[,] _cells = new Border[Size, Size];
    private readonly TextBlock _label = new() { Margin = new(2, 0, 0, 6) };
    private readonly Grid _grid = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), IsTabStop = false };
    private int _columns = 1;
    private int _rows = 1;

    public TableSizePicker()
    {
        this.IsTabStop = true;
        this.UseSystemFocusVisuals = true;
        AutomationProperties.SetName(this, "Table size");
        for (var i = 0; i < Size; i++)
        {
            this._grid.ColumnDefinitions.Add(new() { Width = new(Cell + 4) });
            this._grid.RowDefinitions.Add(new() { Height = new(Cell + 4) });
        }

        for (var row = 0; row < Size; row++)
        {
            for (var column = 0; column < Size; column++)
            {
                var cell = new Border { Width = Cell, Height = Cell, BorderThickness = new(1), CornerRadius = new(2) };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                var (c, r) = (column + 1, row + 1);
                cell.PointerEntered += (_, _) => this.Select(c, r);
                cell.Tapped += (_, args) =>
                {
                    args.Handled = true;
                    this.Commit();
                };
                this._cells[row, column] = cell;
                this._grid.Children.Add(cell);
            }
        }

        var more = new HyperlinkButton { Content = "Insert table...", Padding = new(2, 4, 2, 4), Margin = new(0, 6, 0, 0) };
        more.Click += (_, _) => this.CustomRequested?.Invoke(this, EventArgs.Empty);
        this.Content = new StackPanel { Children = { this._label, this._grid, more } };
        this.ActualThemeChanged += (_, _) => this.Paint();
        this.Select(1, 1);
    }

    /// <summary>Starts from a single cell and takes keyboard focus.</summary>
    public void Reset()
    {
        this.Select(1, 1);
        this.Focus(FocusState.Programmatic);
    }

    private void Select(int columns, int rows)
    {
        this._columns = Math.Clamp(columns, 1, Size);
        this._rows = Math.Clamp(rows, 1, Size);
        this._label.Text = $"{this._columns} x {this._rows} table";
        AutomationProperties.SetHelpText(this, this._label.Text);
        this.Paint();
    }

    private void Commit()
    {
        this.Picked?.Invoke(this, (this._columns, this._rows));
    }

    private void Paint()
    {
        var on = Resource("AccentFillColorDefaultBrush");
        var onBorder = Resource("AccentFillColorSecondaryBrush");
        // App-level theme brushes ignore the window theme, so neutral cells use explicit colors.
        var dark = this.ActualTheme == ElementTheme.Dark;
        var off = new SolidColorBrush(
            dark ? Windows.UI.Color.FromArgb(0x15, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));
        var offBorder = new SolidColorBrush(
            dark ? Windows.UI.Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : Windows.UI.Color.FromArgb(0x38, 0, 0, 0));
        for (var row = 0; row < Size; row++)
        {
            for (var column = 0; column < Size; column++)
            {
                var active = column < this._columns && row < this._rows;
                this._cells[row, column].Background = active ? on : off;
                this._cells[row, column].BorderBrush = active ? onBorder : offBorder;
            }
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
    private static Brush? Resource(string key)
    {
        return Application.Current.Resources.TryGetValue(key, out var value) && value is Brush brush ? brush : null;
    }

    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Left: this.Select(this._columns - 1, this._rows); break;
            case VirtualKey.Right: this.Select(this._columns + 1, this._rows); break;
            case VirtualKey.Up: this.Select(this._columns, this._rows - 1); break;
            case VirtualKey.Down: this.Select(this._columns, this._rows + 1); break;
            case VirtualKey.Enter or VirtualKey.Space: this.Commit(); break;
            default:
                base.OnKeyDown(e);
                return;
        }

        e.Handled = true;
    }
}
