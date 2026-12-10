// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static void GEmojiCatalog(GEmojiSharpProvider provider, string alias, string job)
    {
        Check(
            provider.Resolve(":woman_technologist:")?.Unicode == job
            && provider.Resolve(":+1:")?.Unicode == provider.Resolve(":thumbsup:")?.Unicode
            && provider.Resolve(alias)?.ImageUri?.AbsoluteUri == "https://github.githubassets.com/images/icons/emoji/shipit.png"
            && provider.Resolve(":missing_xyz:") is null, "The GEmojiSharp catalog lost Unicode, artwork, synonyms or an unknown alias.");
    }
}
