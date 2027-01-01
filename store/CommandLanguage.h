#pragma once
#include <windows.h>
#include "CommandIdentity.h"

inline const wchar_t* FindLabel(const wchar_t* tag, const wchar_t* script = nullptr,
                                 bool allowScriptDefault = true)
{
    for (const auto& entry : ShellLabels)
        if (_wcsicmp(entry.language, tag) == 0 &&
            (!script || _wcsicmp(entry.script, script) == 0) &&
            (allowScriptDefault || !entry.multiScript))
            return entry.text;
    return nullptr;
}

// Same precedence as UiLocale.Match. Explorer runs outside the editor process.
inline const wchar_t* ResolveLabel(const wchar_t* language)
{
    wchar_t tag[LOCALE_NAME_MAX_LENGTH];
    if (wcslen(language) >= ARRAYSIZE(tag)) return nullptr;
    wcscpy_s(tag, language);
    for (auto p = tag; *p; ++p) if (*p == L'_') *p = L'-';
    if (auto title = FindLabel(tag)) return title;

    auto dash = wcschr(tag, L'-');
    if (!dash) return nullptr;
    auto suffix = dash + 1;
    auto next = wcschr(suffix, L'-');
    if (next) *next = 0;
    const bool hasScript = wcslen(suffix) == 4;
    if (hasScript)
    {
        if (auto title = FindLabel(tag)) return title;
        if (next)
        {
            // e.g. es-Latn-MX must resolve via es-MX, not bare es.
            auto region = next + 1;
            if (auto end = wcschr(region, L'-')) *end = 0;
            wchar_t regional[LOCALE_NAME_MAX_LENGTH];
            *dash = 0;
            wcscpy_s(regional, tag);
            wcscat_s(regional, L"-");
            wcscat_s(regional, region);
            if (auto title = FindLabel(regional, suffix)) return title;
        }
    }
    else if (next)
    {
        if (auto title = FindLabel(tag)) return title;
    }
    *dash = 0;
    return FindLabel(tag, hasScript ? suffix : nullptr, false);
}

inline const wchar_t* CommandTitle()
{
    wchar_t languages[4096] = {};
    ULONG count = 0, size = ARRAYSIZE(languages);
    if (GetUserPreferredUILanguages(MUI_LANGUAGE_NAME, &count, languages, &size))
        for (auto tag = languages; *tag; tag += wcslen(tag) + 1)
            if (auto title = ResolveLabel(tag)) return title;
    return FindLabel(L"en-US");
}
