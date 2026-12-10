// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public sealed class PropertyTests
{
    [Theory]
    [InlineData(5d)]
    [InlineData(9d)]
    public void EditsUseTheLiveValueForWritesAndUndo(double requested)
    {
        var width = 5d;
        var entry = PropertyEntry.Number("width", "Width", () => width, value => width = value);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);

        width = 7d;
        Assert.True(entry.TrySetValue(requested));
        Assert.Equal(requested, width);
        var edit = Assert.Single(edits);
        var change = Assert.Single(edit.Changes);
        Assert.Equal(7d, change.OldValue);
        Assert.Equal(requested, change.NewValue);
        Assert.True(edit.TryUndo());
        Assert.Equal(7d, width);
        Assert.Equal(7d, entry.NumberValue);
    }

    [Fact]
    public void WritingTheCurrentModelValueRefreshesTheRowWithoutACommit()
    {
        var width = 5d;
        var writes = 0;
        var entry = PropertyEntry.Number(
            "width", "Width", () => width, value =>
            {
                writes++;
                width = value;
            });
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);

        width = 7d;
        Assert.True(entry.TrySetValue(7d));
        Assert.Equal(7d, entry.NumberValue);
        Assert.Equal(0, writes);
        Assert.Empty(edits);
    }

    [Fact]
    public void InvalidTextDoesNotMutateTheModelAndCanBeCancelled()
    {
        var value = "Original";
        var entry = PropertyEntry.Text(
            "title", "Title", () => value, next => value = next, next => string.IsNullOrWhiteSpace(next) ? "Required" : null);
        Assert.False(entry.TrySetText(""));
        Assert.Equal("Original", value);
        Assert.True(entry.HasErrors);
        Assert.Equal(new[] { "Required" }, entry.GetErrors(nameof(entry.Value)).Cast<string>());
        entry.CancelEdit();
        Assert.False(entry.HasErrors);
        Assert.Equal("Original", entry.TextValue);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(7)]
    [InlineData(37)]
    public void NumericConstraintsRejectInvalidValues(double candidate)
    {
        var value = 14d;
        var entry = PropertyEntry.Number("size", "Size", () => value, next => value = next, 8, 36);
        Assert.False(entry.TrySetValue(candidate));
        Assert.Equal(14, value);
        Assert.True(entry.HasErrors);
    }

    [Fact]
    public void CancellingInvalidCustomInputRefreshesItsTypedBinding()
    {
        var value = 100d;
        var entry = PropertyEntry.Number(
            "zoom", "Zoom", () => value, next => value = next, validate: next => next > 150 ? "Too large" : null);
        Assert.False(entry.TrySetValue(175d));
        var notified = new List<string?>();
        entry.PropertyChanged += (_, args) => notified.Add(args.PropertyName);
        entry.CancelEdit();
        Assert.Contains(nameof(PropertyEntry.NumberValue), notified);
        Assert.Equal(100d, entry.NumberValue);
        Assert.False(entry.HasErrors);
    }

    [Fact]
    public void GroupsAndEntriesNotifyOnceWhenTheirPresentationChanges()
    {
        var group = new PropertyGroup("general");
        var entry = PropertyEntry.Text("title", "Title", () => "Draft");
        var groupChanges = new List<string?>();
        var entryChanges = new List<string?>();
        group.PropertyChanged += (_, args) => groupChanges.Add(args.PropertyName);
        entry.PropertyChanged += (_, args) => entryChanges.Add(args.PropertyName);

        group.DisplayName = "General";
        group.DisplayName = "General";
        group.IsExpanded = false;
        group.IsExpanded = false;
        entry.DisplayName = "Caption";
        entry.DisplayName = "Caption";

        Assert.Equal(new[] { nameof(group.DisplayName), nameof(group.IsExpanded) }, groupChanges);
        Assert.Equal(nameof(entry.DisplayName), Assert.Single(entryChanges));
    }

    [Fact]
    public void ReadOnlyAndDisabledEntriesEnforceTheirPolicyInTheModel()
    {
        var value = false;
        var entry = PropertyEntry.Toggle("wrap", "Wrap", () => value, next => value = next);
        entry.IsReadOnly = true;
        Assert.False(entry.TrySetValue(true));
        entry.IsReadOnly = false;
        entry.IsEnabled = false;
        Assert.False(entry.TrySetValue(true));
        Assert.False(value);
        Assert.False(PropertyEntry.Toggle("locked", "Locked", () => false).TrySetValue(true));
    }

    [Fact]
    public void ResetRestoresTheTypedDefaultAndRespectsReadOnly()
    {
        var value = 20d;
        var entry = PropertyEntry.Number("size", "Size", () => value, next => value = next).WithDefaultValue(14d);
        Assert.True(entry.CanReset);
        entry.IsReadOnly = true;
        Assert.False(entry.Reset());
        entry.IsReadOnly = false;
        Assert.True(entry.Reset());
        Assert.Equal(14d, value);
        Assert.False(entry.CanReset);
        Assert.Throws<ArgumentException>(() => entry.WithDefaultValue("14"));
    }

    [Fact]
    public void ChoicePreservesTheUnderlyingTypeAndRejectsUnknownValues()
    {
        var value = 4;
        var entry = PropertyEntry.Choice("indent", "Indent", () => value, next => value = next, new[] { (2, "Two"), (4, "Four") });
        Assert.True(entry.TrySetValue(2));
        Assert.Equal(2, value);
        Assert.Equal("Two", entry.DisplayValue);
        Assert.False(entry.TrySetValue(8));
        Assert.False(entry.TrySetValue(2d));
        Assert.Equal(2, value);
    }

    [Fact]
    public void NullableDatesCanBeCleared()
    {
        DateTimeOffset? value = new DateTimeOffset(2026, 9, 26, 0, 0, 0, TimeSpan.Zero);
        var entry = PropertyEntry.Date("date", "Date", () => value, next => value = next);
        Assert.True(entry.TrySetValue(null));
        Assert.Null(value);
        Assert.Null(entry.DateValue);
    }

    [Fact]
    public void CustomTypedTextEditorsCanPreserveDecimalPrecision()
    {
        var value = 0m;
        var entry = PropertyEntry.Create(
            "amount", "Amount", () => value, next => value = next, PropertyEditorKind.Text,
            format: next => next.ToString(CultureInfo.InvariantCulture),
            parse: (string text, out decimal parsed) => decimal.TryParse(
                text, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed));
        Assert.True(entry.TrySetText("12345678901234567890.12345678"));
        Assert.Equal(12345678901234567890.12345678m, value);
        Assert.Equal("12345678901234567890.12345678", entry.TextValue);
        Assert.False(entry.TrySetText("invalid"));
    }

    [Fact]
    public void SetterFailuresBecomeValidationErrors()
    {
        var entry = PropertyEntry.Text("name", "Name", () => "Existing", _ => throw new InvalidOperationException("Rejected by the model"));
        Assert.False(entry.TrySetValue("New"));
        Assert.Equal("Existing", entry.Value);
        Assert.Equal("Rejected by the model", entry.ErrorText);
    }

    [Fact]
    public void CommitUsesTheCanonicalModelValueAndDoesNotDuplicateNotifications()
    {
        var model = new Model();
        var entry = PropertyEntry.Text("name", "Name", () => model.Name, next => model.Name = next.Trim());
        using var sheet = new PropertySheet();
        var group = new PropertyGroup("general", "General");
        group.Entries.Add(entry);
        sheet.Groups.Add(group);
        sheet.Observe(model);
        var changes = new List<PropertyValueChangedEventArgs>();
        entry.ValueCommitted += (_, args) => changes.Add(args);
        Assert.True(entry.TrySetValue("  Updated  "));
        Assert.Equal("Updated", entry.Value);
        var change = Assert.Single(changes);
        Assert.Equal("Original", change.OldValue);
        Assert.Equal("Updated", change.NewValue);
        model.Name = "External";
        Assert.Equal("External", entry.Value);
        Assert.Single(changes);
        sheet.Dispose();
        model.Name = "After disposal";
        Assert.Equal("External", entry.Value);
    }

    private sealed class Model : ObservableTestModel
    {
        private string _name = "Original";

        public string Name { get => this._name; set => this.SetProperty(ref this._name, value); }
    }
}
