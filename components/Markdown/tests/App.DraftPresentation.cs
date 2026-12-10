// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task StagedResourcePresentation()
    {
        const string address = "app-attachment:private-image-42";
        var owner = Guid.NewGuid();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
        var lookups = new List<MarkdownImageRequest>();
        string? displayName = "Field notes \u2014 2026.png";
        var configuration = new MarkdownConfiguration
        {
            ResourceTransfer = new MarkdownResourceTransfer(new[] { "app-attachment:" }, (id, url) => id == owner && url == address)
            {
                GetImageDisplayName = request =>
                {
                    lookups.Add(request);
                    return displayName == "throw" ? throw new IOException("Private lookup failed.") : displayName;
                },
            },
            OpenImageAsync
                = (request, _) => Task.FromResult<Stream?>(
                    request.Address == address && request.ResourceOwnerId == owner ? new MemoryStream(bytes) : null),
            HandleLink = _ => true,
        };
        var editor = new MarkdownEditor { Configuration = configuration, ResourceOwnerId = owner };
        this._window.Content = editor;
        const string original = "![Photo](" + address + ")";
        editor.LoadSource(original);
        await WaitFor(() => editor.Layout is not null, () => "Private image editor did not load.");
        editor.Session.Select(0, 1);
        await EditResourceDialog(
            editor, editor.EditImageAsync, dialog =>
            {
                Masked(dialog);
                Check(
                    ImageName(dialog) is { } caption
                    && caption.Text == displayName
                    && AutomationProperties.GetName(caption) == displayName
                    && FindField(dialog, "AltText").Text == "Photo"
                    && FindField(dialog, "OptionalTitle").Text == "", "The host name was missing or became editable metadata.");
                FindField(dialog, "AltText").Text = "Garden";
                FindField(dialog, "ImageWidth").Text = "50%";
            }, preview: true);
        Check(
            lookups is [{ ResourceOwnerId: var requestedOwner, Address: address, Image.Label: "Photo" }]
            && requestedOwner == owner
            && !editor.Text.Contains(displayName), "The display name escaped the dialog or lost its owner.");
        Check(
            editor.Text.Contains("Garden")
            && editor.Text.Contains("50%")
            && editor.Document.Resources.Destinations.Single().Address == address, "Editing image properties detached the staged image.");
        editor.Undo();
        Check(editor.Text == original, "Image properties did not undo in one step.");

        editor.Session.Select(0, 1);
        await EditResourceDialog(
            editor, editor.EditImageAsync, dialog =>
            {
                Masked(dialog);
                var field = FindField(dialog, "Address");
                field.Text = "folder/image.png";
            });
        Check(editor.Text == "![Photo](folder/image.png)", "A public replacement could not detach the image.");
        editor.Session.Select(0, 1);
        await EditResourceDialog(
            editor, editor.EditImageAsync,
            dialog => Check(FindField(dialog, "Address").Text == "folder/image.png", "A public path was hidden."));

        editor.LoadSource("[Read](" + address + ")");
        editor.Session.Select(1, 1);
        await EditResourceDialog(
            editor, editor.EditLinkAsync, dialog =>
            {
                Masked(dialog);
                FindField(dialog, "LinkText").Text = "Download";
            });
        Check(editor.Text == "[Download](" + address + ")" && lookups.Count == 2, "A link or public path requested a private image name.");
        var policy = configuration.ResourceTransfer!;
        Check(
            policy.ImageDisplayName(lookups[0] with { ResourceOwnerId = Guid.NewGuid() }, editor.Recovery) is null && lookups.Count == 2,
            "A foreign owner reached the display callback.");
        foreach (var rejected in new[] { null, " ", "bad\nname", "see " + address, "throw" })
        {
            displayName = rejected;
            Check(policy.ImageDisplayName(lookups[0], editor.Recovery) is null, "An invalid name was displayed.");
        }

        editor.LoadSource(original);
        editor.Session.Select(0, 1);
        await EditResourceDialog(
            editor, editor.EditImageAsync, dialog =>
            {
                Masked(dialog);
                Check(ImageName(dialog) is null, "A failed callback exposed a display name.");
            }, preview: true);
        Check(editor.Text == original, "A failed display callback changed the source.");

        var viewer = new MarkdownViewer
        {
            Configuration = configuration, ResourceOwnerId = owner, Text = "[![](" + address + ")](" + address + ")"
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var name = ReaderPeer(reader).Nodes.Single(n => n.Kind == Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Hyperlink)
            .GetName();
        Check(name.Length > 0 && !name.Contains(address), "A linked image exposed its private target to automation.");
        Console.WriteLine("PASS StagedResourcePresentation");

        static void Masked(ContentDialog dialog)
        {
            var field = FindField(dialog, "Address");
            Check(
                field.Text.Length == 0
                && field.PlaceholderText.Length > 0
                && dialog.IsPrimaryButtonEnabled
                && Visuals<TextBox>(dialog).All(box =>
                    !box.Text.Contains(address)
                    && !box.PlaceholderText.Contains(address)
                    && !AutomationProperties.GetName(box).Contains(address)),
                "The dialog exposed the private address or required a replacement.");
        }
    }

    private static TextBlock? ImageName(ContentDialog dialog)
    {
        return Visuals<TextBlock>(dialog).SingleOrDefault(block => AutomationProperties.GetAutomationId(block) == "ImageDisplayName");
    }

    private static async Task EditResourceDialog(MarkdownEditor editor, Func<Task> show, Action<ContentDialog> change, bool preview = false)
    {
        ContentDialog? Current()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(editor.XamlRoot).SelectMany(popup => Visuals<ContentDialog>(popup.Child))
                .FirstOrDefault();
        }

        var pending = show();
        await WaitFor(
            () => Current() is { } open && Visuals<Button>(open).Any(b => b.Name == "PrimaryButton"), () => "Properties did not open.");
        var dialog = Current()!;
        try
        {
            if (preview)
            {
                await WaitFor(
                    () => Visuals<Image>(dialog).Any(i => i.Source is BitmapImage { PixelWidth: > 0 }),
                    () => "The private image did not preview.");
            }

            change(dialog);
            Invoke(Visuals<Button>(dialog).Single(b => b.Name == "PrimaryButton"));
            await pending.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            if (!pending.IsCompleted)
            {
                dialog.Hide();
            }
        }
    }
}
