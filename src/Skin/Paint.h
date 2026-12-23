#pragma once
#include <windows.h>
namespace Paint { bool Draw(const wchar_t* cls, HDC dc, int part, int state, const RECT& rc, const RECT* clip, float k); }
