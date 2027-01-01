#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <wrl.h>
#include <memory>
#include <string>
#include "CommandLanguage.h"

using namespace Microsoft::WRL;
extern "C" IMAGE_DOS_HEADER __ImageBase;

namespace
{
    // Resolve the editor next to this DLL, even when hosted by a COM surrogate.
    HRESULT EditorPath(std::wstring& path)
    {
        path.resize(32768);
        DWORD length = GetModuleFileNameW(reinterpret_cast<HMODULE>(&__ImageBase), path.data(),
                                         static_cast<DWORD>(path.size()));
        if (!length || length == path.size()) return HRESULT_FROM_WIN32(GetLastError());
        path.resize(length);
        path.resize(path.find_last_of(L'\\') + 1);
        path += EditorExecutable;
        return S_OK;
    }

    HRESULT Launch(const std::wstring& editor, std::wstring& command)
    {
        STARTUPINFOW startup = {};
        startup.cb = sizeof(startup);
        PROCESS_INFORMATION process = {};
        if (!CreateProcessW(editor.c_str(), command.data(), nullptr, nullptr, FALSE, 0,
                            nullptr, nullptr, &startup, &process))
            return HRESULT_FROM_WIN32(GetLastError());

        CloseHandle(process.hThread);
        CloseHandle(process.hProcess);
        return S_OK;
    }
}

class __declspec(uuid(COMMAND_CLSID)) EditCommand final :
    public RuntimeClass<RuntimeClassFlags<ClassicCom>, IExplorerCommand>
{
public:
    IFACEMETHODIMP GetTitle(IShellItemArray*, PWSTR* title) override
    {
        return SHStrDupW(CommandTitle(), title);
    }

    IFACEMETHODIMP GetIcon(IShellItemArray*, PWSTR* icon) override
    {
        *icon = nullptr;
        try
        {
            std::wstring editor;
            HRESULT hr = EditorPath(editor);
            if (FAILED(hr)) return hr;
            return SHStrDupW((editor + L",0").c_str(), icon);
        }
        catch (const std::bad_alloc&) { return E_OUTOFMEMORY; }
    }

    IFACEMETHODIMP GetToolTip(IShellItemArray*, PWSTR* tooltip) override
    {
        *tooltip = nullptr;
        return E_NOTIMPL;
    }

    IFACEMETHODIMP GetCanonicalName(GUID* name) override
    {
        *name = __uuidof(EditCommand);
        return S_OK;
    }

    IFACEMETHODIMP GetState(IShellItemArray* items, BOOL, EXPCMDSTATE* state) override
    {
        // The manifest limits this command to files. Avoid disk I/O while Explorer builds the menu.
        DWORD count = 0;
        *state = items && SUCCEEDED(items->GetCount(&count)) && count ? ECS_ENABLED : ECS_HIDDEN;
        return S_OK;
    }

    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx*) override
    {
        if (!items) return E_INVALIDARG;
        DWORD count = 0;
        HRESULT hr = items->GetCount(&count);
        if (FAILED(hr)) return hr;
        if (!count) return E_INVALIDARG;
        try
        {
            std::wstring editor;
            hr = EditorPath(editor);
            if (FAILED(hr)) return hr;
            const std::wstring prefix = L"\"" + editor + L"\"";
            std::wstring command = prefix;
            for (DWORD i = 0; i < count; ++i)
            {
                ComPtr<IShellItem> item;
                hr = items->GetItemAt(i, &item);
                if (FAILED(hr)) return hr;
                PWSTR rawPath = nullptr;
                hr = item->GetDisplayName(SIGDN_FILESYSPATH, &rawPath);
                if (FAILED(hr)) return hr;
                std::unique_ptr<wchar_t, decltype(&CoTaskMemFree)> path(rawPath, CoTaskMemFree);
                if (!rawPath || !*rawPath || wcschr(rawPath, L'"')) return E_INVALIDARG;

                // Batch long selections within CreateProcessW's limit, including its terminating null.
                constexpr size_t maxLength = 32766;
                const size_t extra = wcslen(rawPath) + 3;
                if (prefix.size() + extra > maxLength) return HRESULT_FROM_WIN32(ERROR_FILENAME_EXCED_RANGE);
                if (command.size() + extra > maxLength)
                {
                    hr = Launch(editor, command);
                    if (FAILED(hr)) return hr;
                    command = prefix;
                }
                command.append(L" \"").append(rawPath).append(L"\"");
            }
            return Launch(editor, command);
        }
        catch (const std::bad_alloc&) { return E_OUTOFMEMORY; }
    }

    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override
    {
        *flags = ECF_DEFAULT;
        return S_OK;
    }

    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** commands) override
    {
        *commands = nullptr;
        return E_NOTIMPL;
    }
};

CoCreatableClass(EditCommand);

STDAPI DllGetClassObject(REFCLSID clsid, REFIID iid, void** object)
{
    return Module<InProc>::GetModule().GetClassObject(clsid, iid, object);
}

STDAPI DllCanUnloadNow()
{
    return Module<InProc>::GetModule().Terminate() ? S_OK : S_FALSE;
}
