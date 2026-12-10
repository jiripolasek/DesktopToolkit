// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

#include <memory>
#include "Document.h"
#include "LexerModule.h"
#include "Profiles.h"

extern const Lexilla::LexerModule lmCPP, lmJSON, lmHTML, lmXML, lmYAML;

namespace
{
    const Lexilla::LexerModule* Module(std::string_view language)
    {
        if (language == "csharp" || language == "cpp" || language == "javascript") return &lmCPP;
        if (language == "json") return &lmJSON;
        if (language == "html") return &lmHTML;
        if (language == "xml") return &lmXML;
        if (language == "yaml") return &lmYAML;
        return nullptr;
    }

    void Configure(Scintilla::ILexer5& lexer, std::string_view language)
    {
        using namespace Profiles;
        if (language == "csharp" || language == "cpp")
        {
            const bool cpp = language == "cpp";
            lexer.WordListSet(0, cpp ? CppWords0 : CSharpWords0);
            lexer.WordListSet(1, cpp ? CppWords1 : CSharpWords1);
            lexer.WordListSet(2, cpp ? CppWords2 : CSharpWords2);
            lexer.WordListSet(5, TaskWords);
        }
        else if (language == "javascript")
        {
            lexer.WordListSet(0, JavaScriptWords1);
            lexer.WordListSet(1, JavaScriptWords2);
            lexer.WordListSet(5, TaskWords);
        }
        else if (language == "json")
        {
            lexer.PropertySet("lexer.json.allow.comments", "1");
            lexer.PropertySet("lexer.json.escape.sequence", "1");
            lexer.WordListSet(0, JsonWords0);
            lexer.WordListSet(1, JsonWords1);
        }
        else if (language == "html" || language == "xml")
        {
            lexer.PropertySet("winuiedit.style.tag.brackets.as.tag.end", "1");
            if (language == "html")
            {
                lexer.WordListSet(1, JavaScriptWords1);
                lexer.WordListSet(5, "ELEMENT DOCTYPE doctype ATTLIST ENTITY NOTATION");
                lexer.WordListSet(6, JavaScriptWords2);
            }
        }
        else if (language == "yaml") lexer.WordListSet(0, YamlWords0);
    }
}

// Return one style byte per input byte. Nothing borrowed survives this call.
extern "C" __declspec(dllexport) int __cdecl LexillaHighlight(
    const char* language, const char* text, int length, char* styles) noexcept
{
    if (!language || !text || length <= 0 || !styles) return 0;
    try
    {
        const auto module = Module(language);
        if (!module) return 0;
        auto release = [](Scintilla::ILexer5* value) { value->Release(); };
        std::unique_ptr<Scintilla::ILexer5, decltype(release)> lexer(module->Create(), release);
        if (!lexer) return 0;
        Configure(*lexer, language);
        Document document(text, length, styles);
        lexer->Lex(0, length, 0, &document);
        return document.Succeeded() ? 1 : 0;
    }
    catch (...)
    {
        return 0;
    }
}
