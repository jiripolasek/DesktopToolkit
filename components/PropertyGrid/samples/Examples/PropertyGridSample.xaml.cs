// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using JPSoftworks.DesktopToolkit.Controls.Samples.ViewModels;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class PropertyGridSample : Page, INotifyPropertyChanged, IDisposable
{
    private readonly PropertyGridSampleViewModel _firstCard = new();
    private readonly Stack<PropertyEditEventArgs> _history = new();
    private readonly CardLayoutDescriptor _layoutDescriptor = new();
    private bool _ready;
    private bool _undoing;

    public PropertyGridSampleViewModel SecondCard { get; } = new()
    {
        Title = "Review the release",
        Identifier = "review-card",
        HomePosition = new(8, 2, 4),
        Author = new("Sam Rivera", new("sam@example.com")),
        ApprovalRequired = false,
        Budget = 25.50m,
        Copies = 2,
        Channels = PublishingChannels.Print
    };

    public PropertyGridSampleViewModel ViewModel { get; private set; }

    public PropertyGridSample()
    {
        this.ViewModel = this._firstCard;
        this.InitializeComponent();
        this._ready = true;
    }

    public void Dispose()
    {
        this._ready = false;
        this.Bindings.StopTracking();
        this.Inspector.SelectedObjects = null;
        this.Inspector.SelectedObject = null;
        this._history.Clear();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.ExampleSettings);
        return this.ExampleSettings;
    }

    public static string FormatPercent(double value)
    {
        return $"{value:0}%";
    }

    public static Visibility Show(bool value)
    {
        return value ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSourceChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!this._ready)
        {
            return;
        }

        var both = this.CardPicker.SelectedIndex == 2;
        var layout = this.ViewPicker.SelectedIndex == 1;
        this.ViewModel = this.CardPicker.SelectedIndex == 1 ? this.SecondCard : this._firstCard;
        this.SecondPreview.Visibility = Show(both);
        if (ReferenceEquals(sender, this.ViewPicker))
        {
            if (layout)
            {
                this.Inspector.ObjectDescriptors.Add(this._layoutDescriptor);
            }
            else
            {
                this.Inspector.ObjectDescriptors.Remove(this._layoutDescriptor);
            }
        }

        this.Inspector.SelectedObjects = both ? new[] { this._firstCard, this.SecondCard } : null;
        this.PropertyChanged?.Invoke(this, new(nameof(this.ViewModel)));
    }

    private void OnEditCompleted(object sender, PropertyEditEventArgs edit)
    {
        if (this._undoing)
        {
            return;
        }

        this._history.Push(edit);
        this.Undo.IsEnabled = true;
    }

    private void OnUndo(object sender, RoutedEventArgs args)
    {
        if (!this._history.TryPeek(out var edit))
        {
            return;
        }

        this._undoing = true;
        try
        {
            if (edit.TryUndo())
            {
                this._history.Pop();
            }
        }
        finally
        {
            this._undoing = false;
            this.Undo.IsEnabled = this._history.Count > 0;
        }
    }

    private void OnGroupingChanged(object sender, RoutedEventArgs args)
    {
        this.Inspector.IsGrouped = ((CheckBox)sender).IsChecked == true;
    }

    private void OnReadOnlyChanged(object sender, RoutedEventArgs args)
    {
        this.Inspector.IsReadOnly = ((CheckBox)sender).IsChecked == true;
    }

    private void OnCompact(object sender, RoutedEventArgs args)
    {
        this.Inspector.IsCompact = ((ToggleMenuFlyoutItem)sender).IsChecked;
    }

    private void OnCommitMode(object sender, RoutedEventArgs args)
    {
        this.Inspector.TextCommitMode = ((ToggleMenuFlyoutItem)sender).IsChecked
            ? PropertyTextCommitMode.OnEnterOrLostFocus
            : PropertyTextCommitMode.Immediate;
    }

    private async void OnViewCode(object sender, RoutedEventArgs args)
    {
        var language = new ComboBox { ItemsSource = new[] { "C#", "XAML" }, SelectedIndex = 0 };
        var code = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
            MaxHeight = 420,
            MinWidth = 280
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(code, "PropertySampleSourceText");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(code, "Sample source");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(language, "Source language");
        ScrollViewer.SetVerticalScrollBarVisibility(code, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(code, ScrollBarVisibility.Auto);

        void ReadSource()
        {
            var name = language.SelectedIndex == 0 ? "Gallery.PropertyGridModel.cs" : "ExampleSource.PropertyGridSample.xaml";
            using var stream = typeof(PropertyGridSample).Assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            code.Text = reader.ReadToEnd();
        }

        ReadSource();
        language.SelectionChanged += (_, _) => ReadSource();
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(language);
        panel.Children.Add(code);
        await new ContentDialog
        {
            XamlRoot = this.XamlRoot,
            Title = "PropertyGrid sample source",
            Content = panel,
            CloseButtonText = "Close"
        }.ShowAsync();
    }
}
