// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

#pragma once

#include <algorithm>
#include <cstring>
#include <string_view>
#include <vector>
#include "ILexer.h"

// The caller pins both buffers for one synchronous pass over a UTF-8 code block.
class Document final : public Scintilla::IDocument
{
    using Position = Sci_Position;
    struct Line
    {
        Position start;
        int state = 0;
        int level = 0x400;
    };

    std::string_view text;
    char* styles;
    std::vector<Line> lines{ { 0 } };
    Position cursor = 0;
    bool failed = false;

    bool HasLine(Position line) const { return static_cast<size_t>(line) < lines.size(); }
    bool IsTrail(Position at) const { return (text[at] & 0xC0) == 0x80; }

public:
    Document(const char* bytes, int length, char* output) : text(bytes, length), styles(output)
    {
        for (Position i = 0; i < length; ++i)
        {
            if (bytes[i] == '\n' || (bytes[i] == '\r' && (i + 1 == length || bytes[i + 1] != '\n')))
                lines.push_back({ i + 1 });
        }
    }

    bool Succeeded() const { return !failed; }
    int SCI_METHOD Version() const override { return Scintilla::dvRelease4; }
    void SCI_METHOD SetErrorStatus(int status) override { failed |= status != 0; }
    Position SCI_METHOD Length() const override { return static_cast<Position>(text.size()); }
    int SCI_METHOD CodePage() const override { return 65001; }
    bool SCI_METHOD IsDBCSLeadByte(char) const override { return false; }
    const char* SCI_METHOD BufferPointer() override { return text.data(); }

    void SCI_METHOD GetCharRange(char* buffer, Position at, Position count) const override
    {
        if (at >= 0 && count > 0 && count <= Length() - at)
            std::memcpy(buffer, text.data() + at, count);
    }

    char SCI_METHOD StyleAt(Position at) const override
    {
        return at >= 0 && at < Length() ? styles[at] : 0;
    }

    Position SCI_METHOD LineFromPosition(Position at) const override
    {
        auto next = std::upper_bound(lines.begin(), lines.end(), std::max<Position>(0, at),
            [](Position pos, const Line& line) { return pos < line.start; });
        return next - lines.begin() - 1;
    }

    Position SCI_METHOD LineStart(Position line) const override
    {
        return line < 0 ? 0 : HasLine(line) ? lines[line].start : Length();
    }

    Position SCI_METHOD LineEnd(Position line) const override
    {
        if (!HasLine(line) || !HasLine(line + 1)) return Length();
        const auto end = lines[line + 1].start - 1;
        return end > lines[line].start && text[end - 1] == '\r' && text[end] == '\n' ? end - 1 : end;
    }

    int SCI_METHOD GetLineIndentation(Position line) override
    {
        int columns = 0;
        for (auto at = LineStart(line); at < Length(); ++at)
        {
            if (text[at] == ' ') ++columns;
            else if (text[at] == '\t') columns += 8 - columns % 8;
            else break;
        }
        return columns;
    }

    int SCI_METHOD GetLevel(Position line) const override { return HasLine(line) ? lines[line].level : 0x400; }
    int SCI_METHOD SetLevel(Position line, int level) override
    {
        const int previous = GetLevel(line);
        if (HasLine(line)) lines[line].level = level;
        return previous;
    }

    int SCI_METHOD GetLineState(Position line) const override { return HasLine(line) ? lines[line].state : 0; }
    int SCI_METHOD SetLineState(Position line, int value) override
    {
        const int previous = GetLineState(line);
        if (HasLine(line)) lines[line].state = value;
        return previous;
    }

    void SCI_METHOD StartStyling(Position at) override { cursor = std::clamp<Position>(at, 0, Length()); }
    bool SCI_METHOD SetStyleFor(Position count, char style) override
    {
        if (count < 0 || count > Length() - cursor) return false;
        std::memset(styles + cursor, style, count);
        cursor += count;
        return true;
    }

    bool SCI_METHOD SetStyles(Position count, const char* values) override
    {
        if (count < 0 || count > Length() - cursor) return false;
        if (count) std::memcpy(styles + cursor, values, count);
        cursor += count;
        return true;
    }

    void SCI_METHOD DecorationSetCurrentIndicator(int) override {}
    void SCI_METHOD DecorationFillRange(Position, int, Position) override {}
    void SCI_METHOD ChangeLexerState(Position, Position) override {}

    Position SCI_METHOD GetRelativePosition(Position at, Position offset) const override
    {
        if (at < 0 || at > Length()) return -1;
        while (offset > 0)
        {
            if (at == Length()) return -1;
            do { ++at; } while (at < Length() && IsTrail(at));
            --offset;
        }
        while (offset < 0)
        {
            if (at == 0) return -1;
            do { --at; } while (at && IsTrail(at));
            ++offset;
        }
        return at;
    }

    int SCI_METHOD GetCharacterAndWidth(Position at, Position* width) const override
    {
        if (width) *width = 1;
        if (at < 0 || at >= Length()) return 0;
        const auto first = static_cast<unsigned char>(text[at]);
        if (first < 0x80) return first;
        if (first < 0xC2 || first > 0xF4) return 0xFFFD;
        const int count = first < 0xE0 ? 2 : first < 0xF0 ? 3 : 4;
        int value = first & (0x7F >> count);
        for (int i = 1; i < count; ++i)
        {
            if (at + i >= Length() || !IsTrail(at + i)) return 0xFFFD;
            value = (value << 6) | (text[at + i] & 0x3F);
        }
        if (width) *width = count;
        return value;
    }
};
