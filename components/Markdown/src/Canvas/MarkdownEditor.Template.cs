// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly Grid EditorFrame = new();
    private readonly Grid DocumentSurface = new();
    private readonly Grid FindHost = new();
    private Border SelectionDragBadge = null!;
    private FontIcon DragGlyph = null!;
    private TextBlock DragLabel = null!;
    private TranslateTransform DragBadgeOffset = null!;
    private ContentPresenter? _documentPresenter;
    private ContentPresenter? _overlayPresenter;

    [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(FontIcon))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TranslateTransform))]
    private void InitializeSurface()
    {
        this.Resources.MergedDictionaries.Add(
            new ResourceDictionary
            {
                Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Markdown/Themes/MarkdownEditorResources.xaml"),
            });
        var template = (DataTemplate)this.Resources["MarkdownSelectionDragBadgeTemplate"];
        this.SelectionDragBadge = (Border)template.LoadContent();
        this.SelectionDragBadge.Name = "SelectionDragBadge";
        this.DragGlyph = (FontIcon)this.SelectionDragBadge.FindName("PART_DragGlyph");
        this.DragLabel = (TextBlock)this.SelectionDragBadge.FindName("PART_DragLabel");
        this.DragBadgeOffset = (TranslateTransform)this.SelectionDragBadge.RenderTransform;
        this.DocumentSurface.Children.Add(this.SelectionDragBadge);
        this.EditorFrame.Children.Add(this.DocumentSurface);
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Border))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentPresenter))]
    protected override void OnApplyTemplate()
    {
        var focus = this._input.FocusState;
        if (this._documentPresenter is not null)
        {
            this._documentPresenter.Content = null;
        }

        if (this._overlayPresenter is not null)
        {
            this._overlayPresenter.Content = null;
        }
        else
        {
            this.EditorFrame.Children.Remove(this.FindHost);
        }

        base.OnApplyTemplate();
        this.SetFieldChrome(!this.IsViewerSurface && this.GetTemplateChild("PART_FieldChrome") is Border);
        this._documentPresenter = this.GetTemplateChild("PART_DocumentPresenter") as ContentPresenter;
        this._overlayPresenter = this.GetTemplateChild("PART_OverlayPresenter") as ContentPresenter;
        if (this._documentPresenter is not null)
        {
            this._documentPresenter.Content = this.EditorFrame;
        }

        if (this._overlayPresenter is not null)
        {
            this._overlayPresenter.Content = this.FindHost;
        }
        else
        {
            this.EditorFrame.Children.Add(this.FindHost);
        }

        if (this.IsLoaded)
        {
            if (this._documentPresenter is null)
            {
                this.CloseCanvas();
            }
            else
            {
                this.OpenCanvas();
                if (focus != FocusState.Unfocused)
                {
                    this._input.Focus(focus);
                }
            }
        }

        this.UpdateDocumentFocus();
    }
}
