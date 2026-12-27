// AeroTray.dll: lets the Aero taskbar know which icons programs put into the notification area.
//
// Programs announce their icons to the taskbar window of Explorer with a message. The Aero taskbar covers that window, so it asks Windows,
// with a documented message hook (SetWindowsHookEx), to let it read those announcements along with Explorer. The library only listens:
// it changes nothing in Explorer, answers nothing and keeps nothing. When the Aero taskbar ends, Windows takes it out again.
#include <windows.h>

#pragma section(".shared", read, write, shared)
__declspec(allocate(".shared")) volatile LONG g_receiver = 0; // window of the Aero taskbar; window handles have 32 significant bits
static HMODULE g_self;

extern "C" __declspec(dllexport) LRESULT CALLBACK TrayHook(int code, WPARAM w, LPARAM l)
{
    if (code == HC_ACTION && g_receiver)
    {
        const CWPSTRUCT* c = (const CWPSTRUCT*)l; const COPYDATASTRUCT* d = c->message == WM_COPYDATA ? (const COPYDATASTRUCT*)c->lParam : nullptr;
        // 1 is Shell_NotifyIcon. The first number is its mark. Anything else, such as messages about the edges of the screen, is not looked at.
        if (d && d->dwData == 1 && d->cbData >= 32 && d->cbData <= 4096 && d->lpData && *(const DWORD*)d->lpData == 0x34753423)
        {
            wchar_t n[20]; DWORD_PTR r;
            if (GetClassNameW(c->hwnd, n, 20) && !lstrcmpW(n, L"Shell_TrayWnd")) SendMessageTimeoutW((HWND)(LONG_PTR)g_receiver, WM_COPYDATA, c->wParam, c->lParam, SMTO_ABORTIFHUNG, 150, &r); // at once, because the program may destroy its icon right after
        }
    }
    return CallNextHookEx(nullptr, code, w, l);
}
/// Listens to the taskbar of Explorer until TrayStop, or until the calling program ends. Returns null when there is none, or Windows declines.
extern "C" __declspec(dllexport) HHOOK WINAPI TrayListen(HWND receiver)
{
    HWND t = FindWindowW(L"Shell_TrayWnd", nullptr); DWORD process = 0, thread = t ? GetWindowThreadProcessId(t, &process) : 0, shell = 0; GetWindowThreadProcessId(GetShellWindow(), &shell);
    if (!thread || !receiver || process != shell || process == GetCurrentProcessId()) return nullptr; InterlockedExchange(&g_receiver, (LONG)(LONG_PTR)receiver); return SetWindowsHookExW(WH_CALLWNDPROC, TrayHook, g_self, thread);
}
extern "C" __declspec(dllexport) void WINAPI TrayStop(HHOOK h) { InterlockedExchange(&g_receiver, 0); if (h) UnhookWindowsHookEx(h); }

BOOL WINAPI DllMain(HINSTANCE m, DWORD why, void*) { if (why == DLL_PROCESS_ATTACH) { g_self = m; DisableThreadLibraryCalls(m); } return TRUE; }
