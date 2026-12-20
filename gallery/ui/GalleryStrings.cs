// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;

namespace JPSoftworks.DesktopToolkit.Gallery.UI;

public sealed class GalleryStrings
{
    private readonly ResourceMap _map;
    private readonly ResourceContext _english;

    internal static GalleryStrings Shared { get; } = new("JPSoftworks.DesktopToolkit.Gallery.UI/Resources");

    public GalleryStrings(string name)
    {
        var manager = new ResourceManager();
        this._map = manager.MainResourceMap.GetSubtree(name);
        this._english = manager.CreateResourceContext();
        this._english.QualifierValues["Language"] = "en-US";
    }

    public string English(string key)
    {
        return this._map.GetValue(key.Replace('.', '/'), this._english).ValueAsString;
    }

    public string Get(string key)
    {
        var value = this._map.TryGetValue(key.Replace('.', '/'))?.ValueAsString;
        return string.IsNullOrWhiteSpace(value) ? this.English(key) : value;
    }

    public string Format(string key, string value)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, this.Get(key), value);
        }
        catch (FormatException)
        {
            return string.Format(CultureInfo.CurrentCulture, this.English(key), value);
        }
    }
}
