// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class SelectedObjectTests
{
    [Fact]
    public void GeneratedSheetDiscoversBrowsablePropertiesAndPreservesCustomEditors()
    {
        var model = new InspectorModel();
        using var sheet = PropertySheet.FromObject(model)!;
        var group = Assert.Single(sheet.Groups, item => item.DisplayName == "Editor");
        var zoom = Assert.Single(group.Entries, entry => entry.Id == "zoom");
        Assert.Equal("Scale", zoom.DisplayName);
        Assert.Equal("Zoom slider", zoom.Description);
        Assert.Equal("zoom", zoom.EditorKey);
        Assert.False(zoom.TrySetValue(300d));
        Assert.Equal(100d, model.Zoom);
        Assert.True(zoom.TrySetValue(150d));
        Assert.Equal(150d, model.Zoom);
        Assert.True(zoom.Reset());
        Assert.Equal(100d, model.Zoom);
        Assert.DoesNotContain(sheet.Entries, entry => entry.Id is "internalNote" or "item");
        Assert.True(sheet.Entries.Single(entry => entry.Id == "identifier").IsReadOnly);
        var due = sheet.Entries.Single(entry => entry.Id == "due");
        Assert.Equal(PropertyEditorKind.Date, due.EditorKind);
        Assert.True(due.HasDefaultValue);
        Assert.False(due.CanReset);
        Assert.True(due.TrySetValue(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.True(due.Reset());
        Assert.Null(model.Due);
    }

    [Fact]
    public void GeneratedMemberListKeepsItsOrderAndWritesTheOriginalTypes()
    {
        var model = new NamedModel();
        using var sheet = PropertySheet.FromObject(model)!;
        Assert.Equal(new[] { "day", "count" }, sheet.Entries.Select(entry => entry.Id));
        Assert.True(sheet.Entries.First().TrySetValue(DayOfWeek.Friday));
        Assert.Equal(DayOfWeek.Friday, model.Day);
        Assert.True(sheet.Entries.Last().TrySetText("9007199254740993"));
        Assert.Equal(9007199254740993L, model.Count);
    }

    [Fact]
    public void ComponentWritesPreserveSiblingsAndCommitTheParentOnce()
    {
        var model = new InspectorModel { Position = new(1, 2, 3) };
        using var sheet = PropertySheet.FromObject(model)!;
        var position = sheet.Entries.Single(entry => entry.Id == "position");
        var commits = new List<PropertyValueChangedEventArgs>();
        foreach (var entry in sheet.Entries)
        {
            entry.ValueCommitted += (_, change) => commits.Add(change);
        }

        Assert.False(position.IsExpanded);
        Assert.Equal(new[] { "position.X", "position.Y", "position.Z" }, position.Children.Select(entry => entry.Id));
        var expected = new[] { new Vector3(4, 2, 3), new Vector3(4, -5, 3), new Vector3(4, -5, 0.25f) };
        var inputs = new[] { 4d, -5d, 0.25d };
        for (var index = 0; index < inputs.Length; index++)
        {
            var previous = model.Position;
            Assert.True(position.Children[index].TrySetValue(inputs[index]));
            Assert.Equal(expected[index], model.Position);
            var change = Assert.Single(commits);
            Assert.Same(position, change.Entry);
            Assert.Equal(previous, change.OldValue);
            Assert.Equal(model.Position, change.NewValue);
            commits.Clear();
        }

        model.Position = new(11, 12, 13);
        Assert.Equal(new[] { 11d, 12d, 13d }, position.Children.Select(child => child.NumberValue));
        Assert.Empty(commits);
    }

    [Fact]
    public void ComponentsUseCurrentParentValueAndRespectParentPolicy()
    {
        var value = new Vector3(1, 2, 3);
        var parent = PropertyEntry.Vector(
                "p", "Position", () => value, next => value = next, next => next.X < 0 ? "X must be positive." : null)
            .WithDefaultValue(Vector3.Zero);
        var x = parent.Children[0];
        value = new(1, 7, 9);
        Assert.False(x.TrySetValue(-1d));
        Assert.Equal("X must be positive.", x.ErrorText);
        Assert.Equal(new Vector3(1, 7, 9), value);
        x.CancelEdit();
        Assert.False(parent.HasErrors);
        parent.IsReadOnly = true;
        Assert.False(x.TrySetValue(4d));
        parent.IsReadOnly = false;
        parent.IsEnabled = false;
        Assert.False(x.TrySetValue(4d));
        parent.IsEnabled = true;
        Assert.False(x.TrySetValue(double.MaxValue));
        Assert.True(x.TrySetValue(4d));
        Assert.Equal(new Vector3(4, 7, 9), value);
        Assert.True(parent.Reset());
        Assert.All(parent.Children, child => Assert.Equal(0d, child.NumberValue));
    }

    [Fact]
    public void SheetsObserveOnlyTheirSelectedInstanceAndDetachOnDisposal()
    {
        var first = new InspectorModel();
        var second = new InspectorModel();
        using var firstSheet = PropertySheet.FromObject(first)!;
        using var secondSheet = PropertySheet.FromObject(second)!;
        var firstX = firstSheet.Entries.Single(entry => entry.Id == "position.X");
        var secondX = secondSheet.Entries.Single(entry => entry.Id == "position.X");
        first.Position = new(3, 0, 0);
        Assert.Equal(3d, firstX.NumberValue);
        Assert.Equal(0d, secondX.NumberValue);
        firstSheet.Dispose();
        first.Position = new(8, 0, 0);
        Assert.Equal(3d, firstX.NumberValue);
        Assert.Null(PropertySheet.FromObject(null));
        Assert.Null(PropertySheet.FromObject(new object()));
    }

    [GeneratePropertySheet(nameof(Day), nameof(Count))]
    private sealed partial class NamedModel
    {
        public long Count { get; set; }

        public DayOfWeek Day { get; set; }

        public string Other => "";
    }

    [GeneratePropertySheet]
    private sealed partial class InspectorModel : ObservableTestModel
    {
        private Vector3 _position;

        [Category("Editor"), DisplayName("Scale"), Description("Zoom slider"), Range(50d, 200d), DefaultValue(100d)]
        public double Zoom { get; set; } = 100;

        public Vector3 Position { get => this._position; set => this.SetProperty(ref this._position, value); }

        [DefaultValue(null)] public DateTimeOffset? Due { get; set; }

        public int Identifier { get; private set; }

        [Browsable(false)] public string InternalNote { get; set; } = "";

        public string this[int index] => index.ToString();

        partial void ConfigurePropertySheet(PropertySheet sheet)
        {
            sheet.Entries.Single(entry => entry.Id == "zoom").EditorKey = "zoom";
        }
    }
}
