// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.UI.Text;

namespace JPSoftworks.DesktopToolkit.Controls;

public partial class HexEditor
{
    private static readonly DependencyProperty RowContentProperty = DependencyProperty.RegisterAttached(
        "RowContent", typeof(object), typeof(HexEditor), new PropertyMetadata(null));

    private static ByteRowContent GetRowContent(RichTextBlock row) => (ByteRowContent)row.GetValue(RowContentProperty);

    [WinRT.DynamicWindowsRuntimeCast(typeof(Paragraph))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Run))]
    private static ByteRowContent CreateRowContent(RichTextBlock row)
    {
        var paragraph = (Paragraph)row.Blocks[0];
        return new ByteRowContent(paragraph, (Run)row.FindName("PART_ByteText"));
    }

    internal static string RowText(RichTextBlock row) => GetRowContent(row).Text;

    internal static TextPointer? RowTextPosition(RichTextBlock row, int offset, LogicalDirection direction) =>
        GetRowContent(row).GetPosition(offset, direction);

    private sealed class ByteRowContent(Paragraph paragraph, Run prefix)
    {
        private Run[]? _runs;
        private string? _formatted;
        private int _hex = -1;
        private int _ascii = -1;
        private FontStyle _style;
        private ushort _weight;
        private FontStyle _rowStyle = FontStyle.Normal;
        private ushort _rowWeight = FontWeights.Normal.Weight;

        private string _text = string.Empty;

        public string Text
        {
            get => _text;
            set
            {
                _text = value;
                if (_hex < 0)
                {
                    prefix.Text = value;
                }
            }
        }

        public void ApplyRowStyle(RichTextBlock row, FontStyle style, FontWeight weight)
        {
            if (_rowStyle != style)
            {
                _rowStyle = style;
                if (style == FontStyle.Normal)
                {
                    row.ClearValue(RichTextBlock.FontStyleProperty);
                }
                else
                {
                    row.FontStyle = style;
                }
            }

            if (_rowWeight != weight.Weight)
            {
                _rowWeight = weight.Weight;
                if (weight.Weight == FontWeights.Normal.Weight)
                {
                    row.ClearValue(RichTextBlock.FontWeightProperty);
                }
                else
                {
                    row.FontWeight = weight;
                }
            }
        }

        public void ApplyColumnStyle(int hex, int ascii, FontStyle style, FontWeight weight)
        {
            if (style == FontStyle.Normal && weight.Weight == FontWeights.Normal.Weight)
            {
                hex = -1;
            }

            if (hex < 0)
            {
                if (_hex >= 0)
                {
                    while (paragraph.Inlines.Count > 1)
                    {
                        paragraph.Inlines.RemoveAt(paragraph.Inlines.Count - 1);
                    }
                }

                _hex = -1;
                if (prefix.Text != this.Text)
                {
                    prefix.Text = this.Text;
                }
                return;
            }

            if (_formatted == this.Text && _hex == hex && _ascii == ascii && _style == style && _weight == weight.Weight)
            {
                return;
            }

            var runs = _runs ??= [prefix, new Run(), new Run(), new Run(), new Run()];
            if (_hex < 0)
            {
                for (var index = 1; index < runs.Length; index++)
                {
                    paragraph.Inlines.Add(runs[index]);
                }
            }

            _formatted = this.Text;
            _hex = hex;
            _ascii = ascii;
            _style = style;
            _weight = weight.Weight;
            prefix.Text = this.Text[..hex];
            runs[1].Text = this.Text.Substring(hex, 2);
            runs[2].Text = this.Text[(hex + 2)..ascii];
            runs[3].Text = this.Text.Substring(ascii, 1);
            runs[4].Text = this.Text[(ascii + 1)..];
            ApplyFont(runs[1], style, weight);
            ApplyFont(runs[3], style, weight);
        }

        public TextPointer? GetPosition(int offset, LogicalDirection direction)
        {
            if (_hex < 0 || _runs is null)
            {
                return prefix.ContentStart.GetPositionAtOffset(offset, direction);
            }

            // Byte offsets count characters, including when a style splits the text into runs.
            foreach (var run in _runs)
            {
                var length = run.Text.Length;
                if (length > 0 && (offset < length || (offset == length && direction == LogicalDirection.Backward)))
                {
                    return run.ContentStart.GetPositionAtOffset(offset, direction);
                }

                offset -= length;
            }

            return null;
        }

        private static void ApplyFont(Run run, FontStyle style, FontWeight weight)
        {
            if (style == FontStyle.Normal)
            {
                run.ClearValue(TextElement.FontStyleProperty);
            }
            else
            {
                run.FontStyle = style;
            }

            if (weight.Weight == FontWeights.Normal.Weight)
            {
                run.ClearValue(TextElement.FontWeightProperty);
            }
            else
            {
                run.FontWeight = weight;
            }
        }
    }
}
