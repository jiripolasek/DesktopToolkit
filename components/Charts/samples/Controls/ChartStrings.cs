// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Controls;

public static class ChartStrings
{
    public static string Get(string key)
    {
        return ChartStylingGuide.Strings.Get(key);
    }

    internal static string Format(string key, string value)
    {
        return ChartStylingGuide.Strings.Format(key, value);
    }
}
