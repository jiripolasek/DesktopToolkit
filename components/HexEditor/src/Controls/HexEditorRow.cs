// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.Controls;

internal readonly record struct HexEditorRow(int Digits, int BytesPerRow = HexEditorRow.DefaultBytesPerRow)
{
    public const int DefaultBytesPerRow = 16;
    public const int MaxBytesPerRow = 256;

    public int HexStart => this.Digits + 3;

    private int FixedCharacters => this.HexStart + 2;

    public int AsciiStart => this.FixedCharacters + (3 * this.BytesPerRow);

    public int CharacterCount => this.AsciiStart + this.BytesPerRow;

    public int FitBytesPerRow(double availableWidth, double cellWidth, HexEditorBytesPerRowMode mode)
    {
        // Dividing by the measured cell width can put an exact fit one double below a whole character.
        var characters = Math.BitIncrement(availableWidth / cellWidth);
        var capacity = (int)Math.Clamp((characters - this.FixedCharacters) / 4, 1, MaxBytesPerRow);
        return mode switch
        {
            HexEditorBytesPerRowMode.PowerOfTwo => 1 << BitOperations.Log2((uint)capacity),
            HexEditorBytesPerRowMode.MultipleOfEight => Math.Max(8, capacity - capacity % 8),
            _ => capacity
        };
    }

    public long RowIndex(long offset)
    {
        return offset / this.BytesPerRow;
    }

    public int Column(long offset)
    {
        return (int)(offset % this.BytesPerRow);
    }

    public long RowOffset(long index)
    {
        return index * this.BytesPerRow;
    }

    public static char Printable(byte value)
    {
        return value is >= 0x20 and <= 0x7E ? (char)value : '.';
    }

    public string Format(ReadOnlySpan<byte> bytes, long offset)
    {
        var hex = this.HexStart;
        var ascii = this.AsciiStart;
        Span<char> line = stackalloc char[ascii + bytes.Length];
        line.Fill(' ');
        offset.TryFormat(line, out _, this.Digits == 8 ? "X8" : "X16", CultureInfo.InvariantCulture);
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i].TryFormat(line.Slice(hex + (i * 3), 2), out _, "X2", CultureInfo.InvariantCulture);
            line[ascii + i] = Printable(bytes[i]);
        }

        return new string(line);
    }

    public bool TryGetColumn(int character, out int column, out bool ascii)
    {
        var start = this.HexStart;
        ascii = character >= this.AsciiStart;
        column = ascii ? character - this.AsciiStart : (character - start) / 3;
        return character >= start && (ascii || character < start + (3 * this.BytesPerRow) - 1) && column < this.BytesPerRow;
    }
}
