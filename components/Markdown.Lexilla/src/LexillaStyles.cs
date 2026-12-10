// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

// Style indices and themes follow WinUIEdit's CodeEditorHandler.SyntaxHighlighting.cpp.
internal static class LexillaStyles
{
    private static readonly MarkdownCodeStyle Comment = Style("Comment", 0x008000, 0x6A9955);
    private static readonly MarkdownCodeStyle ConstantCharacter = Style("ConstantCharacter", 0x0000FF, 0x569CD6);
    private static readonly MarkdownCodeStyle ConstantCharacterEscape = Style("ConstantCharacterEscape", 0xEE0000, 0xD7BA7D);
    private static readonly MarkdownCodeStyle ConstantLanguage = Style("ConstantLanguage", 0x0000FF, 0x569CD6);
    private static readonly MarkdownCodeStyle ConstantNumeric = Style("ConstantNumeric", 0x098658, 0xB5CEA8);
    private static readonly MarkdownCodeStyle Default = Style("Default", 0x000000, 0xD4D4D4);
    private static readonly MarkdownCodeStyle EntityNameTag = Style("EntityNameTag", 0x800000, 0x569CD6);
    private static readonly MarkdownCodeStyle EntityNameType = Style("EntityNameType", 0x267F99, 0x4EC9B0);
    private static readonly MarkdownCodeStyle EntityOtherAttributeName = Style("EntityOtherAttributeName", 0xE50000, 0x9CDCFE);
    private static readonly MarkdownCodeStyle Invalid = Style("Invalid", 0xCD3131, 0xF44747);
    private static readonly MarkdownCodeStyle Keyword = Style("Keyword", 0x0000FF, 0x569CD6);
    private static readonly MarkdownCodeStyle KeywordControl = Style("KeywordControl", 0xAF00DB, 0xC586C0);
    private static readonly MarkdownCodeStyle KeywordOperator = Style("KeywordOperator", 0x000000, 0xD4D4D4);
    private static readonly MarkdownCodeStyle KeywordOtherUnit = Style("KeywordOtherUnit", 0x098658, 0xB5CEA8);
    private static readonly MarkdownCodeStyle MarkupDoublestring = Style("MarkupDoublestring", 0x0000FF, 0xCE9178);
    private static readonly MarkdownCodeStyle MarkupSgmlDoublestring = Style("MarkupSgmlDoublestring", 0x0000FF, 0xCE9178);
    private static readonly MarkdownCodeStyle MarkupSinglestring = Style("MarkupSinglestring", 0x0000FF, 0xCE9178);
    private static readonly MarkdownCodeStyle MarkupValue = Style("MarkupValue", 0x0000FF, 0xCE9178);
    private static readonly MarkdownCodeStyle MetaPreprocessor = Style("MetaPreprocessor", 0x808080, 0x9B9B9B);
    private static readonly MarkdownCodeStyle PunctuationDefinitionTag = Style("PunctuationDefinitionTag", 0x800000, 0x808080);
    private static readonly MarkdownCodeStyle String = Style("String", 0xA31515, 0xCE9178);
    private static readonly MarkdownCodeStyle StringRegexp = Style("StringRegexp", 0x811F3F, 0xD16969);
    private static readonly MarkdownCodeStyle SupportTypePropertyNameJson = Style("SupportTypePropertyNameJson", 0x0451A5, 0x9CDCFE);
    private static readonly MarkdownCodeStyle TaskMarker = Style("Comment", 0x008000, 0x6A9955, task: true);
    private static readonly MarkdownCodeStyle Uri = Style("Uri", 0xA31515, 0xCE9178, underline: true);
    private static readonly MarkdownCodeStyle Variable = Style("Variable", 0x001080, 0x9CDCFE);
    private static readonly MarkdownCodeStyle YamlKey = Style("YamlKey", 0x0451A5, 0x569CD6);

    private static MarkdownCodeStyle Style(string name, uint light, uint dark, bool task = false, bool underline = false)
    {
        return new("Code" + name + "Foreground", Rgb(light), Rgb(dark), task, task, underline);
    }

    private static Color Rgb(uint value)
    {
        return Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    internal static MarkdownCodeStyle CFamily(byte index, bool colorIdentifiers = true)
    {
        return index switch
        {
            1 or 2 or 3 or 15 or 18 or 23 or 24 => Comment,
            4 or 8 => ConstantNumeric,
            5 or 17 => Keyword,
            6 or 7 or 12 or 13 or 20 or 21 or 22 => String,
            9 => MetaPreprocessor,
            10 => KeywordOperator,
            11 when colorIdentifiers => Variable,
            14 => StringRegexp,
            16 => KeywordControl,
            19 => EntityNameType,
            25 => KeywordOtherUnit,
            26 => TaskMarker,
            27 => ConstantCharacterEscape,
            _ => Default,
        };
    }

    internal static MarkdownCodeStyle Json(byte index)
    {
        return index switch
        {
            1 => ConstantNumeric,
            2 or 3 or 10 => String,
            4 => SupportTypePropertyNameJson,
            5 => ConstantCharacterEscape,
            6 or 7 => Comment,
            8 => KeywordOperator,
            9 => Uri,
            11 => ConstantLanguage,
            12 => KeywordControl,
            13 => Invalid,
            _ => Default,
        };
    }

    internal static MarkdownCodeStyle Markup(byte index, bool html)
    {
        return index switch
        {
            1 or 2 or 22 => EntityNameTag,
            3 or 4 or 23 => EntityOtherAttributeName,
            5 => ConstantNumeric,
            6 => MarkupDoublestring,
            7 => MarkupSinglestring,
            9 or 29 => Comment,
            10 => ConstantCharacter,
            11 or 12 or 13 or 21 => PunctuationDefinitionTag,
            17 => String,
            19 when html => MarkupValue,
            24 => MarkupSgmlDoublestring,
            42 or 43 or 44 when html => Comment,
            45 when html => ConstantNumeric,
            46 when html => Variable,
            47 when html => Keyword,
            48 or 49 or 51 when html => String,
            50 when html => KeywordOperator,
            52 when html => StringRegexp,
            54 when html => KeywordControl,
            _ => Default,
        };
    }

    internal static MarkdownCodeStyle Yaml(byte index)
    {
        return index switch
        {
            0 or 7 => String,
            1 => Comment,
            2 => YamlKey,
            3 => ConstantLanguage,
            4 => ConstantNumeric,
            5 => Variable,
            8 => Invalid,
            _ => Default,
        };
    }
}
