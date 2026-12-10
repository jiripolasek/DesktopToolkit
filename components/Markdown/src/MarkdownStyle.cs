// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls;

[Flags]
internal enum MarkdownStyle
{
    Plain = 0,
    Bold = 1,
    Italic = 2,
    Code = 4,
    LiteralSource = 8,
    Strike = 16,
    LinkLabel = 64,
    Layout = 128,
    Superscript = 2048,
    Subscript = 4096,
    Underline = 8192,
}
