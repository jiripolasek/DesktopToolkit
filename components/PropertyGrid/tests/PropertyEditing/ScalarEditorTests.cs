// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class ScalarEditorTests
{
    [Fact]
    public void NullableBooleanChoiceKeepsNullFalseAndMixedDistinct()
    {
        var first = new ScalarModel();
        var second = new ScalarModel { Enabled = false };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        var entry = sheet.Entries.Single(entry => entry.Id == "enabled");
        Assert.Equal(PropertyEditorKind.Choice, entry.EditorKind);
        Assert.True(entry.AllowsNull);
        Assert.Equal(new object?[] { null, true, false }, entry.Choices.Select(option => option.Value));
        Assert.True(entry.HasMixedValue);
        Assert.Equal("Multiple values", entry.DisplayValue);
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);

        Assert.True(entry.TrySetValue(null));
        Assert.Null(first.Enabled);
        Assert.Null(second.Enabled);
        Assert.False(entry.HasMixedValue);
        Assert.Equal("Not set", entry.DisplayValue);
        Assert.True(Assert.Single(edits).TryUndo());
        Assert.Null(first.Enabled);
        Assert.Equal(false, second.Enabled);
        Assert.True(entry.HasMixedValue);

        Assert.True(entry.TrySetValue(false));
        Assert.Equal(false, first.Enabled);
        Assert.Equal(false, second.Enabled);
        Assert.False(entry.HasMixedValue);
        Assert.Equal("False", entry.DisplayValue);
    }

    [Fact]
    public void NullableNumbersCommitExplicitNullAndUndoTheOriginalValues()
    {
        var first = new ScalarModel();
        var second = new ScalarModel { Amount = 0m, Ratio = 0d };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        foreach (var id in new[] { "amount", "ratio" })
        {
            var entry = sheet.Entries.Single(entry => entry.Id == id);
            Assert.Equal(PropertyEditorKind.Numeric, entry.EditorKind);
            Assert.True(entry.AllowsNull);
            Assert.True(entry.HasMixedValue);
            Assert.False(entry.TrySetText("invalid"));
            Assert.True(entry.HasMixedValue);
            Assert.True(entry.HasErrors);
            PropertyEditEventArgs? clear = null;
            entry.EditCompleted += (_, edit) => clear = edit;

            Assert.True(entry.TrySetText(string.Empty));
            Assert.Null(entry.Value);
            Assert.False(entry.HasMixedValue);
            Assert.False(entry.HasErrors);
            Assert.NotNull(clear);
            Assert.True(clear.TryUndo());
            Assert.True(entry.HasMixedValue);
        }

        Assert.Null(first.Amount);
        Assert.Equal(0m, second.Amount);
        Assert.Null(first.Ratio);
        Assert.Equal(0d, second.Ratio);
    }

    [Fact]
    public void TypedInputAndStepsPreserveDecimalFractionsAndWideIntegers()
    {
        decimal amount = 0;
        var money = PropertyEntry.Numeric("price", "Price", () => amount, value => amount = value, step: 0.000000000001m);
        const decimal exact = 9007199254740993.000000000001m;
        Assert.True(money.TrySetText(exact.ToString(CultureInfo.CurrentCulture)));
        Assert.Equal(exact, amount);
        Assert.True(money.TryStepNumber(true));
        Assert.Equal(exact + 0.000000000001m, amount);
        Assert.True(money.TryStepNumber(false));
        Assert.Equal(exact, amount);

        var model = new ScalarModel { Counter = 9007199254740993UL, Quantity = 40 };
        using var sheet = PropertySheet.FromObject(model)!;
        var counter = sheet.Entries.Single(entry => entry.Id == "counter");
        Assert.Equal(PropertyEditorKind.Numeric, counter.EditorKind);
        Assert.True(counter.TryStepNumber(true));
        Assert.Equal(9007199254740994UL, model.Counter);
        Assert.True(counter.TrySetText(ulong.MaxValue.ToString(CultureInfo.CurrentCulture)));
        Assert.False(counter.TryStepNumber(true));
        Assert.Equal(ulong.MaxValue, model.Counter);
        Assert.True(counter.TryStepNumber(false));
        Assert.Equal(ulong.MaxValue - 1, model.Counter);
        var quantity = sheet.Entries.Single(entry => entry.Id == "quantity");
        Assert.False(quantity.AllowsNull);
        Assert.False(quantity.TrySetText(""));
        Assert.Equal(40, model.Quantity);
    }

    [Fact]
    public void RelativeStepsUseEachModelsValueAndRejectTheWholeSelectionOnOverflow()
    {
        var first = new ScalarModel { Quantity = 1 };
        var second = new ScalarModel { Quantity = int.MaxValue, Amount = 10m };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        var quantity = sheet.Entries.Single(entry => entry.Id == "quantity");
        Assert.False(quantity.TryStepNumber(true));
        Assert.Equal(1, first.Quantity);
        Assert.Equal(int.MaxValue, second.Quantity);
        Assert.True(quantity.HasMixedValue);
        Assert.True(quantity.TryStepNumber(false));
        Assert.Equal(0, first.Quantity);
        Assert.Equal(int.MaxValue - 1, second.Quantity);
        Assert.False(quantity.HasErrors);

        var amount = sheet.Entries.Single(entry => entry.Id == "amount");
        var edits = new List<PropertyEditEventArgs>();
        amount.EditCompleted += (_, change) => edits.Add(change);
        Assert.True(amount.TryStepNumber(true));
        Assert.Equal(0m, first.Amount);
        Assert.Equal(11m, second.Amount);
        Assert.True(amount.HasMixedValue);
        var step = Assert.Single(edits);
        Assert.Equal(2, step.Changes.Count);
        Assert.True(step.TryUndo());
        Assert.Null(first.Amount);
        Assert.Equal(10m, second.Amount);
        Assert.True(step.TryRedo());
        Assert.Equal(0m, first.Amount);
        Assert.Equal(11m, second.Amount);
    }

    [Fact]
    public void NullableFloatingPointCannotSubstituteNanForNull()
    {
        float? value = 1.5f;
        var entry = PropertyEntry.NullableNumeric("value", "Value", () => value, next => value = next);
        Assert.False(entry.TrySetValue(float.NaN));
        Assert.False(entry.TrySetText(float.PositiveInfinity.ToString(CultureInfo.CurrentCulture)));
        Assert.Equal(1.5f, value);
        Assert.True(entry.TrySetText(string.Empty));
        Assert.Null(value);
        Assert.False(entry.HasMixedValue);
        Assert.Equal(string.Empty, entry.TextValue);
    }

    [Fact]
    public void TypedBoundsAndNullableSeedsAreCheckedBeforeWriting()
    {
        decimal? amount = null;
        var entry = PropertyEntry.NullableNumeric(
            "amount", "Amount", () => amount, value => amount = value, minimum: 1.25m, maximum: 1.75m, step: 0.25m);
        Assert.True(entry.TryStepNumber(false));
        Assert.Equal(1.25m, amount);
        Assert.False(entry.TryStepNumber(false));
        Assert.Equal(1.25m, amount);
        Assert.True(entry.TryStepNumber(true));
        Assert.Equal(1.50m, amount);
        Assert.True(entry.TryStepNumber(true));
        Assert.Equal(1.75m, amount);
        Assert.False(entry.TryStepNumber(true));
        Assert.False(entry.TrySetValue(double.NaN));
        Assert.Equal(1.75m, amount);
        entry.IsReadOnly = true;
        Assert.False(entry.TryStepNumber(false));
        Assert.False(entry.TrySetValue(null));
        Assert.Equal(1.75m, amount);
    }

    [Fact]
    public void AggregateIntersectsDecimalRangesWithoutRoundingTheirEndpoints()
    {
        const decimal common = 9007199254740993.000000000001m;
        const decimal unit = 0.000000000001m;
        var first = new RangedAmount(common - unit, common);
        var second = new RangedAmount(common + unit, common + 2 * unit);
        using var separate = PropertySheet.FromObjects(new[] { first, second })!;
        Assert.Empty(separate.Entries);

        var touching = new RangedAmount(common, common + unit);
        using var shared = PropertySheet.FromObjects(new[] { first, touching })!;
        var amount = Assert.Single(shared.Entries);
        Assert.False(amount.TrySetValue(common + unit));
        Assert.Equal(common - unit, first.Value);
        Assert.True(amount.TrySetValue(common));
        Assert.Equal(common, first.Value);
        Assert.Equal(common, touching.Value);
    }

    [Fact]
    public void AggregateChangeEventsDistinguishMixedFromAnActualNull()
    {
        var first = new ScalarModel();
        var second = new ScalarModel { Amount = 0m };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        var amount = sheet.Entries.Single(entry => entry.Id == "amount");
        var commits = new List<PropertyValueChangedEventArgs>();
        amount.ValueCommitted += (_, change) => commits.Add(change);

        Assert.True(amount.TryStepNumber(true));
        var step = Assert.Single(commits);
        Assert.True(step.OldValueWasMixed);
        Assert.True(step.NewValueIsMixed);
        Assert.Equal(0m, first.Amount);
        Assert.Equal(1m, second.Amount);

        Assert.True(amount.TrySetValue(null));
        var clear = commits[1];
        Assert.True(clear.OldValueWasMixed);
        Assert.False(clear.NewValueIsMixed);
        Assert.Null(clear.NewValue);
        Assert.True(amount.TrySetValue(0m));
        var zero = commits[2];
        Assert.False(zero.OldValueWasMixed);
        Assert.False(zero.NewValueIsMixed);
        Assert.Null(zero.OldValue);
        Assert.Equal(0m, zero.NewValue);
    }

    [Fact]
    public void GeneratedNumericBoundsApplyInThePropertiesOriginalType()
    {
        var model = new BoundedValues();
        using var sheet = PropertySheet.FromObject(model)!;
        var quantity = sheet.Entries.Single(entry => entry.Id == "quantity");
        Assert.False(quantity.TrySetValue((byte)0));
        Assert.True(quantity.TrySetValue((byte)2));
        Assert.False(quantity.TryStepNumber(true));
        Assert.Equal((byte)2, model.Quantity);
        Assert.True(quantity.TrySetValue(null));
        var rate = sheet.Entries.Single(entry => entry.Id == "rate");
        Assert.True(rate.TrySetValue(1.75m));
        Assert.False(rate.TrySetValue(1.75000000000000000001m));
        Assert.Equal(1.75m, model.Rate);
    }

    private sealed class RangedAmount : IPropertySheetSource
    {
        private readonly decimal _minimum;
        private readonly decimal _maximum;

        public decimal Value { get; private set; }

        public RangedAmount(decimal minimum, decimal maximum)
        {
            this._minimum = this.Value = minimum;
            this._maximum = maximum;
        }

        public PropertySheet CreatePropertySheet()
        {
            var group = new PropertyGroup("amounts", "Amounts");
            group.Entries.Add(
                PropertyEntry.Numeric("amount", "Amount", () => this.Value, value => this.Value = value, this._minimum, this._maximum));
            return new PropertySheet { Groups = { group } };
        }
    }

    [GeneratePropertySheet]
    private sealed partial class BoundedValues
    {
        [System.ComponentModel.DataAnnotations.Range(0.5, 2.5)]
        public byte? Quantity { get; set; }

        [System.ComponentModel.DataAnnotations.Range(0.25, 1.75)]
        public decimal Rate { get; set; }
    }

    [GeneratePropertySheet]
    private sealed partial class ScalarModel
    {
        public bool? Enabled { get; set; }

        public decimal? Amount { get; set; }

        public double? Ratio { get; set; }

        public ulong? Counter { get; set; }

        public int Quantity { get; set; }
    }
}
