// Run an isolated copy of the COM handler beside a stand-in editor. Its child
// process verifies the exact argv received from the real CreateProcessW call.
#include <windows.h>
#include <shlobj.h>
#include <wrl/client.h>
#include <filesystem>
#include <fstream>
#include <iostream>
#include "CommandLanguage.h"

using Microsoft::WRL::ComPtr;
using std::filesystem::path;

static void Check(bool success, const char* message)
{
    if (!success)
    {
        std::cerr << "Explorer test failed: " << message << '\n';
        std::exit(1);
    }
}

static void CheckSelection(IExplorerCommand* command, PCIDLIST_ABSOLUTE* paths, UINT count,
                           const path& receipt)
{
    ComPtr<IShellItemArray> items;
    Check(SUCCEEDED(SHCreateShellItemArrayFromIDLists(count, paths, &items)), "shell selection");
    EXPCMDSTATE state;
    Check(command->GetState(items.Get(), FALSE, &state) == S_OK && state == ECS_ENABLED, "command enabled");
    Check(command->Invoke(items.Get(), nullptr) == S_OK, "invoke command");
    for (int i = 0; i < 250 && !std::filesystem::exists(receipt); ++i) Sleep(20);
    Check(std::filesystem::exists(receipt), "editor received exact file paths");
}

int wmain(int argc, wchar_t** argv)
{
    const path editor = std::filesystem::absolute(argv[0]);
    const path dir = editor.parent_path();
    const path first = dir / L"notes & 100% \u03a9.txt";
    const path second = dir / L"file (2) \u6771\u4eac.bin";
    if (argc > 1)
    {
        if ((argc != 2 && argc != 3) || first != argv[1] || (argc == 3 && second != argv[2])) return 2;
        std::ofstream(dir / (argc == 2 ? L"single.ok" : L"multiple.ok")).put('1');
        return 0;
    }

    Check(SUCCEEDED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED)), "initialize COM");
    HMODULE dll = LoadLibraryW((dir / L"ExplorerCommand.dll").c_str());
    Check(dll != nullptr, "load DLL");
    auto getFactory = reinterpret_cast<decltype(&DllGetClassObject)>(GetProcAddress(dll, "DllGetClassObject"));
    auto canUnload = reinterpret_cast<decltype(&DllCanUnloadNow)>(GetProcAddress(dll, "DllCanUnloadNow"));
    Check(getFactory && canUnload, "COM exports");
    class __declspec(uuid(COMMAND_CLSID)) RegisteredCommand;
    {
        ComPtr<IClassFactory> factory;
        Check(getFactory(__uuidof(RegisteredCommand), IID_PPV_ARGS(&factory)) == S_OK, "manifest class ID");
        ComPtr<IExplorerCommand> command;
        Check(factory->CreateInstance(nullptr, IID_PPV_ARGS(&command)) == S_OK, "create IExplorerCommand");
        PWSTR title = nullptr, icon = nullptr;
        auto resolves = [](const wchar_t* requested, const wchar_t* expected) {
            auto actual = ResolveLabel(requested);
            auto target = FindLabel(expected);
            return actual && target && wcscmp(actual, target) == 0;
        };
        Check(resolves(L"fr-FR", L"fr") && resolves(L"es-Latn-MX", L"es-419") &&
              resolves(L"pa-PK", L"pa-Arab") && resolves(L"pa-IN", L"pa-Guru") &&
              resolves(L"zh-Hans-HK", L"zh-Hans") && resolves(L"uz_Cyrl_UZ", L"uz-Cyrl") &&
              !ResolveLabel(L"zh-JP") && !ResolveLabel(L"fr-Cyrl"), "localized shell labels");
        Check(command->GetTitle(nullptr, &title) == S_OK && wcscmp(title, CommandTitle()) == 0, "title");
        Check(command->GetIcon(nullptr, &icon) == S_OK && editor.wstring() + L",0" == icon, "editor icon");
        CoTaskMemFree(title);
        CoTaskMemFree(icon);
        EXPCMDSTATE state;
        Check(command->GetState(nullptr, FALSE, &state) == S_OK && state == ECS_HIDDEN, "empty selection");

        std::ofstream(first).put('a');
        std::ofstream(second).put('b');
        PIDLIST_ABSOLUTE a = nullptr, b = nullptr;
        Check(SUCCEEDED(SHParseDisplayName(first.c_str(), nullptr, &a, 0, nullptr)) &&
              SUCCEEDED(SHParseDisplayName(second.c_str(), nullptr, &b, 0, nullptr)), "parse file paths");
        PCIDLIST_ABSOLUTE files[] = { a, b };
        CheckSelection(command.Get(), files, 1, dir / L"single.ok");
        CheckSelection(command.Get(), files, 2, dir / L"multiple.ok");
        CoTaskMemFree(a);
        CoTaskMemFree(b);
    }
    Check(canUnload() == S_OK, "unload command");
    FreeLibrary(dll);
    CoUninitialize();
    std::cout << "PASS  Explorer COM registration contract, title, icon and file selection handoff\n";
    return 0;
}
