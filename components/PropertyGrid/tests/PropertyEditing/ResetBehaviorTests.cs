// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class ResetBehaviorTests
{
    private static readonly PropertyObjectDescriptor InheritedDescriptor = PropertyObjectDescriptor.Create<InheritedSetting>(model =>
    {
        var group = new PropertyGroup("general", "General");
        group.Entries.Add(
            PropertyEntry.Numeric("value", "Value", () => model.EffectiveValue, value => model.LocalValue = value)
                .WithReset(model.Reset, () => model.LocalValue.HasValue)
                .WithUndoState(() => model.LocalValue, state => model.LocalValue = state));
        return new() { Groups = { group } };
    });

    [Fact]
    public void ExternalDescriptorOverridesGeneratedResetAndSerialization()
    {
        var model = new Settings { Amount = 3, DefaultAmount = 3 };
        var descriptor = Decorate((item, sheet) => AmountEntry(sheet)
            .WithReset(() => item.Amount = 12, () => false).WithShouldSerialize(() => item.Amount != 12));
        using var sheet = PropertySheet.FromObject(model, [descriptor])!;
        var amount = AmountEntry(sheet);
        Assert.True(amount.SupportsReset);
        Assert.True(amount.ShouldSerialize());
        Assert.True(amount.Reset());
        Assert.Equal(12, model.Amount);
        Assert.Equal(0, model.ResetCalls);
        Assert.False(amount.ShouldSerialize());
        Assert.False(amount.CanReset);

        amount.WithDefaultValue(null);
        Assert.True(amount.CanReset);
        Assert.True(amount.Reset());
        Assert.Null(model.Amount);
        Assert.False(amount.ShouldSerialize());
    }

    [Fact]
    public void SuppressedResetOnOneTargetProtectsTheWholeSelection()
    {
        var first = new Settings { Amount = 4, Limit = 10 };
        var second = new Settings { Amount = 5, Limit = 11 };
        var descriptor = Decorate((item, sheet) =>
        {
            if (ReferenceEquals(item, second))
            {
                foreach (var entry in sheet.Entries)
                {
                    entry.WithoutReset();
                }
            }
        });
        using var suppressed = PropertySheet.FromObject(second, [descriptor])!;
        using var selection = PropertySheet.FromObjects(new[] { first, second }, [descriptor])!;
        foreach (var entry in suppressed.Entries.Concat(selection.Entries))
        {
            Assert.True(entry.ShouldSerialize());
            Assert.False(entry.SupportsReset);
            Assert.False(entry.CanReset);
            Assert.False(entry.Reset());
        }

        Assert.Equal(4, first.Amount);
        Assert.Equal(10, first.Limit);
        Assert.Equal(5, second.Amount);
        Assert.Equal(11, second.Limit);
        Assert.Equal(0, first.ResetCalls + second.ResetCalls);
    }

    [Fact]
    public void MixedResetSkipsIneligibleObjectsAndReplaysTheCapturedValues()
    {
        var first = new Settings { Amount = null, DefaultAmount = 5 };
        var second = new Settings { Amount = 8, DefaultAmount = null };
        var third = new Settings { Amount = 42, DefaultAmount = 6, AllowReset = false };
        var literal = new Settings { Amount = 7, DefaultAmount = 9 };
        var externalCalls = 0;
        var descriptor = Decorate((item, sheet) =>
        {
            if (ReferenceEquals(item, second))
            {
                AmountEntry(sheet).WithReset(
                    () =>
                    {
                        externalCalls++;
                        item.Amount = item.DefaultAmount;
                    }, () => item.Amount != item.DefaultAmount);
            }
            else if (ReferenceEquals(item, literal))
            {
                AmountEntry(sheet).WithDefaultValue(0);
            }
        });
        using var sheet = PropertySheet.FromObjects(new[] { first, second, first, third, literal }, [descriptor])!;
        var amount = AmountEntry(sheet);
        var edits = new List<PropertyEditEventArgs>();
        amount.EditCompleted += (_, change) => edits.Add(change);
        Assert.True(amount.HasMixedValue);
        Assert.True(amount.Reset());
        Assert.Equal(5, first.Amount);
        Assert.Null(second.Amount);
        Assert.Equal(42, third.Amount);
        Assert.Equal(0, literal.Amount);
        Assert.True(amount.HasMixedValue);
        Assert.False(amount.CanReset);
        var edit = Assert.Single(edits);
        Assert.Same(amount, edit.Entry);
        Assert.Equal(3, edit.Changes.Count);
        Assert.Contains(edit.Changes, change => change.OldValue is null && Equals(change.NewValue, 5));
        Assert.Contains(edit.Changes, change => Equals(change.OldValue, 8) && change.NewValue is null);

        Assert.True(edit.TryUndo());
        Assert.Null(first.Amount);
        Assert.Equal(8, second.Amount);
        Assert.Equal(7, literal.Amount);
        first.DefaultAmount = 25;
        second.DefaultAmount = 28;
        Assert.True(edit.TryRedo());
        Assert.Equal(5, first.Amount);
        Assert.Null(second.Amount);
        Assert.Equal(42, third.Amount);
        Assert.Equal(0, literal.Amount);
        Assert.Equal((1, 1, 0), (first.ResetCalls, externalCalls, third.ResetCalls));
        Assert.Equal(0, second.ResetCalls + literal.ResetCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThrowingResetRestoresTheOriginalValuesAndAllowsRetry(bool multiple)
    {
        var first = new Settings { Amount = 9, DefaultAmount = 2 };
        var failing = new Settings { Amount = 7, DefaultAmount = null, ThrowAfterReset = true };
        using var sheet = multiple ? PropertySheet.FromObjects(new[] { first, failing })! : PropertySheet.FromObject(failing)!;
        var amount = AmountEntry(sheet);
        var edits = new List<PropertyEditEventArgs>();
        amount.EditCompleted += (_, change) => edits.Add(change);
        Assert.False(amount.Reset());
        Assert.Contains("Reset rejected", amount.ErrorText);
        Assert.Equal(9, first.Amount);
        Assert.Equal(7, failing.Amount);
        Assert.Empty(edits);

        failing.ThrowAfterReset = false;
        Assert.True(amount.Reset());
        Assert.False(amount.HasErrors);
        Assert.Null(failing.Amount);
        Assert.Equal(multiple ? 2 : 9, first.Amount);
        Assert.True(Assert.Single(edits).TryUndo());
        Assert.Equal(7, failing.Amount);
        Assert.Equal(9, first.Amount);
    }

    [Fact]
    public void ChangingOnlyThePredicateDependencyUpdatesResetAvailability()
    {
        var model = new Settings { Amount = 6, DefaultAmount = 2, AllowReset = false };
        using var sheet = PropertySheet.FromObject(model)!;
        var amount = AmountEntry(sheet);
        var notifications = new List<bool>();
        amount.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(PropertyEntry.CanReset))
            {
                notifications.Add(amount.CanReset);
            }
        };
        Assert.False(amount.CanReset);
        model.AllowReset = true;
        Assert.True(amount.CanReset);
        Assert.Contains(true, notifications);
        notifications.Clear();
        model.AllowReset = false;
        Assert.False(amount.CanReset);
        Assert.Contains(false, notifications);
        Assert.Equal(6, model.Amount);
    }

    [Fact]
    public void FailingPredicateLeavesEveryObjectUntouched()
    {
        var first = new Settings { Amount = 4 };
        var second = new Settings { Amount = 5 };
        var descriptor = Decorate((item, sheet) =>
        {
            if (ReferenceEquals(item, second))
            {
                AmountEntry(sheet).WithShouldSerialize(() => throw new InvalidOperationException("Predicate failed."));
            }
        });
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [descriptor])!;
        var entry = AmountEntry(sheet);
        Assert.Throws<InvalidOperationException>(() => entry.ShouldSerialize());
        Assert.False(entry.CanReset);
        Assert.False(entry.Reset());
        Assert.Equal("Predicate failed.", entry.ErrorText);
        Assert.Equal((4, 5), (first.Amount, second.Amount));
        Assert.Equal((0, 0), (first.ResetCalls, second.ResetCalls));
    }

    [Fact]
    public void RejectedCallbackResultRollsBackThroughTheSetter()
    {
        var value = 7;
        var entry = PropertyEntry.Numeric("size", "Size", () => value, next => value = next, minimum: 0).WithReset(() => value = -1);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.False(entry.Reset());
        Assert.True(entry.HasErrors);
        Assert.Equal(7, value);
        Assert.Empty(edits);
    }

    [Fact]
    public void NoOpResetRespectsEditabilityAndCreatesNoHistory()
    {
        var value = 4;
        var calls = 0;
        var entry = PropertyEntry.Numeric("value", "Value", () => value, next => value = next).WithReset(() => calls++);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, change) => edits.Add(change);
        entry.IsReadOnly = true;
        Assert.False(entry.Reset());
        entry.IsReadOnly = false;
        entry.IsEnabled = false;
        Assert.False(entry.Reset());
        entry.IsEnabled = true;
        Assert.True(entry.CanReset);
        entry.Reset();
        Assert.Equal(1, calls);
        Assert.Equal(4, value);
        Assert.Empty(edits);
    }

    [Fact]
    public void ResetOfEqualInheritedValuesRecordsAndReplaysBothLocalOverrides()
    {
        var first = new InheritedSetting();
        var second = new InheritedSetting();
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [InheritedDescriptor])!;
        var entry = Assert.Single(sheet.Entries);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, change) => edits.Add(change);
        Assert.Equal(12, entry.Value);
        Assert.True(entry.Reset());
        Assert.Null(first.LocalValue);
        Assert.Null(second.LocalValue);
        Assert.Equal(12, entry.Value);
        Assert.False(entry.ShouldSerialize());
        var edit = Assert.Single(edits);
        Assert.Equal(2, edit.Changes.Count);
        Assert.All(edit.Changes, change => Assert.Equal(change.OldValue, change.NewValue));

        Assert.True(edit.TryUndo());
        Assert.Equal(12, first.LocalValue);
        Assert.Equal(12, second.LocalValue);
        Assert.True(entry.ShouldSerialize());
        Assert.True(edit.TryRedo());
        Assert.Null(first.LocalValue);
        Assert.Null(second.LocalValue);
        Assert.Equal((1, 1), (first.ResetCalls, second.ResetCalls));
    }

    [Fact]
    public void InterveningLocalOverrideConflictsWithReplayAtTheSameDisplayedValue()
    {
        var first = new InheritedSetting();
        var second = new InheritedSetting();
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [InheritedDescriptor])!;
        var entry = Assert.Single(sheet.Entries);
        PropertyEditEventArgs? edit = null;
        entry.EditCompleted += (_, change) => edit = change;
        Assert.True(entry.Reset());
        Assert.NotNull(edit);

        second.LocalValue = 12;
        Assert.Equal(first.EffectiveValue, second.EffectiveValue);
        Assert.False(edit.TryUndo());
        Assert.Null(first.LocalValue);
        second.LocalValue = null;
        Assert.True(edit.TryUndo());

        second.LocalValue = null;
        Assert.Equal(first.EffectiveValue, second.EffectiveValue);
        Assert.False(edit.TryRedo());
        Assert.Equal(12, first.LocalValue);
        Assert.Null(second.LocalValue);
    }

    [Fact]
    public void ThrowingResetRestoresLocalOverridesWhenTheDisplayedValueStaysEqual()
    {
        var first = new InheritedSetting();
        var second = new InheritedSetting { ThrowAfterReset = true };
        using var sheet = PropertySheet.FromObjects(new[] { first, second }, [InheritedDescriptor])!;
        var entry = Assert.Single(sheet.Entries);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, change) => edits.Add(change);
        Assert.False(entry.Reset());
        Assert.Contains("Could not inherit", entry.ErrorText);
        Assert.Equal(12, first.LocalValue);
        Assert.Equal(12, second.LocalValue);
        Assert.Equal((1, 1), (first.ResetCalls, second.ResetCalls));
        Assert.Empty(edits);
    }

    private static PropertyEntry AmountEntry(PropertySheet sheet)
    {
        return sheet.Entries.Single(entry => entry.Id == "amount");
    }

    private static PropertyObjectDescriptor Decorate(Action<Settings, PropertySheet> configure)
    {
        return PropertyObjectDescriptor.Create<Settings>(model =>
        {
            var sheet = ((IPropertySheetSource)model).CreatePropertySheet();
            configure(model, sheet);
            return sheet;
        });
    }

    private sealed class InheritedSetting
    {
        public int? LocalValue { get; set; } = 12;

        public int EffectiveValue => this.LocalValue ?? 12;

        public bool ThrowAfterReset { get; init; }

        public int ResetCalls { get; private set; }

        public void Reset()
        {
            this.ResetCalls++;
            this.LocalValue = null;
            if (this.ThrowAfterReset)
            {
                throw new InvalidOperationException("Could not inherit.");
            }
        }
    }

    [GeneratePropertySheet(nameof(Amount), nameof(Limit))]
    private sealed partial class Settings : ObservableTestModel
    {
        public int? Amount { get; set => this.SetProperty(ref field, value); }

        [DefaultValue(3)] public int Limit { get; set; }

        public int? DefaultAmount { get; set; }

        public bool AllowReset { get; set => this.SetProperty(ref field, value); } = true;

        public bool ThrowAfterReset { get; set; }

        public int ResetCalls { get; private set; }

        private bool ShouldSerializeAmount()
        {
            return this.AllowReset && this.Amount != this.DefaultAmount;
        }

        private void ResetAmount()
        {
            this.ResetCalls++;
            this.Amount = this.DefaultAmount;
            if (this.ThrowAfterReset)
            {
                throw new InvalidOperationException("Reset rejected.");
            }
        }
    }
}
