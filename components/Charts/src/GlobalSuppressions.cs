// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;

[assembly:
    SuppressMessage(
        "ApiDesign", "RS0041", Scope = "type",
        Target = "~T:JPSoftworks.DesktopToolkit.Charts.JPSoftworks_DesktopToolkit_Controls_Charts_XamlTypeInfo.XamlMetaDataProvider",
        Justification = "The WinUI XAML compiler generates the metadata provider without nullable annotations.")]
[assembly:
    SuppressMessage(
        "ApiDesign", "RS0027", Scope = "type", Target = "~T:JPSoftworks.DesktopToolkit.Charts.HeatmapChartData",
        Justification = "Keep the shipped constructors with optional labels. The keyed overload requires all five arguments.")]
[assembly:
    SuppressMessage(
        "ApiDesign", "RS0027", Scope = "type", Target = "~T:JPSoftworks.DesktopToolkit.Charts.RadialGaugeBand",
        Justification = "Preserve the shipped optional label. The overload with metadata requires all five arguments.")]
