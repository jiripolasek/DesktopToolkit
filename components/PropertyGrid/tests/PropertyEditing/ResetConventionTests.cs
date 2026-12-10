// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Diagnostics;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class ResetConventionTests
{
    [Fact]
    public void GeneratedPrivateHooksUseTheCurrentModelDefault()
    {
        var model = new Options { Recommended = 8, Size = 8 };
        using var sheet = PropertySheet.FromObject(model)!;
        var entry = sheet.Entries.Single(item => item.Id == "size");
        Assert.True(entry.SupportsReset);
        Assert.False(entry.ShouldSerialize());
        Assert.False(entry.CanReset);

        model.Recommended = 12;
        sheet.Refresh();
        Assert.True(entry.ShouldSerialize());
        Assert.True(entry.CanReset);
        Assert.True(entry.Reset());
        Assert.Equal(12, model.Size);
        Assert.Equal(12, entry.Value);
        Assert.False(entry.ShouldSerialize());
        Assert.False(entry.Reset());
    }

    [Fact]
    public void ResetAndShouldSerializeConventionsCanBeUsedIndependently()
    {
        var model = new Options { ResetOnly = 9, PredicateOnly = 7 };
        using var sheet = PropertySheet.FromObject(model)!;
        var resetOnly = sheet.Entries.Single(item => item.Id == "resetOnly");
        Assert.True(resetOnly.CanReset);
        Assert.True(resetOnly.Reset());
        Assert.Equal(4, model.ResetOnly);

        var predicateOnly = sheet.Entries.Single(item => item.Id == "predicateOnly");
        Assert.False(predicateOnly.SupportsReset);
        Assert.False(predicateOnly.CanReset);
        Assert.False(predicateOnly.ShouldSerialize());
        Assert.True(predicateOnly.TrySetValue(8));
        Assert.True(predicateOnly.ShouldSerialize());
        Assert.False(predicateOnly.Reset());
        Assert.Equal(8, model.PredicateOnly);

        foreach (var entry in sheet.Entries.Where(item => item.Id is "readOnly" or "getterOnly"))
        {
            Assert.True(entry.IsReadOnly);
            Assert.False(entry.CanReset);
            Assert.False(entry.Reset());
        }

        Assert.Equal(11, model.ReadOnly);
        Assert.Equal(13, model.GetterOnly);
    }

    [Fact]
    public void DeclaredDefaultTakesPrecedenceOverConventionMethods()
    {
        var model = new Options { Attributed = 9 };
        using var sheet = PropertySheet.FromObject(model)!;
        var entry = sheet.Entries.Single(item => item.Id == "attributed");
        Assert.True(entry.HasDefaultValue);
        Assert.True(entry.ShouldSerialize());
        Assert.True(entry.Reset());
        Assert.Equal(3, model.Attributed);
        Assert.False(entry.ShouldSerialize());
        Assert.False(entry.CanReset);
    }

    [Fact]
    public void InheritedConventionsPreserveVirtualDispatchAndResolveOverloads()
    {
        var model = new CustomScale { Scale = 4, Offset = 9 };
        using var sheet = PropertySheet.FromObject(model)!;
        var scale = sheet.Entries.Single(item => item.Id == "scale");
        Assert.True(scale.Reset());
        Assert.Equal(6, model.Scale);
        Assert.False(scale.ShouldSerialize());
        var offset = sheet.Entries.Single(item => item.Id == "offset");
        Assert.True(offset.Reset());
        Assert.Equal(8, model.Offset);
        Assert.False(offset.CanReset);
    }

    [Fact]
    public void InvalidOrHiddenMethodsDoNotCreateResetActions()
    {
        using var sheet = PropertySheet.FromObject(new InvalidHooks())!;
        Assert.NotEmpty(sheet.Entries);
        Assert.All(
            sheet.Entries, entry =>
            {
                Assert.False(entry.SupportsReset, entry.Id);
                Assert.False(entry.Reset());
            });
    }

    [GeneratePropertySheet(
        nameof(Size), nameof(ResetOnly), nameof(PredicateOnly), nameof(ReadOnly), nameof(GetterOnly), nameof(Attributed))]
    private sealed partial class Options
    {
        public int Recommended { get; set; }

        public int Size { get; set; }

        public int ResetOnly { get; set; }

        public int PredicateOnly { get; set; }

        [ReadOnly(true)] public int ReadOnly { get; set; } = 11;

        public int GetterOnly => 13;

        [DefaultValue(3)] public int Attributed { get; set; }

        private void ResetSize()
        {
            this.Size = this.Recommended;
        }

        private bool ShouldSerializeSize()
        {
            return this.Size != this.Recommended;
        }

        private void ResetResetOnly()
        {
            this.ResetOnly = 4;
        }

        private int ShouldSerializeResetOnly()
        {
            return 0;
        }

        private bool ShouldSerializePredicateOnly()
        {
            return this.PredicateOnly == 8;
        }

        private void ResetReadOnly()
        {
            this.ReadOnly = 0;
        }

        private void ResetGetterOnly()
        {
            throw new InvalidOperationException();
        }

        private void ResetAttributed()
        {
            this.Attributed = 99;
        }

        private bool ShouldSerializeAttributed()
        {
            return false;
        }
    }

    private class ScaleBase
    {
        public int Scale { get; set; }

        public int Offset { get; set; }

        protected virtual void ResetScale()
        {
            this.Scale = 2;
        }

        protected bool ShouldSerializeScale()
        {
            return this.Scale != 6;
        }

        protected void ResetOffset()
        {
            this.Offset = 8;
        }

        protected bool ShouldSerializeOffset()
        {
            return this.Offset != 8;
        }
    }

    [GeneratePropertySheet(nameof(Scale), nameof(Offset))]
    private partial class GeneratedScale : ScaleBase
    {
        private void ResetOffset(int value)
        {
            this.Offset = value;
        }

        private bool ShouldSerializeScale(int value)
        {
            return this.Scale != value;
        }
    }

    private sealed class CustomScale : GeneratedScale
    {
        protected override void ResetScale()
        {
            this.Scale = 6;
        }
    }

    private class HiddenBase
    {
        public int Hidden { get; set; }

        public int Inaccessible { get; set; }

        protected void ResetHidden()
        {
            this.Hidden = 7;
        }

        private void ResetInaccessible()
        {
            this.Inaccessible = 7;
        }
    }

    [GeneratePropertySheet]
    private sealed partial class InvalidHooks : HiddenBase
    {
        private new Action ResetHidden => () => this.Hidden = 9;

        public int StaticMethod { get; set; }

        public int Generic { get; set; }

        public int OptionalArgument { get; set; }

        public int WrongReturn { get; set; }

        public int Async { get; set; }

        public int Conditional { get; set; }

        public int Unimplemented { get; set; }

        public int ObsoleteMethod { get; set; }

        private static void ResetStaticMethod() { }

        private void ResetGeneric<T>() { }

        private void ResetOptionalArgument(int value = 0)
        {
            this.OptionalArgument = value;
        }

        private int ResetWrongReturn()
        {
            return 0;
        }

        private async void ResetAsync()
        {
            await Task.Yield();
        }

        [Conditional("DEBUG")] private void ResetConditional() { }

        partial void ResetUnimplemented();

        [Obsolete("Unavailable", true)] private void ResetObsoleteMethod() { }
    }
}
