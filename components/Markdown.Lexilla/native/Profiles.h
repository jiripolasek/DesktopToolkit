// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

#pragma once

// Keep WinUIEdit's keyword lists verbatim, including adjacent string boundaries.
namespace Profiles
{
constexpr char CppWords0[] =
    "alignas alignof and and_eq asm audit auto axiom bitand bitor bool "
    "char char8_t char16_t char32_t class compl concept "
    "const consteval constexpr const_cast "
    "decltype default delete double dynamic_cast enum explicit export extern false final float "
    "friend import inline int long module mutable namespace new noexcept not not_eq nullptr "
    "operator or or_eq override private protected public "
    "register reinterpret_cast requires "
    "short signed sizeof static static_assert static_cast struct "
    "template this thread_local true typedef typeid typename union unsigned using "
    "virtual void volatile wchar_t xor xor_eq";
constexpr char CppWords1[] =
    "break case catch co_await co_return co_yield continue do else for goto if return switch throw try while";
constexpr char CppWords2[] =
    "a addindex addtogroup anchor arg attention"
    "author b brief bug c class code date def defgroup deprecated dontinclude"
    "e em endcode endhtmlonly endif endlatexonly endlink endverbatim enum example exception"
    "f$ f[ f] file fn hideinitializer htmlinclude htmlonly"
    "if image include ingroup internal invariant interface latexonly li line link"
    "mainpage name namespace nosubgrouping note overload"
    "p page par param param[in] param[out]"
    "post pre ref relates remarks return retval"
    "sa section see showinitializer since skip skipline struct subsection"
    "test throw throws todo typedef union until"
    "var verbatim verbinclude version warning weakgroup $ @ \\ & < > # { }";
constexpr char CSharpWords0[] =
    "abstract as ascending async await base bool by byte char checked "
    "class const decimal default delegate descending double enum "
    "equals event explicit extern false fixed float from get group "
    "implicit in int interface internal into is join lock let long nameof namespace new nint null "
    "object on operator orderby out override params partial private protected public "
    "readonly ref sbyte sealed select set short sizeof stackalloc static "
    "string struct this true typeof uint ulong"
    "unchecked unsafe ushort var virtual void volatile where";
constexpr char CSharpWords1[] =
    "break case catch continue do else finally for foreach goto if return switch throw try using while yield";
constexpr char CSharpWords2[] =
    "c code example exception include list para param paramref permission remarks returns see seealso summary typeparam typeparamref value";
constexpr char JavaScriptWords1[] =
    "class const debugger delete export extends false function in instanceof "
    "new null super this true typeof var void let static enum implements "
    "interface private protected public arguments async get of set Infinity NaN undefined";
constexpr char JavaScriptWords2[] =
    "break case catch continue default do else finally for if import return "
    "switch throw try while with yield await package as from";
constexpr char JsonWords0[] =
    "false true null";
constexpr char JsonWords1[] =
    "@id @context @type @value @language @container @list @set @reverse @index @base @vocab @graph";
constexpr char YamlWords0[] =
    "true True TRUE false False FALSE yes Yes YES no No NO null Null NULL";
constexpr char TaskWords[] = "todo toDo Todo ToDo TODO fixme fixMe Fixme FixMe FIXME";
}
