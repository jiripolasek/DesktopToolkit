// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public class NestedObjectTests
{
    private static readonly PropertyObjectDescriptor Descriptor = PropertyObjectDescriptor.Create<Card>(card =>
    {
        var email = PropertyEntry.Text("email", "E-mail", () => card.Author.Contact.Email, value => card.Author.Contact.Email = value);
        var contact = PropertyEntry.Expandable("contact", "Address", () => card.Author.Contact, [email], value => value.Email);
        var offset = PropertyEntry.Vector("offset", "Offset", () => card.Offset, value => card.Offset = value);
        var author = PropertyEntry.Expandable("author", "Writer", () => card.Author, [contact, offset]);
        return new PropertySheet { Groups = { new PropertyGroup("content", "Content") { Entries = { author } } } };
    });

    [Fact]
    public void NestedLeafEditsTheModelAndRefreshesItsSummary()
    {
        var card = new Card("first@example.com");
        using var sheet = PropertySheet.FromObject(card, [Descriptor])!;
        var contact = sheet.Entries.Single(entry => entry.Id == "author.contact");
        var email = Assert.Single(contact.Children);
        var author = contact.Parent!;
        var summaries = new List<string>();
        contact.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PropertyEntry.DisplayValue))
            {
                summaries.Add(contact.DisplayValue);
            }
        };
        Assert.True(author.IsReadOnly);
        Assert.False(email.IsReadOnly);
        Assert.True(email.TrySetText("new@example.com"));
        Assert.Equal("new@example.com", card.Author.Contact.Email);
        Assert.Contains("new@example.com", summaries);

        author.IsReadOnly = true;
        Assert.True(email.IsReadOnly);
        Assert.False(email.TrySetText("blocked"));
        author.IsReadOnly = false;
        contact.IsEnabled = false;
        Assert.False(email.TrySetText("blocked"));
        Assert.Equal("new@example.com", card.Author.Contact.Email);
    }

    [Fact]
    public void EditingTwoNestedAddressesUndoesBothInOneStep()
    {
        var first = new Card("first@example.com");
        var second = new Card("second@example.com");
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [Descriptor])!;
        var email = sheet.Entries.Single(entry => entry.Id == "author.contact.email");
        var edits = new List<PropertyEditEventArgs>();
        email.EditCompleted += (_, edit) => edits.Add(edit);

        Assert.True(email.HasMixedValue);
        Assert.True(email.TrySetText("team@example.com"));
        Assert.False(email.HasMixedValue);
        Assert.Equal("team@example.com", first.Author.Contact.Email);
        Assert.Equal("team@example.com", second.Author.Contact.Email);
        var edit = Assert.Single(edits);
        Assert.Same(email, edit.Entry);
        Assert.Equal(2, edit.Changes.Count);
        Assert.True(edit.TryUndo());
        Assert.Equal("first@example.com", first.Author.Contact.Email);
        Assert.Equal("second@example.com", second.Author.Contact.Email);
        Assert.True(email.HasMixedValue);
        Assert.True(edit.TryRedo());
        Assert.Equal("team@example.com", email.Value);
    }

    [Fact]
    public void DeepFilteringAndExpansionUseTheWholePropertyPath()
    {
        using var first = PropertySheet.FromObject(new Card("one"), [Descriptor])!;
        using var second = PropertySheet.FromObject(new Card("two"), [Descriptor])!;
        var group = first.Groups.Single();
        var leaf = Assert.Single(first.Entries, entry => new PropertyFilter("Writer Address E-mail").Matches(entry, group));
        Assert.Equal("author.contact.email", leaf.Id);
        Assert.True(new PropertyFilter("author.contact.email").Matches(leaf, group));
        leaf.Parent!.IsExpanded = true;
        var state = new PropertySheetViewState();
        state.CaptureExpansion(first);
        state.RestoreExpansion(second);
        Assert.False(second.Entries.Single(entry => entry.Id == "author").IsExpanded);
        Assert.True(second.Entries.Single(entry => entry.Id == "author.contact").IsExpanded);
    }

    [Fact]
    public void NestedVectorComponentsWriteAndUndoTheirOwningVector()
    {
        var first = new Card("one") { Offset = new(1, 2, 3) };
        var second = new Card("two") { Offset = new(4, 5, 6) };
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [Descriptor])!;
        var offset = sheet.Entries.Single(entry => entry.Id == "author.offset");
        var edits = new List<PropertyEditEventArgs>();
        offset.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.True(sheet.Entries.Single(entry => entry.Id == "author.offset.X").TrySetValue(9d));
        Assert.Equal(new Vector3(9, 2, 3), first.Offset);
        Assert.Equal(new Vector3(9, 5, 6), second.Offset);
        Assert.True(Assert.Single(edits).TryUndo());
        Assert.Equal(new Vector3(1, 2, 3), first.Offset);
        Assert.Equal(new Vector3(4, 5, 6), second.Offset);
    }

    [Fact]
    public void ParentParserReplacesTheObjectAndChildrenReadTheReplacement()
    {
        var original = new Contact("home@example.com");
        var contact = original;
        var email = PropertyEntry.Text("email", "Email", () => contact.Email, value => contact.Email = value);
        var parent = PropertyEntry.Expandable(
            "contact", "Contact", () => contact, value => contact = value, [email], value => value.Email,
            (string text, out Contact value) =>
            {
                value = new Contact(text);
                return text.Contains('@');
            });
        var edits = new List<PropertyEditEventArgs>();
        parent.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.False(parent.TrySetText("invalid"));
        Assert.Same(original, contact);
        Assert.True(parent.TrySetText("work@example.com"));
        Assert.Equal("work@example.com", email.Value);
        var change = Assert.Single(edits);
        Assert.True(change.TryUndo());
        Assert.Same(original, contact);
        Assert.Equal("home@example.com", email.Value);
        Assert.True(change.TryRedo());
        Assert.True(email.TrySetText("new@example.com"));
        Assert.Equal("new@example.com", parent.TextValue);
        Assert.Equal("home@example.com", original.Email);
    }

    [Fact]
    public void DisplayOnlyConverterKeepsChildrenAndRequiresAWriterForParentText()
    {
        var saved = TimeSpan.Zero;
        var seconds = PropertyEntry.Number("seconds", "Seconds", () => saved.TotalSeconds, value => saved = TimeSpan.FromSeconds(value));
        var parent = PropertyEntry.Expandable("duration", "Duration", () => saved, value => saved = value, [seconds], new TypeConverter());
        Assert.Equal(PropertyEditorKind.ReadOnly, parent.EditorKind);
        Assert.False(parent.TrySetText("00:01:00"));
        Assert.True(seconds.TrySetValue(30d));
        Assert.Equal(TimeSpan.FromSeconds(30), saved);
        Assert.Throws<ArgumentException>(() => parent.WithConverter<int>(new Int32Converter()));
        parent.IsReadOnly = true;
        parent.WithConverter<TimeSpan>(new TimeSpanConverter());
        Assert.False(parent.TrySetText("00:01:00"));
        parent.IsReadOnly = false;
        Assert.Equal(PropertyEditorKind.Text, parent.EditorKind);
        Assert.True(parent.TrySetText("00:01:00"));
        Assert.Equal(60d, seconds.NumberValue);
        var getterOnly = PropertyEntry.Expandable("duration", "Duration", () => saved, null, [], new TimeSpanConverter());
        Assert.Equal(PropertyEditorKind.ReadOnly, getterOnly.EditorKind);
        Assert.False(getterOnly.TrySetText("00:02:00"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NullableParentDistinguishesClearingAMixedSelectionFromSharedNull(bool useConverter)
    {
        var first = new Card("one");
        var second = new Card("two") { Duration = TimeSpan.FromMinutes(2) };
        var descriptor = PropertyObjectDescriptor.Create<Card>(card =>
        {
            var minutes = PropertyEntry.Number("minutes", "Minutes", () => card.Duration?.TotalMinutes ?? 0);
            var duration = useConverter
                ? PropertyEntry.Expandable(
                    "duration", "Duration", () => card.Duration, value => card.Duration = value, [minutes], new TimeSpanConverter())
                : PropertyEntry.Expandable(
                    "duration", "Duration", () => card.Duration, value => card.Duration = value, [minutes], value => value.ToString()!,
                    (string text, out TimeSpan? result) =>
                    {
                        var parsed = TimeSpan.TryParse(text, out var time);
                        result = time;
                        return parsed;
                    });
            return new PropertySheet { Groups = { new PropertyGroup("time", "Time") { Entries = { duration } } } };
        });
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [descriptor])!;
        var parent = sheet.Entries.First();
        var edits = new List<PropertyEditEventArgs>();
        parent.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.True(parent.HasMixedValue);
        Assert.Null(parent.Value);
        Assert.True(parent.AllowsNull);
        Assert.True(parent.TrySetText(""));
        Assert.Null(parent.Value);
        Assert.False(parent.HasMixedValue);
        Assert.Null(second.Duration);
        Assert.True(Assert.Single(edits).TryUndo());
        Assert.Null(first.Duration);
        Assert.Equal(TimeSpan.FromMinutes(2), second.Duration);
        Assert.True(parent.HasMixedValue);
        Assert.False(parent.TrySetText("bad duration"));
        Assert.True(parent.HasErrors);
        Assert.Equal(TimeSpan.FromMinutes(2), second.Duration);
        Assert.Null(first.Duration);
        Assert.True(parent.TrySetText("00:03:00"));
        Assert.False(parent.HasMixedValue);
        Assert.False(parent.HasErrors);
        Assert.Equal(TimeSpan.FromMinutes(3), first.Duration);
        Assert.Equal(first.Duration, second.Duration);
        Assert.Equal(3d, parent.Children.Single().NumberValue);
    }

    private sealed class Card(string email)
    {
        public Author Author { get; } = new(email);

        public Vector3 Offset { get; set; }

        public TimeSpan? Duration { get; set; }
    }

    private sealed class Author(string email)
    {
        public Contact Contact { get; } = new(email);
    }

    private sealed class Contact(string email)
    {
        public string Email { get; set; } = email;
    }
}
