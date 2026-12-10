// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Globalization;
using System.Numerics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class ConverterEditorTests
{
    [Fact]
    public void GeneratedConvertersUsePropertyOverridesAndCurrentCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var model = new ConvertedModel { Distance = new(1.5m), Override = new(2.5m) };
            using var sheet = PropertySheet.FromObject(model)!;
            var distance = sheet.Entries.Single(entry => entry.Id == "distance");
            var overridden = sheet.Entries.Single(entry => entry.Id == "override");
            Assert.Equal(PropertyEditorKind.Text, distance.EditorKind);
            Assert.Equal("1,5 km", distance.DisplayValue);
            Assert.Equal("2,5 units", overridden.DisplayValue);
            Assert.True(distance.TrySetText("12,75 km"));
            Assert.Equal(new Distance(12.75m), model.Distance);
            Assert.False(overridden.TrySetText("1,25 km"));
            Assert.Equal(new Distance(2.5m), model.Override);
            Assert.True(overridden.TrySetText("1,25 units"));
            Assert.Equal(new Distance(1.25m), model.Override);
            Assert.False(overridden.HasErrors);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void ClearingConvertedMixedValuesWritesNullAndCanRestoreTheOriginalSelection()
    {
        var first = new ConvertedModel();
        var second = new ConvertedModel { Optional = new(7m) };
        using var sheet = PropertySheet.FromObjects(new[] { first, second })!;
        var optional = sheet.Entries.Single(entry => entry.Id == "optional");
        PropertyEditEventArgs? edit = null;
        optional.EditCompleted += (_, args) => edit = args;
        Assert.True(optional.AllowsNull);
        Assert.True(optional.HasMixedValue);
        Assert.False(optional.TrySetText("invalid"));
        Assert.Null(first.Optional);
        Assert.Equal(new Distance(7m), second.Optional);
        Assert.Null(edit);
        Assert.True(optional.TrySetText(""));
        Assert.False(optional.HasMixedValue);
        Assert.Null(first.Optional);
        Assert.Null(second.Optional);
        Assert.True(Assert.IsType<PropertyEditEventArgs>(edit).TryUndo());
        sheet.Refresh();
        Assert.True(optional.HasMixedValue);
        Assert.Null(first.Optional);
        Assert.Equal(new Distance(7m), second.Optional);
    }

    [Fact]
    public void EverySelectedObjectsConverterMustAcceptTheTextBeforeWriting()
    {
        var first = new ConvertedModel { Distance = new(1) };
        var second = new AlternateUnitsModel { Distance = new(2) };
        using var sheet = PropertySheet.FromObjects(new object[] { first, second })!;
        var entry = Assert.Single(sheet.Entries);
        Assert.False(entry.TrySetText("3 km"));
        Assert.True(entry.HasErrors);
        Assert.True(entry.HasMixedValue);
        Assert.Equal(new Distance(1), first.Distance);
        Assert.Equal(new Distance(2), second.Distance);
    }

    [Fact]
    public void ExclusiveStandardValuesUseTypedChoicesIncludingNull()
    {
        var model = new ConvertedModel { Choice = new(2) };
        using var sheet = PropertySheet.FromObject(model)!;
        var choice = sheet.Entries.Single(entry => entry.Id == "choice");
        Assert.Equal(PropertyEditorKind.Choice, choice.EditorKind);
        Assert.Equal(new object?[] { null, new Distance(1), new Distance(2) }, choice.Choices.Select(option => option.Value));
        Assert.Equal("Not set", choice.Choices[0].DisplayName);
        Assert.Equal("2 km", choice.DisplayValue);
        Assert.False(choice.TrySetValue(new Distance(3)));
        Assert.Equal(new Distance(2), model.Choice);
        Assert.True(choice.TrySetValue(null));
        Assert.False(choice.HasMixedValue);
        Assert.Null(model.Choice);
    }

    [Fact]
    public void DisplayOnlyConvertersKeepTypedSettersForCustomEditors()
    {
        var model = new ConvertedModel();
        using var sheet = PropertySheet.FromObject(model)!;
        foreach (var id in new[] { "inaccessible", "unresolved", "displayOnly", "contextual" })
        {
            var entry = sheet.Entries.Single(item => item.Id == id);
            Assert.Equal(PropertyEditorKind.ReadOnly, entry.EditorKind);
            Assert.False(entry.IsReadOnly);
            Assert.False(entry.TrySetText("12"));
            Assert.True(entry.TrySetValue(12));
        }

        Assert.All(new[] { model.Inaccessible, model.Unresolved, model.DisplayOnly, model.Contextual }, value => Assert.Equal(12, value));
        var getterOnly = sheet.Entries.Single(item => item.Id == "getterOnly");
        Assert.True(getterOnly.IsReadOnly);
        Assert.Equal(PropertyEditorKind.ReadOnly, getterOnly.EditorKind);
        Assert.False(getterOnly.TrySetValue(new Distance(12)));
        Assert.Equal("5 km", getterOnly.DisplayValue);
    }

    [Fact]
    public void AnAttributedConverterPreservesGeneratedChildrenAndTheirWriteback()
    {
        var model = new ConvertedModel { Offset = Vector3.One };
        using var sheet = PropertySheet.FromObject(model)!;
        var parent = sheet.Entries.Single(entry => entry.Id == "offset");
        Assert.True(parent.TrySetText("default"));
        Assert.Equal(Vector3.Zero, model.Offset);
        Assert.Equal("default", parent.TextValue);
        var x = parent.Children.Single(child => child.Id == "offset.X");
        Assert.Equal(0d, x.NumberValue);
        Assert.True(x.TrySetValue(5d));
        Assert.Equal(new Vector3(5, 0, 0), model.Offset);

        var fallback = sheet.Entries.Single(entry => entry.Id == "fallback");
        Assert.Equal(PropertyEditorKind.ReadOnly, fallback.EditorKind);
        Assert.True(fallback.Children.Single(child => child.Id == "fallback.X").TrySetValue(7d));
        Assert.Equal(new Vector3(7, 0, 0), model.Fallback);
    }

    [Fact]
    public void FrameworkConvertersRoundTripTypedValuesAndPreserveTheNullableDatePicker()
    {
        var model = new FrameworkModel();
        using var sheet = PropertySheet.FromObject(model)!;
        var guid = Guid.NewGuid();
        Assert.True(sheet.Entries.Single(item => item.Id == "id").TrySetText(guid.ToString()));
        Assert.Equal(guid, model.Id);
        var duration = sheet.Entries.Single(item => item.Id == "duration");
        Assert.True(duration.TrySetText("01:02:03"));
        Assert.Equal(new TimeSpan(1, 2, 3), model.Duration);
        Assert.True(duration.TrySetText(""));
        Assert.Null(model.Duration);
        Assert.Equal(PropertyEditorKind.Text, sheet.Entries.Single(item => item.Id == "timestamp").EditorKind);
        Assert.Equal(PropertyEditorKind.Date, sheet.Entries.Single(item => item.Id == "date").EditorKind);
    }

    [GeneratePropertySheet]
    private sealed partial class AlternateUnitsModel
    {
        [TypeConverter(typeof(UnitsConverter))]
        public Distance Distance { get; set; }
    }

    [TypeConverter(typeof(DistanceConverter))]
    private readonly record struct Distance(decimal Amount);

    private class DistanceConverter : TypeConverter
    {
        protected virtual string Suffix => " km";

        public DistanceConverter(Type target)
        {
            if (target != typeof(Distance))
            {
                throw new ArgumentException("Expected the underlying distance type.", nameof(target));
            }
        }

        public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        {
            return sourceType == typeof(string);
        }

        public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType)
        {
            return destinationType == typeof(string);
        }

        public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
        {
            if (value is string text && text.EndsWith(this.Suffix, StringComparison.Ordinal))
            {
                return new Distance(decimal.Parse(text[..^this.Suffix.Length], culture));
            }

            throw new FormatException("Expected a distance.");
        }

        public override object ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
        {
            return value is Distance distance && destinationType == typeof(string)
                ? distance.Amount.ToString(culture) + this.Suffix
                : throw new NotSupportedException();
        }
    }

    private sealed class UnitsConverter() : DistanceConverter(typeof(Distance))
    {
        protected override string Suffix => " units";
    }

    private sealed class DistanceOptionsConverter() : DistanceConverter(typeof(Distance))
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext? context)
        {
            return true;
        }

        public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context)
        {
            return true;
        }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context)
        {
            return new(new[] { new Distance(1), new Distance(2) });
        }
    }

    private sealed class PrivateConstructorConverter : TypeConverter
    {
        private PrivateConstructorConverter() { }
    }

    private sealed class ContextualConverter : TypeConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext? context)
        {
            return context is not null ? true : throw new InvalidOperationException("A context is required.");
        }
    }

    [GeneratePropertySheet]
    private sealed partial class ConvertedModel
    {
        [TypeConverter(typeof(DefaultValueConverter<Vector3>))]
        public Vector3 Offset { get; set; }

        [TypeConverter("Unresolved.Converter")]
        public Vector3 Fallback { get; set; }

        public Distance Distance { get; set; }

        [TypeConverter(typeof(UnitsConverter))]
        public Distance Override { get; set; }

        public Distance? Optional { get; set; }

        [TypeConverter(typeof(DistanceOptionsConverter))]
        public Distance? Choice { get; set; }

        [TypeConverter(typeof(PrivateConstructorConverter))]
        public int Inaccessible { get; set; }

        [TypeConverter("Unresolved.Converter")]
        public int Unresolved { get; set; }

        [TypeConverter(typeof(TypeConverter))] public int DisplayOnly { get; set; }

        [TypeConverter(typeof(ContextualConverter))]
        public int Contextual { get; set; }

        public Distance GetterOnly => new(5);
    }

    private sealed class DefaultValueConverter<T> : TypeConverter
        where T : struct
    {
        public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        {
            return sourceType == typeof(string);
        }

        public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
        {
            return Equals(value, "default") ? default(T) : throw new FormatException();
        }

        public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
        {
            return Equals(value, default(T)) && destinationType == typeof(string)
                ? "default"
                : base.ConvertTo(context, culture, value, destinationType);
        }
    }

    [GeneratePropertySheet]
    private sealed partial class FrameworkModel
    {
        public Guid Id { get; set; }

        public TimeSpan? Duration { get; set; }

        public DateTimeOffset Timestamp { get; set; }

        public DateTimeOffset? Date { get; set; }
    }
}
