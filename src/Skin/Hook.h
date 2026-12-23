// Redirects a function of a Windows library inside the current process only. Nothing on disk is changed.
#pragma once
#include <windows.h>

struct Hook
{
    void* target = nullptr; void* original = nullptr; unsigned long long before = 0; BYTE* thunk = nullptr;
    bool Install(void* function, void* replacement);
    void Remove();
};
