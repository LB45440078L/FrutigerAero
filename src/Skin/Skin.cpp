// AeroSkin.dll: gives the standard controls and stock icons of one process the Aero look, in memory only.
//
// It gets into a program in one of two ways: the program loads it itself (Aero Explorer, Aero Control Panel), or, only when the user
// has switched on "Style other programs", the agent asks Windows to load it with a documented message hook (SetWindowsHookEx).
// Processes that refuse extension code, run as administrator or belong to another user are never entered: Windows declines, and that is final.
// When the agent ends, for whatever reason, every redirected function is put back and the library leaves the process.
#include <windows.h>
#include <uxtheme.h>
#include <objidl.h>
#include <shlobj.h>
#include <shellapi.h>
#include <shlwapi.h>
#include <commoncontrols.h>
#include <gdiplus.h>
#include <string>
#include <map>
#include <set>
#include <vector>
#include "Hook.h"
#include "Paint.h"

#pragma section(".shared", read, write, shared)
__declspec(allocate(".shared")) volatile LONG g_owner = 0;             // process id of the agent
__declspec(allocate(".shared")) volatile LONG g_target = 0;            // the one process that may be entered now

static HMODULE g_self; static volatile LONG g_started = 0, g_busy = 0, g_ready = 0; static ULONG_PTR g_gdi; static bool g_paint = false;
struct Busy { Busy() { InterlockedIncrement(&g_busy); } ~Busy() { InterlockedDecrement(&g_busy); } };

// ---- controls ----
typedef HRESULT(WINAPI* DrawBg)(HTHEME, HDC, int, int, LPCRECT, LPCRECT); typedef HRESULT(WINAPI* DrawBgEx)(HTHEME, HDC, int, int, LPCRECT, const DTBGOPTS*); typedef HRESULT(WINAPI* ClassOf)(HTHEME, LPWSTR, int);
static Hook h_draw, h_drawEx, h_image; static ClassOf g_classOf; static SRWLOCK g_lock = SRWLOCK_INIT; static std::set<std::wstring>* g_seen; static wchar_t g_log[MAX_PATH];
static __declspec(thread) bool t_inside = false;

static void Note(const wchar_t* cls, int part, int state, bool done) // diagnostics for tests, off unless a file is named
{
    wchar_t b[200]; swprintf_s(b, L"%s part %d state %d %s\r\n", cls, part, state, done ? L"aero" : L"-"); AcquireSRWLockExclusive(&g_lock); bool fresh = g_seen->insert(b).second; ReleaseSRWLockExclusive(&g_lock); if (!fresh) return;
    HANDLE f = CreateFileW(g_log, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_ALWAYS, 0, nullptr); if (f == INVALID_HANDLE_VALUE) return; DWORD n; WriteFile(f, b, (DWORD)(wcslen(b) * 2), &n, nullptr); CloseHandle(f);
}
static bool Try(HTHEME t, HDC dc, int part, int state, LPCRECT r, LPCRECT clip)
{
    if (!g_paint || t_inside || !t || !dc || !r) return false; wchar_t cls[128]; if (FAILED(g_classOf(t, cls, 128))) return false; if (!_wcsnicmp(cls, L"DarkMode", 8)) return false; // dark programs keep their own look
    t_inside = true; bool ok = false; int save = SaveDC(dc);
    try { ok = Paint::Draw(cls, dc, part, state, *r, clip, max(1.0f, GetDeviceCaps(dc, LOGPIXELSY) / 96.0f)); } catch (...) { ok = false; }
    if (save) RestoreDC(dc, save); t_inside = false; if (g_log[0]) Note(cls, part, state, ok); return ok;
}
static HRESULT WINAPI MyDraw(HTHEME t, HDC dc, int part, int state, LPCRECT r, LPCRECT clip) { Busy b; return Try(t, dc, part, state, r, clip) ? S_OK : ((DrawBg)h_draw.original)(t, dc, part, state, r, clip); }
static HRESULT WINAPI MyDrawEx(HTHEME t, HDC dc, int part, int state, LPCRECT r, const DTBGOPTS* o)
{
    Busy b; bool plain = !o || !(o->dwFlags & (DTBG_DRAWSOLID | DTBG_COMPUTINGREGION | DTBG_OMITCONTENT)); return plain && Try(t, dc, part, state, r, o && (o->dwFlags & DTBG_CLIPRECT) ? &o->rcClip : nullptr) ? S_OK : ((DrawBgEx)h_drawEx.original)(t, dc, part, state, r, o);
}

// ---- stock icons ----
// The shell keeps one list of icons per process, filled from a cache that all programs share. Only the list of this process is changed,
// through its documented interface, so the shared cache and all other programs keep the original pictures.
struct Entry { std::wstring lib; int id; std::wstring file; int from; std::wstring ext; HICON old[4]; }; static std::vector<Entry>* g_map; static std::map<std::pair<std::wstring, int>, size_t>* g_byId;
static const int Lists[]{ SHIL_SMALL, SHIL_LARGE, SHIL_EXTRALARGE, SHIL_JUMBO }; static volatile bool g_icons = false;
static HICON Load(const std::wstring& f, int id, int size) { HICON i = nullptr; UINT n; return PrivateExtractIconsW(f.c_str(), id ? -id : 0, size, size, &i, &n, 1, 0) == 1 ? i : nullptr; }

static void ReadIcons() // Assets\Icons\icons.map, next to this library
{
    wchar_t p[MAX_PATH]; GetModuleFileNameW(g_self, p, MAX_PATH); *(wcsrchr(p, L'\\') + 1) = 0; std::wstring root = std::wstring(p) + L"Assets\\Icons\\"; FILE* f = nullptr; if (_wfopen_s(&f, (root + L"icons.map").c_str(), L"r") || !f) return; auto map = new std::vector<Entry>(); auto by = new std::map<std::pair<std::wstring, int>, size_t>(); wchar_t line[600];
    while (fgetws(line, 600, f))
    {
        wchar_t lib[80], ids[400], to[260]; int from = 0; if (line[0] == L'#' || swscanf_s(line, L"%79s %399s = %259[^,\r\n],%d", lib, 80, ids, 400, to, 260, &from) < 3) continue; std::wstring t = to; while (!t.empty() && t.back() == L' ') t.pop_back();
        std::wstring file = t[0] == L'@' ? root + t.substr(1) : t == L"explorer.exe" ? L"C:\\Windows\\explorer.exe" : L"C:\\Windows\\SystemResources\\" + t + L".mun"; if (t[0] != L'@' && GetFileAttributesW(file.c_str()) == INVALID_FILE_ATTRIBUTES) file = L"C:\\Windows\\System32\\" + t; if (GetFileAttributesW(file.c_str()) == INVALID_FILE_ATTRIBUTES) continue;
        if (!wcscmp(lib, L"ext")) { wchar_t* n2 = nullptr; for (wchar_t* i = wcstok_s(ids, L",", &n2); i; i = wcstok_s(nullptr, L",", &n2)) map->push_back(Entry{ lib, 0, file, from, i, {} }); continue; }
        wchar_t* next = nullptr; for (wchar_t* i = wcstok_s(ids, L",", &next); i; i = wcstok_s(nullptr, L",", &next)) { (*by)[{ lib, _wtoi(i) }] = map->size(); map->push_back(Entry{ lib, _wtoi(i), file, from, L"", {} }); }
    }
    fclose(f); g_byId = by; g_map = map;
}
/// The place in the icon list of a file type that belongs to an app from the Store. Types that belong to any other program keep its icon.
static int OfType(const std::wstring& ext)
{
    wchar_t id[200]; DWORD n = 200; if (FAILED(AssocQueryStringW(ASSOCF_NONE, ASSOCSTR_PROGID, ext.c_str(), nullptr, id, &n)) || _wcsnicmp(id, L"AppX", 4)) return -1;
    SHFILEINFOW f{}; return SHGetFileInfoW((L"x" + ext).c_str(), FILE_ATTRIBUTE_NORMAL, &f, sizeof f, SHGFI_SYSICONINDEX | SHGFI_USEFILEATTRIBUTES) ? f.iIcon : -1;
}
static void PutIcons(bool ours, int first, int last) // which of the four sizes
{
    if (!g_map) return;
    for (int l = first; l <= last; l++)
    {
        IImageList* list = nullptr; if (FAILED(SHGetImageList(Lists[l], IID_PPV_ARGS(&list)))) continue; int cx = 32, cy; list->GetIconSize(&cx, &cy);
        std::map<int, const Entry*> lead; std::set<int> mixed; // several types of one app can share a place in the list; when they ask for different pictures, a neutral one goes there
        if (ours) for (auto& e : *g_map) if (!e.ext.empty()) { int at = OfType(e.ext); if (at < 0) continue; auto f = lead.emplace(at, &e); if (!f.second && f.first->second->file != e.file) mixed.insert(at); }
        for (auto& e : *g_map)
        {
            if (ours && !g_icons) break;
            if (!e.ext.empty())
            {
                if (!ours) { if (e.old[l]) { int at = OfType(e.ext), o; if (at >= 0) list->ReplaceIcon(at, e.old[l], &o); DestroyIcon(e.old[l]); e.old[l] = nullptr; } continue; }
                int at = OfType(e.ext); if (at < 0 || lead[at] != &e) continue; HICON was = nullptr; list->GetIcon(at, ILD_TRANSPARENT, &was); bool media = e.file.find(L"audio") != std::wstring::npos || e.file.find(L"video") != std::wstring::npos; if (HICON i = !mixed.count(at) ? Load(e.file, e.from, cx) : media ? Load(L"C:\\Windows\\SystemResources\\wmploc.dll.mun", 730, cx) : Load(L"C:\\Windows\\System32\\shell32.dll", 1, cx)) { int o; list->ReplaceIcon(at, i, &o); DestroyIcon(i); e.old[l] = was; } else if (was) DestroyIcon(was); continue;
            }
            std::wstring lib = L"C:\\Windows\\System32\\" + e.lib; int at = Shell_GetCachedImageIndexW(lib.c_str(), -e.id, 0); if (at < 0) continue; std::wstring mun = L"C:\\Windows\\SystemResources\\" + e.lib + L".mun";
            HICON i = ours ? Load(e.file, e.from, cx) : Load(mun, e.id, cx); if (!i) continue; int o; list->ReplaceIcon(at, i, &o); DestroyIcon(i);
        }
        list->Release();
    }
}
typedef HANDLE(WINAPI* Image)(HINSTANCE, LPCWSTR, UINT, int, int, UINT);
static HANDLE WINAPI MyImage(HINSTANCE m, LPCWSTR name, UINT type, int cx, int cy, UINT fl) // icons that a program takes straight from the library
{
    Busy b; wchar_t f[MAX_PATH]; if (g_icons && type == IMAGE_ICON && m && IS_INTRESOURCE(name) && !(fl & LR_SHARED) && GetModuleFileNameW(m, f, MAX_PATH))
    {
        const wchar_t* n = wcsrchr(f, L'\\'); std::wstring key = n ? n + 1 : f; for (auto& c : key) c = towlower(c); size_t u = key.rfind(L".mun"); if (u != std::wstring::npos) key.resize(u);
        auto i = g_byId->find({ key, (int)(LONG_PTR)name }); if (i != g_byId->end()) if (HICON h = Load((*g_map)[i->second].file, (*g_map)[i->second].from, cx ? cx : GetSystemMetrics(SM_CXICON))) return h;
    }
    return ((Image)h_image.original)(m, name, type, cx, cy, fl);
}

// ---- life cycle ----
static BOOL CALLBACK Redraw(HWND h, LPARAM) { DWORD p; GetWindowThreadProcessId(h, &p); if (p == GetCurrentProcessId() && IsWindowVisible(h)) RedrawWindow(h, nullptr, nullptr, RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN); return TRUE; }
static void Install()
{
    HIGHCONTRASTW hc{ sizeof hc }; if (SystemParametersInfoW(SPI_GETHIGHCONTRAST, sizeof hc, &hc, 0) && (hc.dwFlags & HCF_HIGHCONTRASTON)) return; g_seen = new std::set<std::wstring>(); GetEnvironmentVariableW(L"FRUTIGER_AERO_SKIN_LOG", g_log, MAX_PATH);
    HMODULE ux = LoadLibraryExW(L"uxtheme.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32), us = GetModuleHandleW(L"user32.dll"); g_classOf = (ClassOf)GetProcAddress(ux, MAKEINTRESOURCEA(74)); Gdiplus::GdiplusStartupInput in; g_paint = g_classOf && Gdiplus::GdiplusStartup(&g_gdi, &in, nullptr) == Gdiplus::Ok;
    if (g_paint) { h_draw.Install(GetProcAddress(ux, "DrawThemeBackground"), MyDraw); h_drawEx.Install(GetProcAddress(ux, "DrawThemeBackgroundEx"), MyDrawEx); }
    ReadIcons(); if (g_map) { g_icons = true; h_image.Install(GetProcAddress(us, "LoadImageW"), MyImage); }
}
static DWORD WINAPI Rest(void*) { CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED); PutIcons(true, 1, 3); EnumWindows(Redraw, 0); CoUninitialize(); return 0; }
static DWORD WINAPI Work(void*)
{
    wchar_t n[80]; swprintf_s(n, L"Local\\FrutigerAero.Skin.%lu", GetCurrentProcessId()); HANDLE here = CreateEventW(nullptr, TRUE, TRUE, n); HANDLE w[2]{ OpenEventW(SYNCHRONIZE, FALSE, L"Local\\FrutigerAero.Skin.Exit"), OpenProcess(SYNCHRONIZE, FALSE, g_owner) };
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED); if (w[0] && w[1]) { Install(); PutIcons(true, 0, 3); EnumWindows(Redraw, 0); WaitForMultipleObjects(2, w, FALSE, INFINITE); }
    if (g_icons) { g_icons = false; PutIcons(false, 0, 3); } CoUninitialize(); g_paint = false; h_image.Remove(); h_drawEx.Remove(); h_draw.Remove(); for (int quiet = 0; quiet < 10;) { Sleep(50); quiet = g_busy ? 0 : quiet + 1; }
    if (g_gdi) Gdiplus::GdiplusShutdown(g_gdi); if (w[0]) CloseHandle(w[0]); if (w[1]) CloseHandle(w[1]); if (here) CloseHandle(here); EnumWindows(Redraw, 0); FreeLibraryAndExitThread(g_self, 0);
}

extern "C" __declspec(dllexport) LRESULT CALLBACK SkinHook(int code, WPARAM w, LPARAM l)
{
    if (code >= 0 && g_owner && (LONG)GetCurrentProcessId() == g_target && !InterlockedExchange(&g_started, 1)) { HMODULE keep; GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, (LPCWSTR)&SkinHook, &keep); if (HANDLE t = CreateThread(nullptr, 0, Work, nullptr, 0, nullptr)) CloseHandle(t); else FreeLibrary(keep); }
    return CallNextHookEx(nullptr, code, w, l);
}
/// For the agent: styles the process that owns this thread. Returns a hook to pass to SkinDetach, or null when Windows declines.
/// A missing thread is refused: Windows would take 0 to mean every program on the desktop.
extern "C" __declspec(dllexport) HHOOK WINAPI SkinAttach(DWORD thread)
{
    HANDLE t = thread ? OpenThread(THREAD_QUERY_LIMITED_INFORMATION, FALSE, thread) : nullptr; DWORD process = t ? GetProcessIdOfThread(t) : 0; if (t) CloseHandle(t);
    if (!process || process == GetCurrentProcessId()) return nullptr; g_owner = GetCurrentProcessId(); g_target = process;
    HHOOK h = SetWindowsHookExW(WH_GETMESSAGE, SkinHook, g_self, thread); if (h) PostThreadMessageW(thread, WM_NULL, 0, 0); return h;
}
extern "C" __declspec(dllexport) void WINAPI SkinDetach(HHOOK h) { UnhookWindowsHookEx(h); }
/// For our own programs: styles this process for as long as it runs. Bits returned: 1 controls, 2 icons.
extern "C" __declspec(dllexport) int WINAPI SkinHere() { if (!InterlockedExchange(&g_started, 1)) { Install(); PutIcons(true, 0, 0); if (HANDLE t = CreateThread(nullptr, 0, Rest, nullptr, 0, nullptr)) CloseHandle(t); } return (h_draw.target ? 1 : 0) | (g_icons ? 2 : 0) | (h_drawEx.target ? 4 : 0) | (h_image.target ? 8 : 0); }

BOOL WINAPI DllMain(HINSTANCE m, DWORD why, void*) { if (why == DLL_PROCESS_ATTACH) { g_self = m; DisableThreadLibraryCalls(m); } return TRUE; }
