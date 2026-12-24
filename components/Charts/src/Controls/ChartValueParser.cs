// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;

namespace JPSoftworks.DesktopToolkit.Charts;

internal static class ChartValueParser
{
    private static readonly string[] Formats =
    [
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
    ];

    internal static T? EnumName<T>(string text)
        where T : struct, Enum
    {
        // TryParse also accepts numbers and comma-separated names.
        return Enum.TryParse<T>(text, ignoreCase: true, out var value)
               && text.Equals(Enum.GetName(value), StringComparison.OrdinalIgnoreCase)
            ? value
            : null;
    }

    internal static (double Minimum, double Maximum)? NumericBounds(string lower, string upper)
    {
        return double.TryParse(lower, NumberStyles.Float, CultureInfo.InvariantCulture, out var minimum)
               && double.TryParse(upper, NumberStyles.Float, CultureInfo.InvariantCulture, out var maximum)
               && double.IsFinite(minimum)
               && double.IsFinite(maximum)
               && minimum < maximum
            ? (minimum, maximum)
            : null;
    }

    internal static DateTimeOffset? OptionalTimestamp(string? text)
    {
        return text is null ? null : ParseTimestamp(text);
    }

    internal static DateTimeOffset ParseTimestamp(string timestamp)
    {
        ArgumentNullException.ThrowIfNull(timestamp);
        return TryParseTimestamp(timestamp, out var value)
            ? value
            : throw new FormatException("Supply an ISO 8601 date and time ending in Z or an explicit offset such as +01:00.");
    }

    internal static bool TryParseTimestamp(string timestamp, out DateTimeOffset value)
    {
        const string utcOffset = "+00:00";
        var text = timestamp.EndsWith('Z') ? timestamp[..^1] + utcOffset : timestamp;
        var offsetStart = text.Length - utcOffset.Length;
        // TryParseExact also accepts compact offsets and an empty fractional part.
        value = default;
        return offsetStart > 0
               && text[offsetStart] is '+' or '-'
               && text[offsetStart + 3] == ':'
               && text[offsetStart - 1] != '.'
               && DateTimeOffset.TryParseExact(text, Formats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out value);
    }
}
