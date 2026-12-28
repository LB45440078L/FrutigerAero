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
#include <thumbcache.h>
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
static std::wstring g_folder[2]; static HICON g_folderOld[2][4]; // the ordinary folder, closed and open
static const int Lists[]{ SHIL_SMALL, SHIL_LARGE, SHIL_EXTRALARGE, SHIL_JUMBO }; static volatile bool g_icons = false; 
/// The list of the largest icons refuses to be changed. For it we remember which picture belongs to which place, and step in where it draws (see "largest icons").
struct Big { std::wstring file; int from; HICON icon; }; static std::map<int, Big>* g_places; static std::map<std::pair<int, int>, std::vector<DWORD>>* g_sizes; static SRWLOCK g_bigLock = SRWLOCK_INIT;
static void Place(int at, const std::wstring& file, int from) { AcquireSRWLockExclusive(&g_bigLock); if (!g_places->count(at)) (*g_places)[at] = Big{ file, from, nullptr }; ReleaseSRWLockExclusive(&g_bigLock); }
static void Forget() { AcquireSRWLockExclusive(&g_bigLock); for (auto& p : *g_places) if (p.second.icon) DestroyIcon(p.second.icon); g_places->clear(); g_sizes->clear(); ReleaseSRWLockExclusive(&g_bigLock); }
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
    fclose(f); g_folder[0] = root + L"Apps\\folder.ico"; g_folder[1] = root + L"folder_open.ico"; g_byId = by; g_map = map;
}
/// The place in the icon list of a file type that belongs to an app from the Store. Types that belong to any other program keep its icon.
static int OfType(const std::wstring& ext)
{
    wchar_t id[200]; DWORD n = 200; if (FAILED(AssocQueryStringW(ASSOCF_NONE, ASSOCSTR_PROGID, ext.c_str(), nullptr, id, &n)) || _wcsnicmp(id, L"AppX", 4)) return -1;
    SHFILEINFOW f{}; return SHGetFileInfoW((L"x" + ext).c_str(), FILE_ATTRIBUTE_NORMAL, &f, sizeof f, SHGFI_SYSICONINDEX | SHGFI_USEFILEATTRIBUTES) ? f.iIcon : -1;
}
/// The place of an ordinary folder. It is usually the one of shell32.dll, 4, but a value for the whole PC ("Shell Icons") can point elsewhere, also our own.
static int Ordinary(bool open) { SHFILEINFOW f{}; return SHGetFileInfoW(L"x", FILE_ATTRIBUTE_DIRECTORY, &f, sizeof f, SHGFI_SYSICONINDEX | SHGFI_USEFILEATTRIBUTES | (open ? SHGFI_OPENICON : 0)) ? f.iIcon : -1; }

static void PutIcons(bool ours, int first, int last) // which of the four sizes
{
    if (!g_map) return;
    for (int l = first; l <= last; l++)
    {
        const bool big = Lists[l] == SHIL_JUMBO; if (big && !ours) continue; IImageList* list = nullptr; if (FAILED(SHGetImageList(Lists[l], IID_PPV_ARGS(&list)))) continue; int cx = 32, cy; list->GetIconSize(&cx, &cy);
        std::set<int> used; std::map<int, const Entry*> lead; std::set<int> mixed; // several types of one app can share a place in the list; when they ask for different pictures, a neutral one goes there
        if (ours) for (auto& e : *g_map) if (!e.ext.empty()) { int at = OfType(e.ext); if (at < 0) continue; auto f = lead.emplace(at, &e); if (!f.second && f.first->second->file != e.file) mixed.insert(at); }
        for (auto& e : *g_map)
        {
            if (ours && !g_icons) break;
            if (!e.ext.empty())
            {
                if (!ours) { if (e.old[l]) { int at = OfType(e.ext), o; if (at >= 0) list->ReplaceIcon(at, e.old[l], &o); DestroyIcon(e.old[l]); e.old[l] = nullptr; } continue; }
                int at = OfType(e.ext); if (at < 0 || lead[at] != &e) continue; bool media = e.file.find(L"audio") != std::wstring::npos || e.file.find(L"video") != std::wstring::npos, one = !mixed.count(at); const std::wstring file = one ? e.file : media ? L"C:\\Windows\\SystemResources\\wmploc.dll.mun" : L"C:\\Windows\\System32\\shell32.dll"; int from = one ? e.from : media ? 730 : 1;
                if (big) { Place(at, file, from); continue; } HICON was = nullptr; list->GetIcon(at, ILD_TRANSPARENT, &was); if (HICON i = Load(file, from, cx)) { int o; list->ReplaceIcon(at, i, &o); DestroyIcon(i); e.old[l] = was; } else if (was) DestroyIcon(was); continue;
            }
            std::wstring lib = L"C:\\Windows\\System32\\" + e.lib; int at = Shell_GetCachedImageIndexW(lib.c_str(), -e.id, 0); if (at < 0) continue; used.insert(at); if (big) { Place(at, e.file, e.from); continue; } std::wstring mun = L"C:\\Windows\\SystemResources\\" + e.lib + L".mun";
            HICON i = ours ? Load(e.file, e.from, cx) : Load(mun, e.id, cx); if (!i) continue; int o; list->ReplaceIcon(at, i, &o); DestroyIcon(i);
        }
        for (int open = 0; open < 2; open++)
        {
            int at = Ordinary(open != 0), o; HICON& old = g_folderOld[open][l]; if (at < 0 || g_folder[open].empty() || used.count(at)) continue; if (big) { Place(at, g_folder[open], 0); continue; }
            if (!ours) { if (old) { list->ReplaceIcon(at, old, &o); DestroyIcon(old); old = nullptr; } continue; } if (!g_icons) break;
            used.insert(at); HICON was = nullptr; list->GetIcon(at, ILD_TRANSPARENT, &was); if (HICON i = Load(g_folder[open], 0, cx)) { list->ReplaceIcon(at, i, &o); DestroyIcon(i); if (!old) { old = was; was = nullptr; } /* the first one is that of Windows; later ones may be ours */ } if (was) DestroyIcon(was);
        }
        list->Release();
    }
}
/// What an ordinary folder looks like in the list of small icons, as a number. It changes when Windows has rebuilt the list, for instance after a program was installed.
static unsigned long long Mark()
{
    IImageList* l = nullptr; HICON i = nullptr; ICONINFO n{}; unsigned long long h = 0; int at = Shell_GetCachedImageIndexW(L"C:\\Windows\\System32\\shell32.dll", -4, 0); if (at < 0 || FAILED(SHGetImageList(SHIL_SMALL, IID_PPV_ARGS(&l)))) return 0; l->GetIcon(at, ILD_TRANSPARENT, &i); l->Release(); if (!i) return 0;
    BITMAP m{}; if (GetIconInfo(i, &n) && n.hbmColor && GetObjectW(n.hbmColor, sizeof m, &m)) { BITMAPINFO bi{}; bi.bmiHeader = { sizeof bi.bmiHeader, m.bmWidth, -m.bmHeight, 1, 32, BI_RGB }; std::vector<DWORD> raw((size_t)m.bmWidth * m.bmHeight); HDC dc = GetDC(nullptr); if (GetDIBits(dc, n.hbmColor, 0, m.bmHeight, raw.data(), &bi, DIB_RGB_COLORS)) { h = 14695981039346656037ull ^ (unsigned)at; for (DWORD v : raw) h = (h ^ v) * 1099511628211ull; } ReleaseDC(nullptr, dc); }
    if (n.hbmColor) DeleteObject(n.hbmColor); if (n.hbmMask) DeleteObject(n.hbmMask); DestroyIcon(i); return h;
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

// ---- folders ----
// From medium size on, Windows shows a folder as a ready-made picture: its own modern folder with a glimpse of the contents. Those pictures come from a
// cache shared by all programs, not from the list of icons above. Inside this process, a request for the picture of a folder is answered with the picture
// that stands in the list. Folders with an icon of their own, pictures, films, documents and archives are left to Windows. Nothing is written to the cache,
// to a folder or to its desktop.ini.
/// A finished picture in the form the file list expects. The object is one of Windows itself: file lists keep such pictures for hours, and while one of ours was
/// out there, this library could not leave Explorer, so that after an update the new one found the place taken.
static ISharedBitmap* Shared(HBITMAP b)
{
    ISharedBitmap* s = nullptr; if (SUCCEEDED(CoCreateInstance(__uuidof(SharedBitmap), nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&s))) && SUCCEEDED(s->InitializeBitmap(b, WTSAT_ARGB))) return s; if (s) s->Release(); DeleteObject(b); return nullptr;
}
/// Our picture for this place of the list of largest icons, in any size. Null when the place is not one of ours.
static HBITMAP Scaled(int at, int size)
{
    if (!g_gdi || size < 16 || size > 2560) return nullptr; BITMAPINFO bi{}; bi.bmiHeader = { sizeof bi.bmiHeader, size, -size, 1, 32, BI_RGB }; void* bits = nullptr; HBITMAP r = nullptr; AcquireSRWLockExclusive(&g_bigLock); auto place = g_places->find(at);
    if (place != g_places->end()) try
    {
        auto have = g_sizes->find({ at, size });
        if (have == g_sizes->end())
        {
            auto& p = place->second; if (!p.icon) p.icon = Load(p.file, p.from, 256); ICONINFO n{}; BITMAP m{};
            if (p.icon && GetIconInfo(p.icon, &n))
            {
                if (n.hbmColor && GetObjectW(n.hbmColor, sizeof m, &m) && m.bmWidth > 0 && m.bmHeight > 0)
                {
                    BITMAPINFO fi{}; fi.bmiHeader = { sizeof fi.bmiHeader, m.bmWidth, -m.bmHeight, 1, 32, BI_RGB }; std::vector<DWORD> raw((size_t)m.bmWidth * m.bmHeight), out((size_t)size * size); HDC dc = GetDC(nullptr); bool ok = GetDIBits(dc, n.hbmColor, 0, m.bmHeight, raw.data(), &fi, DIB_RGB_COLORS) != 0; ReleaseDC(nullptr, dc);
                    if (ok)
                    {
                        Gdiplus::Bitmap from(m.bmWidth, m.bmHeight, m.bmWidth * 4, PixelFormat32bppARGB, (BYTE*)raw.data()), to(size, size, size * 4, PixelFormat32bppPARGB, (BYTE*)out.data()); Gdiplus::Graphics g(&to); g.SetCompositingMode(Gdiplus::CompositingModeSourceCopy); g.SetInterpolationMode(Gdiplus::InterpolationModeHighQualityBicubic); g.SetPixelOffsetMode(Gdiplus::PixelOffsetModeHighQuality);
                        Gdiplus::ImageAttributes edge; edge.SetWrapMode(Gdiplus::WrapModeTileFlipXY); g.DrawImage(&from, Gdiplus::Rect(0, 0, size, size), 0, 0, m.bmWidth, m.bmHeight, Gdiplus::UnitPixel, &edge); g.Flush(Gdiplus::FlushIntentionSync); if (g_sizes->size() > 96) g_sizes->clear(); have = g_sizes->emplace(std::make_pair(at, size), std::move(out)).first;
                    }
                }
                if (n.hbmColor) DeleteObject(n.hbmColor); if (n.hbmMask) DeleteObject(n.hbmMask);
            }
        }
        if (have != g_sizes->end() && (r = CreateDIBSection(nullptr, &bi, DIB_RGB_COLORS, &bits, nullptr, 0)) != nullptr && bits) memcpy(bits, have->second.data(), have->second.size() * 4);
    }
    catch (const std::exception&) { if (r) DeleteObject(r); r = nullptr; }
    ReleaseSRWLockExclusive(&g_bigLock); return r;
}
static HICON Largest(int at) { HICON r = nullptr; AcquireSRWLockExclusive(&g_bigLock); auto p = g_places->find(at); if (p != g_places->end()) { if (!p->second.icon) p->second.icon = Load(p->second.file, p->second.from, 256); if (p->second.icon) r = CopyIcon(p->second.icon); } ReleaseSRWLockExclusive(&g_bigLock); return r; }
typedef HRESULT(STDMETHODCALLTYPE* Preview)(IThumbnailCache*, IShellItem*, UINT, WTS_FLAGS, ISharedBitmap**, WTS_CACHEFLAGS*, WTS_THUMBNAILID*); static IThumbnailCache* g_cache; static void* Original();
static HRESULT STDMETHODCALLTYPE MyPreview(IThumbnailCache* t, IShellItem* i, UINT size, WTS_FLAGS f, ISharedBitmap** b, WTS_CACHEFLAGS* o, WTS_THUMBNAILID* id)
{
    Busy busy; SFGAOF a = 0; const SFGAOF both = SFGAO_FOLDER | SFGAO_STREAM; // an archive is a folder and a file at once
    if (g_icons && b && i && SUCCEEDED(i->GetAttributes(both, &a)) && (a & both) == SFGAO_FOLDER)
    {
        PIDLIST_ABSOLUTE p = nullptr; SHFILEINFOW n{}; if (SUCCEEDED(SHGetIDListFromObject(i, &p))) { DWORD_PTR ok = SHGetFileInfoW((LPCWSTR)p, 0, &n, sizeof n, SHGFI_PIDL | SHGFI_SYSICONINDEX); CoTaskMemFree(p); if (ok) if (HBITMAP h = Scaled(n.iIcon, (int)size)) if (ISharedBitmap* made = Shared(h)) { *b = made; if (o) *o = WTS_DEFAULT; if (id) ZeroMemory(id, sizeof *id); return S_OK; } }
    }
    return ((Preview)Original())(t, i, size, f, b, o, id);
}
static bool Swap(void** at, void* from, void* to) { DWORD old; if (!VirtualProtect(at, sizeof(void*), PAGE_READWRITE, &old)) return false; bool ok = InterlockedCompareExchangePointer(at, to, from) == from; VirtualProtect(at, sizeof(void*), old, &old); return ok; }
/// One function in the table of a Windows object, exchanged in this process only.
struct Slot
{
    void** at = nullptr; void* was = nullptr; void* now = nullptr;
    void Put(IUnknown* object, int index, const wchar_t* library, void* mine) // only when the function is the one of Windows itself
    {
        if (at) return; void** s = &(*(void***)object)[index]; HMODULE m = nullptr; wchar_t f[MAX_PATH]; if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)*s, &m) || !GetModuleFileNameW(m, f, MAX_PATH) || _wcsicmp(PathFindFileNameW(f), library)) return;
        was = *s; now = mine; if (Swap(s, was, now)) at = s;
    }
    void Back() { if (at) { Swap(at, now, was); at = nullptr; } } // "was" stays: a call may still be on its way
};
static Slot s_preview, s_draw, s_icon; static IImageList* g_largest; static void* Original() { return s_preview.was; }

// ---- largest icons ----
static HRESULT STDMETHODCALLTYPE ListDraw(IImageList* t, IMAGELISTDRAWPARAMS* d)
{
    Busy busy; auto original = (HRESULT(STDMETHODCALLTYPE*)(IImageList*, IMAGELISTDRAWPARAMS*))s_draw.was; if (!g_icons || !d || t != g_largest || !d->hdcDst || d->xBitmap || d->yBitmap || (d->fStyle & ILD_MASK)) return original(t, d);
    bool scale = (d->fStyle & ILD_SCALE) && d->cx > 0; int size = scale ? d->cx : 256; if (scale ? d->cx != d->cy : d->cx && d->cx < 256) return original(t, d); HBITMAP b = Scaled(d->i, size); if (!b) return original(t, d);
    HDC dc = CreateCompatibleDC(d->hdcDst); HGDIOBJ old = SelectObject(dc, b); BLENDFUNCTION f{ AC_SRC_OVER, 0, (BYTE)((d->fState & ILS_ALPHA) ? d->Frame : 255), AC_SRC_ALPHA }; BOOL ok = GdiAlphaBlend(d->hdcDst, d->x, d->y, size, size, dc, 0, 0, size, size, f); SelectObject(dc, old); DeleteDC(dc); DeleteObject(b); if (!ok) return original(t, d);
    if (int over = (d->fStyle & ILD_OVERLAYMASK) >> 8) { int at = -1; if (SUCCEEDED(t->GetOverlayImage(over, &at)) && at >= 0) { IMAGELISTDRAWPARAMS o = *d; o.i = at; o.fStyle &= ~ILD_OVERLAYMASK; original(t, &o); } } // the arrow of a shortcut, the mark of OneDrive
    return S_OK;
}
static HRESULT STDMETHODCALLTYPE ListIcon(IImageList* t, int at, UINT f, HICON* o)
{
    Busy busy; if (g_icons && o && t == g_largest && !(f & ILD_OVERLAYMASK)) if (HICON i = Largest(at)) { *o = i; return S_OK; } return ((HRESULT(STDMETHODCALLTYPE*)(IImageList*, int, UINT, HICON*))s_icon.was)(t, at, f, o);
}
static void Tables(bool ours)
{
    if (!ours) { s_draw.Back(); s_icon.Back(); s_preview.Back(); return; }
    IImageList* l = nullptr; if (SUCCEEDED(SHGetImageList(SHIL_JUMBO, IID_PPV_ARGS(&l)))) { g_largest = l; s_draw.Put(l, 8, L"comctl32.dll", (void*)ListDraw); s_icon.Put(l, 10, L"comctl32.dll", (void*)ListIcon); l->Release(); }
    if (!g_cache) CoCreateInstance(CLSID_LocalThumbnailCache, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&g_cache)); if (g_cache) s_preview.Put(g_cache, 3, L"thumbcache.dll", (void*)MyPreview); // kept, so that the library stays loaded while its table is changed
}
static BOOL CALLBACK Renew(HWND h, LPARAM) { wchar_t c[40]; if (GetClassNameW(h, c, 40) && !wcscmp(c, L"SHELLDLL_DefView")) PostMessageW(h, WM_COMMAND, 0x7103, 0); return TRUE; } // the Refresh command of a file list
static BOOL CALLBACK Lists1(HWND h, LPARAM) { DWORD p; GetWindowThreadProcessId(h, &p); if (p == GetCurrentProcessId()) EnumChildWindows(h, Renew, 0); return TRUE; }

// ---- life cycle ----
static BOOL CALLBACK Redraw(HWND h, LPARAM) { DWORD p; GetWindowThreadProcessId(h, &p); if (p == GetCurrentProcessId() && IsWindowVisible(h)) RedrawWindow(h, nullptr, nullptr, RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN); return TRUE; }
/// Puts our pictures back when Windows has rebuilt its list.
static void Again(unsigned long long& was) { if (!g_icons) return; auto now = Mark(); if (!now || now == was) return; Forget(); Tables(false); Tables(true); PutIcons(true, 0, 3); was = Mark(); EnumWindows(Lists1, 0); EnumWindows(Redraw, 0); }
static void Install()
{
    HIGHCONTRASTW hc{ sizeof hc }; if (SystemParametersInfoW(SPI_GETHIGHCONTRAST, sizeof hc, &hc, 0) && (hc.dwFlags & HCF_HIGHCONTRASTON)) return; g_seen = new std::set<std::wstring>(); g_places = new std::map<int, Big>(); g_sizes = new std::map<std::pair<int, int>, std::vector<DWORD>>(); GetEnvironmentVariableW(L"FRUTIGER_AERO_SKIN_LOG", g_log, MAX_PATH);
    HMODULE ux = LoadLibraryExW(L"uxtheme.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32), us = GetModuleHandleW(L"user32.dll"); g_classOf = (ClassOf)GetProcAddress(ux, MAKEINTRESOURCEA(74)); Gdiplus::GdiplusStartupInput in; g_paint = g_classOf && Gdiplus::GdiplusStartup(&g_gdi, &in, nullptr) == Gdiplus::Ok;
    if (g_paint) { h_draw.Install(GetProcAddress(ux, "DrawThemeBackground"), MyDraw); h_drawEx.Install(GetProcAddress(ux, "DrawThemeBackgroundEx"), MyDrawEx); }
    ReadIcons(); if (g_map) { g_icons = true; h_image.Install(GetProcAddress(us, "LoadImageW"), MyImage); }
}
static DWORD WINAPI Rest(void*) { CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED); PutIcons(true, 1, 3); EnumWindows(Redraw, 0); for (auto was = Mark();;) { Sleep(5000); Again(was); } }
static DWORD WINAPI Work(void*)
{
    wchar_t n[80]; swprintf_s(n, L"Local\\FrutigerAero.Skin.%lu", GetCurrentProcessId()); HANDLE here = CreateEventW(nullptr, TRUE, TRUE, n); HANDLE w[2]{ OpenEventW(SYNCHRONIZE, FALSE, L"Local\\FrutigerAero.Skin.Exit"), OpenProcess(SYNCHRONIZE, FALSE, g_owner) };
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED); if (w[0] && w[1]) { Install(); PutIcons(true, 0, 3); if (g_icons) { Tables(true); EnumWindows(Lists1, 0); } EnumWindows(Redraw, 0); auto was = Mark(); while (WaitForMultipleObjects(2, w, FALSE, 5000) == WAIT_TIMEOUT) Again(was); }
    if (g_icons) { g_icons = false; PutIcons(false, 0, 3); Tables(false); EnumWindows(Lists1, 0); if (g_cache) { g_cache->Release(); g_cache = nullptr; } } CoUninitialize(); g_paint = false; h_image.Remove(); h_drawEx.Remove(); h_draw.Remove(); for (int quiet = 0; quiet < 10;) { Sleep(50); quiet = g_busy ? 0 : quiet + 1; }
    if (g_places) Forget(); if (g_gdi) Gdiplus::GdiplusShutdown(g_gdi); if (w[0]) CloseHandle(w[0]); if (w[1]) CloseHandle(w[1]); if (here) CloseHandle(here); EnumWindows(Redraw, 0); FreeLibraryAndExitThread(g_self, 0);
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
extern "C" __declspec(dllexport) int WINAPI SkinHere() { if (!InterlockedExchange(&g_started, 1)) { Install(); PutIcons(true, 3, 3); PutIcons(true, 0, 0); /* the places of the large ones before the first window asks, or it keeps the pictures of Windows */ if (g_icons) Tables(true); if (HANDLE t = CreateThread(nullptr, 0, Rest, nullptr, 0, nullptr)) CloseHandle(t); } return (h_draw.target ? 1 : 0) | (g_icons ? 2 : 0) | (h_drawEx.target ? 4 : 0) | (h_image.target ? 8 : 0); }

BOOL WINAPI DllMain(HINSTANCE m, DWORD why, void*) { if (why == DLL_PROCESS_ATTACH) { g_self = m; DisableThreadLibraryCalls(m); } return TRUE; }
