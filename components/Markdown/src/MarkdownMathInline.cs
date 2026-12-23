// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MarkdownMathInline(string source, string expression, bool display, int delimiterLength) : LiteralInline(source)
{
    internal string Expression => expression;

    internal bool Display => display;

    internal int DelimiterLength => delimiterLength;
}
