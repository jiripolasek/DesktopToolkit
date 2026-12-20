// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class AddressBarExample : Page
{
    private static readonly string[] Paths =
    [
        "Workspace",
        "Workspace/Projects",
        "Workspace/Projects/Desktop Toolkit",
        "Workspace/Projects/Desktop Toolkit/Controls",
        "Workspace/Projects/Desktop Toolkit/Controls/Navigation",
        "Workspace/Projects/Desktop Toolkit/Controls/Property Grid",
        "Workspace/Projects/Desktop Toolkit/Samples",
        "Workspace/Projects/Registry Editor",
        "Workspace/Projects/Registry Editor/Design",
        "Workspace/Archive",
        "Workspace/Archive/Release notes",
    ];

    public AddressBarExample()
    {
        this.InitializeComponent();
        this.AddressBox.SuggestionProvider = GetSuggestionsAsync;
        this.AddressTrail.ChildrenProvider = GetChildrenAsync;
        this.Navigate("Workspace/Projects/Desktop Toolkit/Controls/Navigation");
    }

    private static async Task<IReadOnlyList<OmniboxSuggestion>> GetSuggestionsAsync(OmniboxQuery query, CancellationToken cancellationToken)
    {
        await Task.Delay(150, cancellationToken);
        return Paths.Where(path => path.Contains(query.Text, StringComparison.OrdinalIgnoreCase)).Select(path =>
            new OmniboxSuggestion(LabelFor(path))
            {
                Text = path, Description = path, IconSource = CreateFolderIcon(), Value = path,
            }).ToArray();
    }

    private static async Task<IReadOnlyList<BreadcrumbItem>> GetChildrenAsync(BreadcrumbItem? parent, CancellationToken cancellationToken)
    {
        await Task.Delay(250, cancellationToken);
        var parentPath = (string?)parent?.Value;
        return Paths.Where(path => ParentOf(path) == parentPath).Select(CreateItem).ToArray();
    }

    private void AddressBox_QuerySubmitted(object? sender, OmniboxQuerySubmittedEventArgs args)
    {
        var path = Paths.FirstOrDefault(path => path.Equals(args.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        if (path is null)
        {
            this.Status.Text = $"Location not found: {args.Text}";
            args.Cancel = true;
            return;
        }

        args.UpdateText = false;
        this.Navigate(path);
    }

    private void AddressTrail_ItemInvoked(object? sender, BreadcrumbItemInvokedEventArgs args)
    {
        this.Navigate((string)args.Item.Value!);
    }

    private void Navigate(string path)
    {
        var segments = new Stack<BreadcrumbItem>();
        for (string? location = path; location is not null; location = ParentOf(location))
        {
            segments.Push(CreateItem(location));
        }

        this.AddressBox.Text = path;
        this.AddressTrail.ItemsSource = segments.ToArray();
        this.Status.Text = path;
    }

    private static BreadcrumbItem CreateItem(string path)
    {
        return new(LabelFor(path), path)
        {
            Description = path,
            IconSource = ParentOf(path) is null ? CreateFolderIcon() : null,
            HasChildren = Paths.Any(candidate => ParentOf(candidate) == path),
        };
    }

    private static FontIconSource CreateFolderIcon()
    {
        return new() { Glyph = "\uE8B7", FontSize = 14 };
    }

    private static string LabelFor(string path)
    {
        return path[(path.LastIndexOf('/') + 1)..];
    }

    private static string? ParentOf(string path)
    {
        return path.LastIndexOf('/') is var index && index >= 0 ? path[..index] : null;
    }
}
