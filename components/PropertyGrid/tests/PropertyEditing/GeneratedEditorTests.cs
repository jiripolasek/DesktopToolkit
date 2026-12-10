// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class GeneratedEditorTests
{
    [Fact]
    public void GeneratedCustomValueWritesThroughAndUndoesAcrossSelection()
    {
        var first = new Document { Accent = new(1) };
        var second = new Document { Accent = new(2) };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        var accent = sheet.Entries.Single(entry => entry.Id == "accent");
        var edits = new List<PropertyEditEventArgs>();
        accent.EditCompleted += (_, edit) => edits.Add(edit);

        Assert.Equal(PropertyEditorKind.ReadOnly, accent.EditorKind);
        Assert.False(accent.IsReadOnly);
        Assert.True(accent.HasMixedValue);
        Assert.False(accent.TrySetValue("3"));
        Assert.Equal(new Swatch(1), first.Accent);
        Assert.Equal(new Swatch(2), second.Accent);
        Assert.Empty(edits);
        Assert.True(accent.TrySetValue(new Swatch(3)));
        Assert.Equal(new Swatch(3), first.Accent);
        Assert.Equal(first.Accent, second.Accent);
        var edit = Assert.Single(edits);
        Assert.Equal(2, edit.Changes.Count);
        Assert.True(edit.TryUndo());
        Assert.Equal(new Swatch(1), first.Accent);
        Assert.Equal(new Swatch(2), second.Accent);
        Assert.True(accent.HasMixedValue);
        Assert.True(edit.TryRedo());
        Assert.Equal(new Swatch(3), second.Accent);
        Assert.False(accent.HasMixedValue);
        foreach (var id in new[] { "locked", "initial", "computed" })
        {
            var entry = sheet.Entries.Single(entry => entry.Id == id);
            Assert.True(entry.IsReadOnly);
            Assert.False(entry.TrySetValue(new Swatch(4)));
        }
    }

    [Fact]
    public void NullableEnumDistinguishesMixedNullAndNamedValues()
    {
        var first = new Document();
        var second = new Document { Priority = DayOfWeek.Friday };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        var priority = sheet.Entries.Single(entry => entry.Id == "priority");
        Assert.Equal(PropertyEditorKind.Choice, priority.EditorKind);
        Assert.Equal(typeof(DayOfWeek?), priority.ValueType);
        Assert.True(priority.AllowsNull);
        Assert.Equal(new PropertyChoice(null, "Not set"), priority.Choices[0]);
        Assert.Equal(Enum.GetValues<DayOfWeek>(), priority.Choices.Skip(1).Select(choice => (DayOfWeek)choice.Value!));
        Assert.True(priority.HasMixedValue);
        var edits = new List<PropertyEditEventArgs>();
        priority.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.True(priority.TrySetValue(null));
        Assert.Null(first.Priority);
        Assert.Null(second.Priority);
        Assert.False(priority.HasMixedValue);
        Assert.True(Assert.Single(edits).TryUndo());
        Assert.Null(first.Priority);
        Assert.Equal(DayOfWeek.Friday, second.Priority);
        Assert.True(priority.HasMixedValue);
        Assert.True(priority.TrySetValue(DayOfWeek.Tuesday));
        Assert.Equal(DayOfWeek.Tuesday, first.Priority);
        Assert.Equal(first.Priority, second.Priority);
        Assert.False(priority.TrySetValue((DayOfWeek)99));
        var manual = PropertyEntry.NullableEnumChoice("p", "Priority", () => first.Priority);
        Assert.True(manual.IsReadOnly);
        Assert.Equal(priority.Choices, manual.Choices);
    }

    private readonly record struct Swatch(int Code);

    [GeneratePropertySheet]
    private sealed partial class Document
    {
        public Swatch Accent { get; set; }

        public DayOfWeek? Priority { get; set; }

        [ReadOnly(true)] public Swatch Locked { get; set; }

        public Swatch Initial { get; init; }

        public Swatch Computed => this.Accent;
    }
}
