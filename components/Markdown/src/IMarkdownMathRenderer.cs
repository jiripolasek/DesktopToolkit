// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Typesets LaTeX for the Markdown editor and viewer on the UI thread.</summary>
/// <remarks>
/// The host owns the renderer. A document retains the renderer that was configured when it was parsed.
/// Return null for unsupported expressions so the controls can display the original source.
/// </remarks>
public interface IMarkdownMathRenderer
{
    /// <summary>Creates a fresh outline relative to its top left, or null to display the original source.</summary>
    /// <param name="device">Borrowed Win2D device. The renderer must leave it open.</param>
    /// <param name="expression">LaTeX without Markdown delimiters.</param>
    /// <param name="options">The surrounding text size and math style.</param>
    /// <returns>A fresh result owned and disposed by the control, or null.</returns>
    MarkdownMathGeometry? CreateGeometry(CanvasDevice device, string expression, MarkdownMathRenderOptions options);

    /// <summary>Creates a fresh preview for a math fence or multiline dollar block, or null to keep the source.</summary>
    /// <param name="context">The block, its literal content, and the target surface.</param>
    /// <returns>A new unattached element, or null. A fence can implement <see cref="IMarkdownCodePreview"/> for live updates.</returns>
    FrameworkElement? CreatePreview(MarkdownBlockContext context);
}
