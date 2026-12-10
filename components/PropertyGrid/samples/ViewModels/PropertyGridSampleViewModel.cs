// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Runtime.CompilerServices;
using JPSoftworks.DesktopToolkit.PropertyEditing;

namespace JPSoftworks.DesktopToolkit.Controls.Samples.ViewModels;

public enum CardPriority { Low, Normal, High }

public sealed record CardContact(string Email);

public sealed record CardAuthor(string Name, CardContact Contact);

[Flags]
public enum PublishingChannels { None = 0, Web = 1, Email = 2, Print = 4 }

[PropertyCategory("content", "Content", Order = 0)]
[PropertyCategory("appearance", "Appearance", Order = 1)]
[PropertyCategory("publishing", "Publishing", Order = 2, IsExpanded = false)]
[GeneratePropertySheet(
    nameof(Title), nameof(Priority), nameof(DueDate), nameof(Identifier), nameof(TitleSize), nameof(ShowDetails), nameof(Zoom),
    nameof(Position), nameof(ApprovalRequired), nameof(Budget), nameof(Copies), nameof(Channels), nameof(TrackingId))]
public sealed partial class PropertyGridSampleViewModel : INotifyPropertyChanged
{
    private const string DefaultTitle = "Plan your next release";

    public event PropertyChangedEventHandler? PropertyChanged;

    [Category("content"), DefaultValue(DefaultTitle), Description("The heading shown in the card preview.")]
    public string Title
    {
        get;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Enter a title.");
            }

            this.SetProperty(ref field, value);
        }
    } = DefaultTitle;

    [Category("content"), DefaultValue(CardPriority.Normal)]
    public CardPriority Priority
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Details));
            }
        }
    } = CardPriority.Normal;

    [Category("content"), DisplayName("Due date"), DefaultValue(null)]
    public DateTimeOffset? DueDate
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Details));
            }
        }
    }

    [Category("content"), Description("A read-only value supplied by the application.")]
    public string Identifier { get; init; } = "sample-card";

    public CardAuthor Author
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.Details));
            }
        }
    } = new("Alex Morgan", new("alex@example.com"));

    [Category("appearance"), DisplayName("Title size"), Range(12d, 28d), DefaultValue(20d)]
    public double TitleSize
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.PreviewSize));
            }
        }
    } = 20;

    [Category("appearance"), DisplayName("Show details"), DefaultValue(true)]
    public bool ShowDetails { get; set => this.SetProperty(ref field, value); } = true;

    [Category("appearance"), Range(50d, 150d), DefaultValue(100d), Description("Scales the card heading.")]
    public double Zoom
    {
        get;
        set
        {
            if (this.SetProperty(ref field, value))
            {
                this.OnPropertyChanged(nameof(this.PreviewSize));
            }
        }
    } = 100;

    [Category("appearance"), Description("Position of the card in its preview.")]
    public Vector3 Position
    {
        get;
        set
        {
            if (!this.SetProperty(ref field, value))
            {
                return;
            }

            this.OnPropertyChanged(nameof(this.Details));
            this.OnPropertyChanged(nameof(this.OffsetX));
            this.OnPropertyChanged(nameof(this.OffsetY));
        }
    }

    public Vector3 HomePosition
    {
        get;
        init
        {
            field = value;
            this.Position = value;
        }
    }

    [Category("publishing"), DisplayName("Approval required")]
    public bool? ApprovalRequired { get; set => this.SetProperty(ref field, value); }

    [Category("publishing")]
    public decimal? Budget { get; set => this.SetProperty(ref field, value); }

    [Category("publishing"), Range(0, 1000)]
    public int? Copies { get; set => this.SetProperty(ref field, value); }

    [Category("publishing")]
    public PublishingChannels? Channels { get; set => this.SetProperty(ref field, value); }

    [Category("publishing"), DisplayName("Tracking ID"), TypeConverter(typeof(GuidConverter))]
    public Guid? TrackingId { get; set => this.SetProperty(ref field, value); }

    public double PreviewSize => this.TitleSize * this.Zoom / 100;

    public double OffsetX => Math.Clamp(this.Position.X, -12, 40);

    public double OffsetY => Math.Clamp(this.Position.Y, -8, 8);

    public string Details =>
        $"{this.Author.Name} <{this.Author.Contact.Email}> / {this.Priority} priority / {(this.DueDate is { } date ? date.ToString("d") : "No due date")} / Position {this.Position}";

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        this.OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name)
    {
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private void ResetPosition()
    {
        this.Position = this.HomePosition;
    }

    private bool ShouldSerializePosition()
    {
        return this.Position != this.HomePosition;
    }

    partial void ConfigurePropertySheet(PropertySheet sheet)
    {
        sheet.ViewKey = "card";
        sheet.Entries.Single(entry => entry.Id == "zoom").EditorKey = "zoom";
        CardLayoutDescriptor.ConfigurePosition(sheet.Entries.Single(entry => entry.Id == "position"));
        var email = PropertyEntry.Text(
            "email", "Email", () => this.Author.Contact.Email,
            value => this.Author = this.Author with { Contact = this.Author.Contact with { Email = value } });
        email.Description = "Email address shown in the card byline.";
        var contact = PropertyEntry.Expandable("contact", "Contact", () => this.Author.Contact, new[] { email }, value => value.Email);
        var name = PropertyEntry.Text("name", "Name", () => this.Author.Name, value => this.Author = this.Author with { Name = value });
        var author = PropertyEntry.Expandable("author", "Author", () => this.Author, new[] { name, contact }, value => value.Name);
        sheet.Groups.Single(group => group.Id == "content").Entries.Insert(1, author);
    }
}

internal sealed class CardLayoutDescriptor : PropertyObjectDescriptor<PropertyGridSampleViewModel>
{
    internal static void ConfigurePosition(PropertyEntry entry)
    {
        entry.HelpContent
            = "X and Y move the preview. Z is its depth. Editing one coordinate preserves the other coordinates on every selected card.";
        foreach (var component in entry.Children)
        {
            component.Description = $"Edit the {component.DisplayName} coordinate. Other coordinates keep their values.";
        }
    }

    protected override PropertySheet CreatePropertySheet(PropertyGridSampleViewModel card)
    {
        var sheet = new PropertySheet { ViewKey = "layout" };
        var group = new PropertyGroup("appearance", "Layout");
        var zoom = PropertyEntry.Number("zoom", "Zoom", () => card.Zoom, value => card.Zoom = value, 50, 150, 5).WithDefaultValue(100d);
        zoom.EditorKey = "zoom";
        zoom.Description = "Scales the card heading.";
        group.Entries.Add(zoom);
        var position = PropertyEntry.Vector("position", "Position", () => card.Position, value => card.Position = value).WithReset(
            () => card.Position = Vector3.Zero, () => card.Position != Vector3.Zero);
        position.Description = "Position of the card in its preview.";
        ConfigurePosition(position);
        group.Entries.Add(position);
        sheet.Groups.Add(group);
        return sheet;
    }
}
