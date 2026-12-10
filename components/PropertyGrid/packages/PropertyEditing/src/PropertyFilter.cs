// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

namespace JPSoftworks.DesktopToolkit.PropertyEditing;

/// <summary>Matches words in captions, nested paths, descriptions, and categories.</summary>
public sealed class PropertyFilter(string query)
{
    private readonly string[] _terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .SelectMany(term => term.Split('.', StringSplitOptions.RemoveEmptyEntries)).ToArray();

    /// <summary>Tests whether the entry matches the search tokens in its category and ancestor context.</summary>
    public bool Matches(PropertyEntry entry, PropertyGroup group, PropertyEntry? parent = null)
    {
        return this.Matches(entry, group.DisplayName, parent);
    }

    internal bool Matches(PropertyEntry entry, string category, PropertyEntry? parent = null)
    {
        return this._terms.All(term =>
            Contains(entry.Id, term)
            || Contains(entry.DisplayName, term)
            || Contains(entry.Description, term)
            || Contains(category, term)
            || MatchesAncestor(parent ?? entry.Parent, term));
    }

    private static bool MatchesAncestor(PropertyEntry? parent, string term)
    {
        for (; parent is not null; parent = parent.Parent)
        {
            if (Contains(parent.DisplayName, term))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(string text, string term)
    {
        if (term.Length > 1)
        {
            return text.Contains(term, StringComparison.CurrentCultureIgnoreCase);
        }

        return text.Split([' ', '.', '/', '-', '_'], StringSplitOptions.RemoveEmptyEntries)
            .Contains(term, StringComparer.CurrentCultureIgnoreCase);
    }
}
