// AeroTray.dll: lets the Aero taskbar know which icons programs put into the notification area, and which shortcuts of Windows were pressed.
//
// Programs announce their icons to the taskbar window of Explorer with a message, and shortcuts such as Windows+A reach Windows' own panels as a message, too.
// The Aero taskbar stands in for those panels, so it asks Windows, with documented message hooks (SetWindowsHookEx), to let it read these two kinds of message
// along with Explorer and ShellHost. Announcements are only read. A shortcut that the Aero taskbar has asked for is handed to it, and Windows' own panel stays
// closed. All other messages, among them every ordinary key press, are not looked at. When the Aero taskbar ends, for whatever reason, Windows takes the library
// out again and everything is as before.
#include <windows.h>

#pragma section(".shared", read, write, shared)
__declspec(allocate(".shared")) volatile LONG g_receiver = 0; // window of the Aero taskbar; window handles have 32 significant bits
__declspec(allocate(".shared")) volatile LONG g_keys[8] = {}; // one bit for each key that the Aero taskbar wants together with the Windows key
static HMODULE g_self; static const UINT Pressed = WM_APP + 0x41;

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
/// A shortcut with the Windows key and one other key, without Shift, Ctrl or Alt. If the Aero taskbar cannot take it, it stays with Windows.
extern "C" __declspec(dllexport) LRESULT CALLBACK KeyHook(int code, WPARAM w, LPARAM l)
{
    MSG* m = (MSG*)l;
    if (code == HC_ACTION && w == PM_REMOVE && m->message == WM_HOTKEY && LOWORD(m->lParam) == MOD_WIN)
    {
        UINT k = HIWORD(m->lParam); HWND to = (HWND)(LONG_PTR)g_receiver; DWORD process = 0;
        if (k < 256 && (g_keys[k / 32] >> (k % 32) & 1) && to && GetWindowThreadProcessId(to, &process) && !IsHungAppWindow(to)) { AllowSetForegroundWindow(process); if (PostMessageW(to, Pressed, k, 0)) m->message = WM_NULL; }
    }
    return CallNextHookEx(nullptr, code, w, l);
}

static bool OfWindows(DWORD process, const wchar_t* file) // the program of Windows with this name, and no other
{
    wchar_t p[MAX_PATH], want[MAX_PATH]; DWORD n = MAX_PATH; bool ok = false; HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, process); if (!h) return false;
    if (QueryFullProcessImageNameW(h, 0, p, &n) && GetWindowsDirectoryW(want, MAX_PATH - 40)) { lstrcatW(want, file); ok = !lstrcmpiW(p, want); } CloseHandle(h); return ok;
}
struct Threads { DWORD explorer; DWORD id[12]; int n; void Add(DWORD t) { for (int i = 0; i < n; i++) if (id[i] == t) return; if (t && n < 12) id[n++] = t; } };
static BOOL CALLBACK Workers(HWND h, LPARAM l) { auto t = (Threads*)l; wchar_t c[20]; DWORD p = 0, thread = GetWindowThreadProcessId(h, &p); if (p == t->explorer && GetClassNameW(h, c, 20) && !lstrcmpW(c, L"WorkerW")) t->Add(thread); return TRUE; }

/// Listens to the taskbar of Explorer until TrayStop, or until the calling program ends. Returns null when there is none, or Windows declines.
extern "C" __declspec(dllexport) HHOOK WINAPI TrayListen(HWND receiver)
{
    HWND t = FindWindowW(L"Shell_TrayWnd", nullptr); DWORD process = 0, thread = t ? GetWindowThreadProcessId(t, &process) : 0, shell = 0; GetWindowThreadProcessId(GetShellWindow(), &shell);
    if (!thread || !receiver || process != shell || process == GetCurrentProcessId()) return nullptr; InterlockedExchange(&g_receiver, (LONG)(LONG_PTR)receiver); return SetWindowsHookExW(WH_CALLWNDPROC, TrayHook, g_self, thread);
}
static DWORD g_threads[16]; static int g_wake; // of the calling program: a thread lets go of this file with the first message after the last hook has gone, so each gets an empty one
static void Wake() { for (int i = 0; i < g_wake; i++) PostThreadMessageW(g_threads[i], WM_NULL, 0, 0); }
/// Takes over the shortcuts Windows+key for the keys given as 256 bits. Fills in up to "room" hooks for KeysStop and returns their number. Threads: the taskbar, the
/// workers of Explorer that wait for shortcuts, and the panel of quick settings in ShellHost. A thread without a message queue is declined by Windows and left out.
extern "C" __declspec(dllexport) int WINAPI KeysTake(HWND receiver, const LONG* keys, HHOOK* hooks, int room)
{
    Threads t{}; HWND bar = FindWindowW(L"Shell_TrayWnd", nullptr); DWORD first = bar ? GetWindowThreadProcessId(bar, &t.explorer) : 0; if (!first || !receiver || !keys || !hooks || t.explorer == GetCurrentProcessId() || !OfWindows(t.explorer, L"\\explorer.exe")) return 0;
    t.Add(first); EnumWindows(Workers, (LPARAM)&t); for (HWND h = nullptr; (h = FindWindowExW(HWND_MESSAGE, h, L"WorkerW", nullptr)) != nullptr;) Workers(h, (LPARAM)&t);
    DWORD host = 0; HWND quick = FindWindowW(L"ControlCenterWindow", nullptr); DWORD other = quick ? GetWindowThreadProcessId(quick, &host) : 0; if (other && OfWindows(host, L"\\System32\\ShellHost.exe")) t.Add(other);
    InterlockedExchange(&g_receiver, (LONG)(LONG_PTR)receiver); for (int i = 0; i < 8; i++) InterlockedExchange(&g_keys[i], keys[i]);
    int n = 0; for (int i = 0; i < t.n && n < room; i++) if (HHOOK h = SetWindowsHookExW(WH_GETMESSAGE, KeyHook, g_self, t.id[i])) { hooks[n++] = h; int k = 0; while (k < g_wake && g_threads[k] != t.id[i]) k++; if (k == g_wake && g_wake < 16) g_threads[g_wake++] = t.id[i]; } return n;
}
extern "C" __declspec(dllexport) void WINAPI KeysStop(HHOOK* hooks, int n) { for (int i = 0; i < 8; i++) InterlockedExchange(&g_keys[i], 0); for (int i = 0; i < n; i++) if (hooks[i]) UnhookWindowsHookEx(hooks[i]); Wake(); }
extern "C" __declspec(dllexport) void WINAPI TrayStop(HHOOK h) { InterlockedExchange(&g_receiver, 0); if (h) UnhookWindowsHookEx(h); Wake(); }

BOOL WINAPI DllMain(HINSTANCE m, DWORD why, void*) { if (why == DLL_PROCESS_ATTACH) { g_self = m; DisableThreadLibraryCalls(m); } return TRUE; }
