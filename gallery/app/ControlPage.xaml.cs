// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Gallery.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace JPSoftworks.DesktopToolkit.Gallery;

public sealed partial class ControlPage : Page
{
    internal GalleryComponent Component { get; private set; } = null!;

    public ControlPage()
    {
        this.InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        this.Component = GalleryCatalog.Components.Single(component => component.Id == (string)args.Parameter);
        this.PageHeader.Title = this.Component.Title;
        this.PageHeader.IsExperimental = this.Component.IsExperimental;
        this.PageHeader.Description = this.Component.Description;
        this.PageHeader.Glyph = this.Component.Glyph;
        this.PageHeader.ApiNamespace = this.Component.ApiNamespace;
        this.PageHeader.ApiNotes = this.Component.ApiNotes;
        this.PageHeader.SetLinks(this.Component.Links);
        this.ExamplePicker.ItemsSource = null;
        this.ExamplePicker.Visibility = this.Component.UseExamplePicker ? Visibility.Visible : Visibility.Collapsed;
        if (this.Component.UseExamplePicker)
        {
            this.ExamplePicker.ItemsSource = this.Component.Examples.Select(example => example.Title).ToArray();
            this.ExamplePicker.SelectedIndex = 0;
            return;
        }

        foreach (var example in this.Component.Examples)
        {
            this.AddExample(example);
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs args)
    {
        base.OnNavigatedFrom(args);
        this.ClearExamples();
    }

    private void OnExampleSelected(object sender, SelectionChangedEventArgs args)
    {
        if (this.ExamplePicker.SelectedIndex < 0)
        {
            return;
        }

        this.ClearExamples();
        this.AddExample(this.Component.Examples[this.ExamplePicker.SelectedIndex]);
    }

    private void ClearExamples()
    {
        foreach (var element in this.ExampleList.Children)
        {
            if (element is ExampleCard { Example: IDisposable previous })
            {
                previous.Dispose();
            }
        }

        this.ExampleList.Children.Clear();
    }

    private void AddExample(GalleryExample example)
    {
        var preview = example.CreatePreview();
        var card = new ExampleCard
        {
            Header = example.Title,
            Description = example.Description,
            Example = preview,
            SampleControls = example.TakeSampleControls?.Invoke(preview),
        };
        card.UseEmbeddedSource(preview.GetType());
        this.ExampleList.Children.Add(card);
    }
}
