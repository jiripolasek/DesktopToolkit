// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public partial class FlagsEditorTests
{
    [Flags]
    public enum Access : ulong { None = 0, Read = 1, ReadAlias = Read, Write = 2, ReadWrite = Read | Write, High = 1UL << 63 }

    [Fact]
    public void GeneratedFlagsExposeDeclaredMasksOnceAndKeepNullableType()
    {
        using var sheet = PropertySheet.FromObject(new FlagModel())!;
        var required = sheet.Entries.Single(e => e.Id == "required");
        var optional = sheet.Entries.Single(e => e.Id == "optional");
        Assert.Equal(PropertyEditorKind.Flags, required.EditorKind);
        Assert.Equal(PropertyEditorKind.Flags, optional.EditorKind);
        Assert.False(required.AllowsNull);
        Assert.True(optional.AllowsNull);
        Assert.Equal(typeof(Access?), optional.ValueType);
        Assert.Equal(
            new[] { Access.None, Access.Read, Access.Write, Access.ReadWrite, Access.High },
            required.Choices.Select(option => Assert.IsType<Access>(option.Value)));
        Assert.False(required.TrySetValue(null));
        Assert.True(optional.TrySetValue(Access.None));
        Assert.True(optional.TrySetValue(null));
    }

    [Fact]
    public void SignedMasksKeepTheirWidthAndPreserveUnnamedBits()
    {
        var value = (SignedBits)(-124);
        var entry = PropertyEntry.Flags("bits", "Bits", () => value, next => value = next);
        Assert.Equal((SignedBits)0, entry.Choices[0].Value);
        Assert.True(entry.GetFlagState(SignedBits.Sign));
        Assert.True(entry.TrySetFlag(SignedBits.Low, true));
        Assert.Equal((SignedBits)(-123), value);
        Assert.True(entry.TrySetFlag(SignedBits.Sign, false));
        Assert.Equal((SignedBits)5, value);
        Assert.Null(entry.GetFlagState(SignedBits.All));
        Assert.True(entry.TrySetFlag(SignedBits.All, true));
        Assert.Equal(SignedBits.All, value);
        Assert.False(entry.TrySetFlag(Access.Read, false));
        Assert.Equal(SignedBits.All, value);
        Assert.True(entry.TrySetFlag((SignedBits)0, true));
        Assert.Equal((SignedBits)0, value);
    }

    [Fact]
    public void TogglingAcrossMixedFlagsPreservesOtherBitsAndUndoesAsOneEdit()
    {
        const Access unknown = (Access)(1UL << 60);
        var a = new FlagModel { Required = Access.Read | unknown };
        var b = new FlagModel { Required = Access.High };
        using var sheet = PropertySheet.FromObjects(new[] { a, b })!;
        var entry = sheet.Entries.Single(e => e.Id == "required");
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.True(entry.HasMixedValue);
        Assert.Null(entry.GetFlagState(Access.Read));
        Assert.False(entry.GetFlagState(Access.Write));
        Assert.True(entry.TrySetFlag(Access.Write, true));
        Assert.Equal(Access.ReadWrite | unknown, a.Required);
        Assert.Equal(Access.Write | Access.High, b.Required);
        Assert.True(entry.HasMixedValue);
        Assert.True(entry.GetFlagState(Access.Write));
        Assert.Null(entry.GetFlagState(Access.ReadWrite));
        var edit = Assert.Single(edits);
        Assert.Equal(2, edit.Changes.Count);
        Assert.True(edit.TryUndo());
        Assert.Equal(Access.Read | unknown, a.Required);
        Assert.Equal(Access.High, b.Required);
        Assert.True(edit.TryRedo());
        Assert.True(entry.TrySetFlag(Access.ReadWrite, false));
        Assert.Equal(unknown, a.Required);
        Assert.Equal(Access.High, b.Required);
    }

    [Fact]
    public void NullZeroAndMixedHaveDistinctEdits()
    {
        var a = new FlagModel();
        var b = new FlagModel { Optional = Access.Read };
        using var sheet = PropertySheet.FromObjects(new[] { a, b })!;
        var entry = sheet.Entries.Single(e => e.Id == "optional");
        var edits = new List<PropertyEditEventArgs>();
        entry.EditCompleted += (_, edit) => edits.Add(edit);
        Assert.True(entry.HasMixedValue);
        Assert.Null(entry.GetFlagState(Access.Read));
        Assert.True(entry.TrySetFlag(Access.Write, false));
        Assert.Null(a.Optional);
        Assert.Empty(edits);
        Assert.True(entry.TrySetFlag(Access.Write, true));
        Assert.Equal(Access.Write, a.Optional);
        Assert.Equal(Access.ReadWrite, b.Optional);
        Assert.True(Assert.Single(edits).TryUndo());
        Assert.Null(a.Optional);
        Assert.Equal(Access.Read, b.Optional);
        Assert.True(entry.TrySetValue(null));
        Assert.False(entry.HasMixedValue);
        Assert.Null(a.Optional);
        Assert.Null(b.Optional);
        Assert.False(entry.GetFlagState(Access.None));
        Assert.True(entry.TrySetFlag(Access.None, true));
        Assert.Equal(Access.None, a.Optional);
        Assert.Equal(Access.None, b.Optional);
        Assert.True(entry.GetFlagState(Access.None));
    }

    [Fact]
    public void ExternalChangesCanUpdatePerFlagConsensusWhileTheWholeValueStaysMixed()
    {
        var a = new FlagModel { Required = Access.Read };
        var b = new FlagModel { Required = Access.Write };
        using var sheet = PropertySheet.FromObjects(new[] { a, b })!;
        var entry = sheet.Entries.Single(e => e.Id == "required");
        var refreshed = false;
        entry.PropertyChanged += (_, args) => refreshed |= args.PropertyName == nameof(PropertyEntry.Value);
        Assert.Null(entry.GetFlagState(Access.Read));
        b.Required = Access.ReadWrite;
        sheet.Refresh();
        Assert.True(entry.HasMixedValue);
        Assert.True(entry.GetFlagState(Access.Read));
        Assert.True(refreshed);
    }

    [Flags]
    private enum SignedBits : sbyte { Low = 1, Sign = -128, All = -1 }

    [GeneratePropertySheet(nameof(Required), nameof(Optional))]
    public sealed partial class FlagModel
    {
        public Access Required { get; set; }

        public Access? Optional { get; set; }
    }
}
