// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.ObjectModel;
using System.ComponentModel;

namespace JPSoftworks.DesktopToolkit.PropertyEditing.Tests;

public class ObjectDescriptorTests
{
    [Fact]
    public void ExternalDescriptorEditsTheOriginalUriBuilder()
    {
        var endpoint = new UriBuilder("https", "example.org", 443);
        var descriptor = new EndpointDescriptor();
        using var sheet = PropertySheet.FromObject(endpoint, [descriptor])!;
        using var otherSheet = PropertySheet.FromObjects(new[] { endpoint, endpoint }, [descriptor])!;
        var port = Assert.Single(sheet.Entries);
        var otherPort = Assert.Single(otherSheet.Entries);
        Assert.NotSame(port, otherPort);
        Assert.False(otherPort.IsMultipleSelection);
        Assert.False(port.TrySetValue(65536));
        Assert.Equal(443, endpoint.Port);
        Assert.True(port.TrySetText("8443"));
        Assert.Equal(8443, endpoint.Port);
        otherSheet.Refresh();
        Assert.Equal(8443, otherPort.Value);
        Assert.Null(PropertySheet.FromObject(endpoint));
    }

    [Fact]
    public void FirstMatchingDescriptorOverridesTheModelsOwnSheet()
    {
        var model = new Preferences();
        var byInterface = PropertyObjectDescriptor.Create<INotifyPropertyChanged>(_ => new() { ViewKey = "interface" });
        var byType = PropertyObjectDescriptor.Create<Preferences>(_ => new() { ViewKey = "type" });
        using var generalFirst = PropertySheet.FromObject(model, [byInterface, byType])!;
        using var specificFirst = PropertySheet.FromObject(model, [new EndpointDescriptor(), byType, byInterface])!;
        using var fallback = PropertySheet.FromObject(model, [new EndpointDescriptor()])!;
        Assert.Equal("interface", generalFirst.ViewKey);
        Assert.Equal("type", specificFirst.ViewKey);
        Assert.Equal("model", fallback.ViewKey);
        Assert.Equal("enabled", Assert.Single(fallback.Entries).Id);
    }

    [Fact]
    public void MixedSourcesKeepNullDistinctAndUndoEachOriginalValue()
    {
        var external = new ObservableCollection<bool?> { null };
        var own = new Preferences { Enabled = false };
        var descriptor = PropertyObjectDescriptor.Create<ObservableCollection<bool?>>(items =>
        {
            var result = Settings(() => items[0], value => items[0] = value);
            result.Groups[0].Entries.Add(PropertyEntry.Create("count", "Count", () => items.Count));
            return result;
        });
        using var sheet = PropertySheet.FromObjects(new object[] { external, own, external }, [descriptor])!;
        var enabled = Assert.Single(sheet.Entries);
        Assert.Equal("enabled", enabled.Id);
        Assert.True(enabled.HasMixedValue);
        PropertyEditEventArgs? edit = null;
        enabled.EditCompleted += (_, change) => edit = change;
        Assert.True(enabled.TrySetValue(true));
        Assert.True(external[0]);
        Assert.True(own.Enabled);
        Assert.NotNull(edit);
        Assert.Equal(2, edit.Changes.Count);
        Assert.True(edit.TryUndo());
        Assert.Null(external[0]);
        Assert.False(own.Enabled);
        Assert.True(enabled.HasMixedValue);
        own.Enabled = null;
        Assert.False(enabled.HasMixedValue);
        Assert.Equal("Not set", enabled.DisplayValue);
        external[0] = true;
        Assert.True(enabled.HasMixedValue);
        sheet.Dispose();
        Assert.Equal(0, own.ObserverCount);
        external[0] = null;
        Assert.True(enabled.HasMixedValue);
    }

    [Fact]
    public void UnsupportedSelectionsDoNotCreatePartialSheets()
    {
        var count = 0;
        var descriptor = PropertyObjectDescriptor.Create<UriBuilder>(_ =>
        {
            count++;
            return new();
        });
        var endpoint = new UriBuilder();
        Assert.Null(PropertySheet.FromObject(null, [descriptor]));
        Assert.Null(PropertySheet.FromObjects(Array.Empty<object>(), [descriptor]));
        Assert.Null(PropertySheet.FromObjects(new object?[] { endpoint, null }, [descriptor]));
        Assert.Null(PropertySheet.FromObjects(new object[] { endpoint, new object() }, [descriptor]));
        Assert.Equal(0, count);
    }

    [Fact]
    public void FailingDescriptorReleasesEarlierSelectionObservers()
    {
        var model = new Preferences();
        var fails = PropertyObjectDescriptor.Create<UriBuilder>(_ => throw new InvalidOperationException("invalid descriptor"));
        Assert.Throws<InvalidOperationException>(() => PropertySheet.FromObjects(new object[] { model, new UriBuilder() }, [fails]));
        Assert.Equal(0, model.ObserverCount);
    }

    private static PropertySheet Settings(Func<bool?> get, Action<bool?> set)
    {
        var group = new PropertyGroup("general", "General");
        group.Entries.Add(PropertyEntry.NullableToggle("enabled", "Enabled", get, set));
        return new() { Groups = { group } };
    }

    private sealed class EndpointDescriptor : PropertyObjectDescriptor<UriBuilder>
    {
        protected override PropertySheet CreatePropertySheet(UriBuilder endpoint)
        {
            var group = new PropertyGroup("endpoint", "Endpoint");
            group.Entries.Add(
                PropertyEntry.Numeric("port", "Port", () => endpoint.Port, value => endpoint.Port = value, minimum: 1, maximum: 65535));
            return new() { Groups = { group } };
        }
    }

    private sealed class Preferences : IPropertySheetSource, INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? _changed;

        public int ObserverCount => this._changed?.GetInvocationList().Length ?? 0;

        public bool? Enabled
        {
            get;
            set
            {
                field = value;
                this._changed?.Invoke(this, new(nameof(this.Enabled)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged
        {
            add => this._changed += value;
            remove => this._changed -= value;
        }

        public PropertySheet CreatePropertySheet()
        {
            var sheet = Settings(() => this.Enabled, value => this.Enabled = value);
            sheet.ViewKey = "model";
            return sheet;
        }
    }
}
