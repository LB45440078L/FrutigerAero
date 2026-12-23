#include "Hook.h"

// Length of one instruction at the start of a function, or 0 when it is not one of the few harmless forms known here.
// Anything that depends on its own address (calls, jumps, rip-relative data) is refused, and the function stays untouched.
static int Length(const BYTE* p)
{
    int n = 0; bool wide = false;
    if (p[0] == 0x66) { n++; p++; }
    if ((p[0] & 0xF0) == 0x40) { wide = (p[0] & 8) != 0; n++; p++; }
    BYTE op = p[0];
    if (op >= 0x50 && op <= 0x5F) return n + 1;                       // push, pop
    if (op == 0x90) return n + 1;
    if (op >= 0xB8 && op <= 0xBF) return n + (wide ? 9 : 5);          // mov register, constant
    int tail = 0;
    if (op == 0x89 || op == 0x8B || op == 0x33 || op == 0x8D || op == 0x85 || op == 0x2B || op == 0x3B || op == 0x88) tail = 0;
    else if (op == 0x83 || op == 0xC6) tail = 1; else if (op == 0x81 || op == 0xC7) tail = 4;
    else if (op == 0x0F && (p[1] == 0xB6 || p[1] == 0xB7 || p[1] == 0x57 || p[1] == 0x11 || p[1] == 0x29)) { n++; p++; }
    else if (op == 0x0F && p[1] == 0xBA) { n++; p++; tail = 1; }           // bit operations with a constant
    else return 0;
    BYTE m = p[1], mod = m >> 6, rm = m & 7; int l = 2;
    if (mod == 0 && rm == 5) return 0;                                 // rip-relative
    if (mod != 3 && rm == 4) { if (mod == 0 && (p[2] & 7) == 5) l += 4; l++; }
    if (mod == 1) l += 1; else if (mod == 2) l += 4;
    return n + l + tail;
}

static void Far(BYTE* at, const void* to) { at[0] = 0xFF; at[1] = 0x25; *(int*)(at + 2) = 0; *(const void**)(at + 6) = to; }

static BYTE* Near(BYTE* f) // a page within reach of a 32-bit jump
{
    SYSTEM_INFO si; GetSystemInfo(&si); UINT_PTR g = si.dwAllocationGranularity, base = (UINT_PTR)f & ~(g - 1);
    for (UINT_PTR d = g; d < 0x70000000; d += g)
    {
        if (void* p = VirtualAlloc((void*)(base - d), 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE)) return (BYTE*)p;
        if (void* p = VirtualAlloc((void*)(base + d), 4096, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE)) return (BYTE*)p;
    }
    return nullptr;
}

static bool Write(void* at, unsigned long long v)
{
    DWORD old; if (!VirtualProtect(at, 8, PAGE_EXECUTE_READWRITE, &old)) return false;
    InterlockedExchange64((volatile LONG64*)at, (LONG64)v);           // all eight bytes at once, so no thread sees half a jump
    VirtualProtect(at, 8, old, &old); FlushInstructionCache(GetCurrentProcess(), at, 8); return true;
}

bool Hook::Install(void* function, void* replacement)
{
    if (!function || target) return false; BYTE* f = (BYTE*)function;
    if (f[0] == 0x48 && f[1] == 0xFF && f[2] == 0x25) f = *(BYTE**)(f + 7 + *(int*)(f + 3)); // exported stub that only passes on
    if ((UINT_PTR)f & 7) return false;
    int n = 0; while (n < 5) { int l = Length(f + n); if (!l) return false; n += l; }
    thunk = Near(f); if (!thunk) return false;
    memcpy(thunk, f, n); Far(thunk + n, f + n); Far(thunk + 64, replacement);
    DWORD old; VirtualProtect(thunk, 4096, PAGE_EXECUTE_READ, &old); FlushInstructionCache(GetCurrentProcess(), thunk, 128);
    original = thunk; before = *(unsigned long long*)f; unsigned long long now = before; BYTE* b = (BYTE*)&now;
    b[0] = 0xE9; *(int*)(b + 1) = (int)((thunk + 64) - (f + 5));
    if (!Write(f, now)) { VirtualFree(thunk, 0, MEM_RELEASE); thunk = nullptr; original = nullptr; return false; }
    target = f; return true;
}

void Hook::Remove()
{
    if (!target) return; Write(target, before); target = nullptr; // the small thunk page stays: a thread may still be passing through it
}
