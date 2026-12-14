// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

#include <windows.h>
#include <uiautomation.h>
#include <wrl.h>
#include <atomic>
#include <cstdio>
#include <string_view>

using namespace Microsoft::WRL;

// Check stack arrivals, retries and restored cards from outside the WinUI process.
struct Listener final : RuntimeClass<RuntimeClassFlags<ClassicCom>, IUIAutomationNotificationEventHandler>
{
    std::atomic<int> latest{}, deferred{}, arrival{}, failure{}, updated{}, restored{}, parentRestored{};
    std::atomic<int> retainedA{}, retainedB{}, covering{}, next{}, unexpected{};

    HRESULT STDMETHODCALLTYPE HandleNotificationEvent(
        IUIAutomationElement*, NotificationKind, NotificationProcessing priority, BSTR text, BSTR activity) override
    {
        if (!text || !activity || wcscmp(activity, L"InAppNotification") != 0)
        {
            return S_OK;
        }

        const std::wstring_view message(text);
        if (message == L"Latest draft")
        {
            ++latest;
        }
        else if (message == L"Upload failed" && priority == NotificationProcessing_ImportantMostRecent)
        {
            ++deferred;
        }
        else if (message == L"Sync interrupted" && priority == NotificationProcessing_ImportantMostRecent)
        {
            ++arrival;
        }
        else if (message == L"Transfer failed" && priority == NotificationProcessing_ImportantMostRecent)
        {
            ++updated;
        }
        else if (message == L"Visible after restore" && priority == NotificationProcessing_ImportantMostRecent)
        {
            ++restored;
        }
        else if (message == L"Visible after parent restore" && priority == NotificationProcessing_ImportantMostRecent)
        {
            ++parentRestored;
        }
        else if (message == L"Queued upload\r\nTry the upload again" && priority == NotificationProcessing_ImportantMostRecent)
        {
            ++failure;
        }
        else if (message == L"Retained draft A")
        {
            ++retainedA;
        }
        else if (message == L"Retained draft B")
        {
            ++retainedB;
        }
        else if (message == L"Covering draft")
        {
            ++covering;
        }
        else if (message == L"Next draft")
        {
            ++next;
        }
        else if (message == L"Earlier draft" || message.starts_with(L"Queued upload")
            || message == L"Sync interrupted" || message == L"Upload failed" || message == L"Transfer failed"
            || message.starts_with(L"Pending transfer") || message == L"Initial notes" || message.starts_with(L"Visible after ")
            || message == L"Superseded while hidden" || message == L"Superseded under parent")
        {
            ++unexpected;
        }
        return S_OK;
    }
};

static HWND FindTestWindow(DWORD processId)
{
    HWND window = nullptr;
    while ((window = FindWindowExW(nullptr, window, nullptr, L"Notification control tests")) != nullptr)
    {
        DWORD owner = 0;
        GetWindowThreadProcessId(window, &owner);
        if (owner == processId)
        {
            return window;
        }
    }
    return nullptr;
}

static int CheckAnnouncements(DWORD processId)
{
    ComPtr<IUIAutomation5> automation;
    ComPtr<IUIAutomationElement> root;
    auto listener = Make<Listener>();
    if (!listener || FAILED(CoCreateInstance(__uuidof(CUIAutomation8), nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&automation))))
    {
        std::puts("Could not initialize UI Automation.");
        return 1;
    }

    // A cold start can expose the window before its automation provider is ready.
    HWND window = nullptr;
    HRESULT result = UIA_E_ELEMENTNOTAVAILABLE;
    const auto deadline = GetTickCount64() + 45000;
    while (GetTickCount64() < deadline)
    {
        window = FindTestWindow(processId);
        if (window)
        {
            result = automation->ElementFromHandle(window, root.ReleaseAndGetAddressOf());
            if (SUCCEEDED(result))
            {
                result = automation->AddNotificationEventHandler(root.Get(), TreeScope_Subtree, nullptr, listener.Get());
                if (SUCCEEDED(result))
                {
                    break;
                }
            }
        }
        Sleep(20);
    }
    if (FAILED(result))
    {
        std::printf("Could not register the UI Automation notification listener (0x%08lX).\n", static_cast<unsigned long>(result));
        return 1;
    }

    while (IsWindow(window))
    {
        Sleep(80);
    }
    automation->RemoveNotificationEventHandler(root.Get(), listener.Get());
    std::printf("UIA events: latest=%d deferred=%d arrival=%d failures=%d updated=%d restored=%d parentRestored=%d "
        "retainedA=%d retainedB=%d covering=%d next=%d unexpected=%d\n",
        listener->latest.load(), listener->deferred.load(), listener->arrival.load(), listener->failure.load(),
        listener->updated.load(), listener->restored.load(), listener->parentRestored.load(),
        listener->retainedA.load(), listener->retainedB.load(), listener->covering.load(), listener->next.load(), listener->unexpected.load());
    return listener->latest == 1 && listener->deferred == 1 && listener->arrival == 1 && listener->failure == 2
        && listener->updated == 1 && listener->restored == 1 && listener->parentRestored == 1
        && listener->retainedA == 1 && listener->retainedB == 1 && listener->covering == 1 && listener->next == 1
        && listener->unexpected == 0 ? 0 : 1;
}

int wmain(int argc, wchar_t** argv)
{
    if (argc != 2 || FAILED(CoInitializeEx(nullptr, COINIT_MULTITHREADED)))
    {
        return 1;
    }
    const int result = CheckAnnouncements(wcstoul(argv[1], nullptr, 10));
    CoUninitialize();
    return result;
}
