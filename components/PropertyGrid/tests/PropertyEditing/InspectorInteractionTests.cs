// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class InspectorInteractionTests
{
    [Fact]
    public void StableCategoryIdsUseTypedLocalizedCaptionsAndDisplayOrder()
    {
        using var sheet = PropertySheet.FromObject(new Card())!;
        Assert.Equal(new[] { "layout", "meta" }, sheet.Groups.Select(group => group.Id));
        Assert.Equal("Placement", sheet.Groups[0].DisplayName);
        Assert.False(sheet.Groups[0].IsExpanded);
        Assert.Equal(new[] { "position", "zoom" }, sheet.Groups[0].Entries.Select(entry => entry.Id));
        var zoom = sheet.Groups[0].Entries[1];
        Assert.Equal("Scale", zoom.DisplayName);
        Assert.Equal("Scales the preview.", zoom.Description);
        Assert.Equal("50% to 150%", zoom.HelpContent);
    }

    [Fact]
    public void RestoringExpansionUsesStableCategoryAndPropertyIdsAcrossNewModels()
    {
        var first = new Card();
        var second = new Card { Position = new(3, 4, 5) };
        using var from = PropertySheet.FromObject(first)!;
        using var to = PropertySheet.FromObject(second)!;
        var state = new PropertySheetViewState();
        from.Groups[0].IsExpanded = true;
        from.Groups[0].Entries[0].IsExpanded = true;
        state.CaptureExpansion(from);
        to.Groups[0].DisplayName = "Another language";
        state.RestoreExpansion(to);
        Assert.True(to.Groups[0].IsExpanded);
        Assert.True(to.Groups[0].Entries[0].IsExpanded);
        Assert.Equal(second.Position, to.Groups[0].Entries[0].Value);
    }

    [Theory]
    [InlineData("position x")]
    [InlineData("POSITION.X")]
    [InlineData("  placement   x ")]
    public void SearchFindsOnlyTheRequestedComponent(string text)
    {
        using var sheet = PropertySheet.FromObject(new Card())!;
        var group = sheet.Groups[0];
        var position = group.Entries[0];
        var filter = new PropertyFilter(text);
        Assert.False(filter.Matches(position, group));
        Assert.Equal("position.X", Assert.Single(position.Children, child => filter.Matches(child, group, position)).Id);
    }

    [Fact]
    public void MixedComponentEditPreservesEachParentsOtherAxesAndUndoesInOneStep()
    {
        var a = new Card { Position = new(1, 2, 3) };
        var b = new Card { Position = new(4, 5, 6) };
        using var sheet = PropertySheet.FromObjects(new[] { a, b, a })!;
        var parent = sheet.Entries.Single(entry => entry.Id == "position");
        var x = parent.Children[0];
        Assert.True(parent.HasMixedValue);
        Assert.True(x.HasMixedValue);
        var edits = new List<PropertyEditEventArgs>();
        parent.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.True(x.TrySetValue(8d));
        Assert.Equal(new Vector3(8, 2, 3), a.Position);
        Assert.Equal(new Vector3(8, 5, 6), b.Position);
        Assert.True(parent.HasMixedValue);
        Assert.False(x.HasMixedValue);
        var edit = Assert.Single(edits);
        Assert.Same(parent, edit.Entry);
        Assert.Equal(2, edit.Changes.Count);
        Assert.True(edit.TryUndo());
        Assert.Equal(new Vector3(1, 2, 3), a.Position);
        Assert.Equal(new Vector3(4, 5, 6), b.Position);
        Assert.True(x.HasMixedValue);
        Assert.True(edit.TryRedo());
        b.Position = new(12, 5, 6);
        Assert.False(edit.TryUndo());
        Assert.Equal(new Vector3(8, 2, 3), a.Position);
    }

    [Fact]
    public void PreflightAndThrowingSettersLeaveEveryTargetAtItsOriginalValue()
    {
        var a = new BoundedNumber(2, 10);
        var b = new BoundedNumber(4, 6);
        using var sheet = PropertySheet.FromObjects(new[] { a, b })!;
        var entry = Assert.Single(sheet.Entries);
        Assert.Equal(6, entry.Maximum);
        Assert.False(entry.TrySetValue(7d));
        Assert.Equal(0, a.Writes);
        b.ThrowAt = 5;
        Assert.False(entry.TrySetValue(5d));
        Assert.Contains("Rejected", entry.ErrorText);
        Assert.Equal(2, a.Value);
        Assert.Equal(4, b.Value);
        Assert.True(entry.TrySetValue(3d));
        Assert.True(entry.Reset());
        Assert.Equal(2, a.Value);
        Assert.Equal(4, b.Value);
        Assert.False(entry.CanReset);
    }

    [Fact]
    public void GestureCoalescesLiveChangesAndDropsNoOpEdits()
    {
        var value = 1d;
        var entry = PropertyEntry.Number("zoom", "Zoom", () => value, next => value = next);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);
        using (entry.BeginEdit())
        {
            entry.NumberValue = 2;
            using (entry.BeginEdit())
            {
                entry.NumberValue = 3;
            }

            Assert.Empty(edits);
        }

        Assert.Equal(1d, Assert.Single(Assert.Single(edits).Changes).OldValue);
        Assert.Equal(3d, edits[0].Changes[0].NewValue);
        using (entry.BeginEdit())
        {
            entry.NumberValue = 4;
            entry.NumberValue = 3;
        }

        Assert.Single(edits);
    }

    [Fact]
    public void MixedSelectionUsesSharedPropertiesAndDetachesObservers()
    {
        var a = new Card();
        var b = new Card();
        var sheet = PropertySheet.FromObjects(new[] { a, b })!;
        var x = sheet.Entries.Single(entry => entry.Id == "position.X");
        a.Position = new(4, 0, 0);
        Assert.True(x.HasMixedValue);
        b.Position = a.Position;
        Assert.False(x.HasMixedValue);
        Assert.Equal(4, x.NumberValue);
        sheet.Dispose();
        a.Position = Vector3.Zero;
        Assert.False(x.HasMixedValue);
        Assert.Null(PropertySheet.FromObjects(Array.Empty<Card>()));
        Assert.Null(PropertySheet.FromObjects(new object[] { a, new() }));
        using var other = PropertySheet.FromObjects(new object[] { a, new BoundedNumber(1, 9) })!;
        Assert.Empty(other.Entries);
    }

    public static class Captions
    {
        public static string LayoutName => "Placement";

        public static string Scale => "Scale";

        public static string ScaleHelp => "Scales the preview.";
    }

    [PropertyCategory("meta", "Other", Order = 5)]
    [PropertyCategory("layout", nameof(Captions.LayoutName), ResourceType = typeof(Captions), Order = 1, IsExpanded = false)]
    [GeneratePropertySheet(nameof(Name), nameof(Zoom), nameof(Position))]
    private sealed partial class Card : ObservableTestModel
    {
        [Category("meta")] public string Name { get; set; } = "";

        [Display(
            GroupName = "layout", Name = nameof(Captions.Scale), Description = nameof(Captions.ScaleHelp), ResourceType = typeof(Captions),
            Order = 5)]
        public double Zoom { get; set; } = 100;

        [Category("layout"), Display(Order = 1)]
        public Vector3 Position { get; set => this.SetProperty(ref field, value); }

        partial void ConfigurePropertySheet(PropertySheet sheet)
        {
            sheet.Entries.Single(entry => entry.Id == "zoom").HelpContent = "50% to 150%";
        }
    }

    private sealed class BoundedNumber(double initial, double max) : IPropertySheetSource
    {
        private readonly double _initial = initial;

        public double Value { get; private set; } = initial;

        public int Writes { get; private set; }

        public double? ThrowAt { get; set; }

        public PropertySheet CreatePropertySheet()
        {
            var group = new PropertyGroup("test", "Test");
            group.Entries.Add(
                PropertyEntry.Number(
                    "n", "Number", () => this.Value, value =>
                    {
                        this.Writes++;
                        this.Value = value;
                        if (value == this.ThrowAt)
                        {
                            throw new ArgumentException("Rejected");
                        }
                    }, 0, max).WithDefaultValue(this._initial));
            return new PropertySheet { Groups = { group } };
        }
    }
}
