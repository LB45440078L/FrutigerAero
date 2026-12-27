// Draws the parts of standard Windows controls in the Aero style. Everything here is drawn by code; no Microsoft artwork is used.
#include <windows.h>
#include <uxtheme.h>
#include <vsstyle.h>
#include <objidl.h>
#include <gdiplus.h>
#include "Paint.h"
using namespace Gdiplus;

static Color C(DWORD rgb, BYTE a = 255) { return Color(a, (BYTE)(rgb >> 16), (BYTE)(rgb >> 8), (BYTE)rgb); }
struct Look { DWORD line, a, b, c, d; };                               // edge, and two pairs of tones above and below the middle
static const Look Normal{ 0x707070, 0xF4F4F4, 0xEBEBEB, 0xDDDDDD, 0xCFCFCF }, Hot{ 0x3C7FB1, 0xEAF6FD, 0xD9F0FC, 0xBEE6FD, 0xA7D9F5 }, Down{ 0x2C628B, 0xE5F4FC, 0xC4E5F6, 0x98D1EF, 0x68B3DB }, Off{ 0xADB2B5, 0xF4F4F4, 0xF4F4F4, 0xF4F4F4, 0xF4F4F4 };
static const Look ThumbN{ 0x989898, 0xF5F5F5, 0xE9E9EB, 0xD9DADC, 0xC0C0C4 };

static void Round(GraphicsPath& p, RectF r, float q)
{
    float d = min(q * 2, min(r.Width, r.Height)); if (d < 1) { p.AddRectangle(r); return; }
    p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.GetRight() - d, r.Y, d, d, 270, 90); p.AddArc(r.GetRight() - d, r.GetBottom() - d, d, d, 0, 90); p.AddArc(r.X, r.GetBottom() - d, d, d, 90, 90); p.CloseFigure();
}
static void Fill(Graphics& g, GraphicsPath& p, RectF r, Color a, Color b, Color c, Color d, bool across)
{
    RectF q = r; q.Inflate(1, 1); LinearGradientBrush br(q, a, d, across ? LinearGradientModeHorizontal : LinearGradientModeVertical);
    Color cs[4]{ a, b, c, d }; REAL ps[4]{ 0, .5f, .5001f, 1 }; br.SetInterpolationColors(cs, ps, 4); g.FillPath(&br, &p);
}
static void Glass(Graphics& g, RectF r, const Look& l, float q, bool across = false, bool ring = true)
{
    r.Width -= 1; r.Height -= 1; if (r.Width < 1 || r.Height < 1) return; GraphicsPath p; Round(p, r, q); Fill(g, p, r, C(l.a), C(l.b), C(l.c), C(l.d), across);
    if (ring && r.Width > 4 && r.Height > 4) { RectF i = r; i.Inflate(-1, -1); GraphicsPath ip; Round(ip, i, q - 1); Pen w(C(0xFFFFFF, 190)); g.DrawPath(&w, &ip); }
    Pen e(C(l.line)); g.DrawPath(&e, &p);
}
static void Soft(Graphics& g, RectF r, DWORD line, DWORD a, DWORD b, float q) // selected and pointed-at rows
{
    r.Width -= 1; r.Height -= 1; if (r.Width < 1 || r.Height < 1) return; GraphicsPath p; Round(p, r, q); Fill(g, p, r, C(a), C(a).GetValue() ? C(a) : C(a), C(b), C(b), false);
    LinearGradientBrush br(RectF(r.X, r.Y - 1, r.Width, r.Height + 2), C(a), C(b), LinearGradientModeVertical); g.FillPath(&br, &p);
    if (r.Width > 4 && r.Height > 4) { RectF i = r; i.Inflate(-1, -1); GraphicsPath ip; Round(ip, i, q - 1); Pen w(C(0xFFFFFF, 130)); g.DrawPath(&w, &ip); } Pen e(C(line)); g.DrawPath(&e, &p);
}
static void Arrow(Graphics& g, RectF r, int dir, DWORD col, float s) // 0 up, 1 down, 2 left, 3 right
{
    float x = r.X + (r.Width - 1) / 2, y = r.Y + (r.Height - 1) / 2; PointF p[3];
    if (dir == 0) { p[0] = PointF(x - s, y + s / 2); p[1] = PointF(x + s, y + s / 2); p[2] = PointF(x, y - s / 2 - .5f); }
    else if (dir == 1) { p[0] = PointF(x - s, y - s / 2); p[1] = PointF(x + s, y - s / 2); p[2] = PointF(x, y + s / 2 + .5f); }
    else if (dir == 2) { p[0] = PointF(x + s / 2, y - s); p[1] = PointF(x + s / 2, y + s); p[2] = PointF(x - s / 2 - .5f, y); }
    else { p[0] = PointF(x - s / 2, y - s); p[1] = PointF(x - s / 2, y + s); p[2] = PointF(x + s / 2 + .5f, y); }
    SolidBrush b(C(col)); g.FillPolygon(&b, p, 3);
}
static const Look& Pick(int s, int hot, int down, int off) { return s == hot ? Hot : s == down ? Down : s == off ? Off : Normal; }

static bool Buttons(Graphics& g, RectF r, int part, int state, float k)
{
    if (part == BP_PUSHBUTTON)
    {
        if (state == PBS_DEFAULTED || state == PBS_DEFAULTED_ANIMATING) { Look l = Normal; l.line = 0x3C7FB1; Glass(g, r, l, 3 * k); RectF i = r; i.Inflate(-1, -1); i.Width -= 1; i.Height -= 1; GraphicsPath p; Round(p, i, 2 * k); Pen w(C(0x2ECCF5, 190)); g.DrawPath(&w, &p); }
        else Glass(g, r, Pick(state, PBS_HOT, PBS_PRESSED, PBS_DISABLED), 3 * k);
        return true;
    }
    if (part == BP_CHECKBOX || part == BP_RADIOBUTTON)
    {
        bool radio = part == BP_RADIOBUTTON; int group = (state - 1) / 4, s = (state - 1) % 4; if (group > (radio ? 1 : 2)) return false;
        float z = min(r.Width, r.Height); RectF b(r.X + (r.Width - z) / 2, r.Y + (r.Height - z) / 2, z - 1, z - 1); DWORD line = s == 1 ? 0x5586A3 : s == 2 ? 0x2C628B : s == 3 ? 0xB1B1B1 : 0x8E8F8F;
        GraphicsPath o; if (radio) o.AddEllipse(b); else o.AddRectangle(b); SolidBrush w(C(s == 3 ? 0xE6E6E6 : 0xF4F4F4)); g.FillPath(&w, &o); Pen e(C(line)); g.DrawPath(&e, &o);
        RectF i = b; i.Inflate(-2 * k, -2 * k); GraphicsPath ip; if (radio) ip.AddEllipse(i); else ip.AddRectangle(i); RectF q = i; q.Inflate(1, 1);
        LinearGradientBrush br(q, C(s == 1 ? 0xB1DFFD : s == 2 ? 0x7FBADC : s == 3 ? 0xEEEEEE : 0xCBCFD5), C(s == 1 ? 0xF1FAFE : s == 2 ? 0xD5EDF8 : 0xF6F6F6), LinearGradientModeForwardDiagonal); g.FillPath(&br, &ip); if (s != 3) { Pen ie(C(s == 1 ? 0x79C6F9 : 0xAEB3B9)); g.DrawPath(&ie, &ip); }
        if (group == 1 && radio) { RectF d = b; d.Inflate(-z * .24f, -z * .24f); GraphicsPath dp; dp.AddEllipse(d); PathGradientBrush pb(&dp); pb.SetCenterPoint(PointF(d.X + d.Width * .35f, d.Y + d.Height * .3f)); pb.SetCenterColor(C(s == 3 ? 0xD0D4D8 : 0x9CE3FB)); int n = 1; Color edge = C(s == 3 ? 0xA0A6AC : 0x0D5C8E); pb.SetSurroundColors(&edge, &n); g.FillPath(&pb, &dp); }
        else if (group == 1) { PointF c[3]{ PointF(b.X + z * .22f, b.Y + z * .46f), PointF(b.X + z * .42f, b.Y + z * .68f), PointF(b.X + z * .74f, b.Y + z * .2f) }; Pen p(C(s == 3 ? 0xA0A6AC : 0x31347C), max(1.6f, z * .15f)); p.SetLineJoin(LineJoinRound); p.SetStartCap(LineCapRound); p.SetEndCap(LineCapRound); g.DrawLines(&p, c, 3); }
        else if (group == 2) { RectF d = b; d.Inflate(-z * .28f, -z * .28f); SolidBrush f(C(s == 3 ? 0xA0A6AC : 0x3F8FC4)); g.FillRectangle(&f, d); }
        return true;
    }
    if (part == BP_GROUPBOX) { RectF b(r.X, r.Y, r.Width - 1, r.Height - 1); GraphicsPath p; Round(p, b, 4 * k); Pen e(C(0xC4D3DD)); g.DrawPath(&e, &p); return true; }
    return false;
}

static bool Scroll(Graphics& g, RectF r, int part, int state, float k)
{
    if (part == SBP_ARROWBTN)
    {
        int dir = state >= ABS_UPHOVER ? state - ABS_UPHOVER : (state - 1) / 4, s = state >= ABS_UPHOVER ? 0 : (state - 1) % 4; SolidBrush t(C(0xF0F0F0)); g.FillRectangle(&t, r);
        RectF b = r; if (dir < 2) { b.X += 1; b.Width -= 1; } else { b.Y += 1; b.Height -= 1; }
        if (s == 1 || s == 2) Glass(g, b, s == 1 ? Hot : Down, 2 * k, dir < 2); else if (state >= ABS_UPHOVER) Glass(g, b, ThumbN, 2 * k, dir < 2);
        Arrow(g, r, dir, s == 3 ? 0xB8BEC4 : s ? 0x1E4F72 : 0x4B5A66, 3.6f * k); return true;
    }
    bool up = part == SBP_THUMBBTNVERT || part == SBP_LOWERTRACKVERT || part == SBP_UPPERTRACKVERT || part == SBP_GRIPPERVERT;
    if (part == SBP_LOWERTRACKVERT || part == SBP_UPPERTRACKVERT || part == SBP_LOWERTRACKHORZ || part == SBP_UPPERTRACKHORZ)
    {
        RectF q = r; q.Inflate(1, 1); LinearGradientBrush b(q, C(0xE3E3E3), C(0xF3F3F3), up ? LinearGradientModeHorizontal : LinearGradientModeVertical); g.FillRectangle(&b, r); return true;
    }
    if (part == SBP_THUMBBTNVERT || part == SBP_THUMBBTNHORZ)
    {
        SolidBrush t(C(0xEBEBEB)); g.FillRectangle(&t, r); RectF b = r; if (up) { b.X += 1; b.Width -= 1; } else { b.Y += 1; b.Height -= 1; } const Look& l = state == SCRBS_HOT ? Hot : state == SCRBS_PRESSED ? Down : ThumbN; Glass(g, b, l, 2 * k, up);
        float len = up ? r.Height : r.Width; if (len > 20 * k) { Pen a(C(l.line, 170)), w(C(0xFFFFFF, 200)); float x = r.X + r.Width / 2, y = r.Y + r.Height / 2, h = 3.5f * k; for (int i = -1; i <= 1; i++) { float o = i * 3 * k; if (up) { g.DrawLine(&a, x - h, y + o, x + h, y + o); g.DrawLine(&w, x - h, y + o + 1, x + h, y + o + 1); } else { g.DrawLine(&a, x + o, y - h, x + o, y + h); g.DrawLine(&w, x + o + 1, y - h, x + o + 1, y + h); } } }
        return true;
    }
    if (part == SBP_GRIPPERVERT || part == SBP_GRIPPERHORZ) return true;  // drawn together with the thumb
    return false;
}

static void Tube(Graphics& g, RectF r, DWORD a, DWORD b, DWORD c, DWORD d, bool across) { GraphicsPath p; p.AddRectangle(r); Fill(g, p, r, C(a), C(b), C(c), C(d), across); }
static bool Progress(Graphics& g, RectF r, int part, int state)
{
    bool vert = part == PP_BARVERT || part == PP_TRANSPARENTBARVERT || part == PP_FILLVERT || part == PP_CHUNKVERT;
    if (part == PP_BAR || part == PP_BARVERT || part == PP_TRANSPARENTBAR || part == PP_TRANSPARENTBARVERT) { Look l{ 0xA8B2B9, 0xFAFAFA, 0xEDEFF0, 0xD9DDE0, 0xE8EBED }; Glass(g, r, l, 0, vert); return true; }
    if (part == PP_FILL || part == PP_FILLVERT || part == PP_CHUNK || part == PP_CHUNKVERT)
    {
        if (state == 2) Tube(g, r, 0xFFC5B8, 0xF07B66, 0xD42A12, 0xEE6A50, vert); else if (state == 3) Tube(g, r, 0xFFF6B4, 0xF4E05E, 0xE2BE10, 0xF2DC50, vert); else Tube(g, r, 0xCBF7C8, 0x86E587, 0x22BC2C, 0x4FDC58, vert);
        Pen e(C(0x0A7A14, 70)); g.DrawRectangle(&e, r.X, r.Y, r.Width - 1, r.Height - 1); return true;
    }
    return false;
}

static bool Rows(Graphics& g, RectF r, int state, float k) // list and tree rows share their states
{
    switch (state)
    {
    case LISS_HOT: Soft(g, r, 0xB8D6FB, 0xFAFCFE, 0xE8F2FD, 3 * k); return true;
    case LISS_SELECTED: Soft(g, r, 0x7DA2CE, 0xDCEBFC, 0xC1DBFC, 3 * k); return true;
    case LISS_SELECTEDNOTFOCUS: Soft(g, r, 0xD0D5DA, 0xF8F8F8, 0xE5E7E9, 3 * k); return true;
    case LISS_HOTSELECTED: Soft(g, r, 0x7DA2CE, 0xCFE4FC, 0xAFD1FB, 3 * k); return true;
    }
    return false;
}

bool Paint::Draw(const wchar_t* cls, HDC dc, int part, int state, const RECT& rc, const RECT* clip, float k)
{
    if (rc.right <= rc.left || rc.bottom <= rc.top) return false; const wchar_t* n = wcsstr(cls, L"::"); n = n ? n + 2 : cls; auto Is = [&](const wchar_t* s) { return _wcsicmp(n, s) == 0; };
    enum { None, Command, Button, Bar, Prog, List, Tree, Combo, Head, Tab, Tool, Spin, Track, Tip, Menu } what = None;
    if (Is(L"Button")) what = Button; else if (Is(L"CommandModule")) what = Command; else if (Is(L"ScrollBar")) what = Bar; else if (Is(L"Progress")) what = Prog; else if (Is(L"ListView") || Is(L"ItemsView")) what = List; else if (Is(L"TreeView")) what = Tree; else if (Is(L"ComboBox")) what = Combo; else if (Is(L"Header")) what = Head; else if (Is(L"Tab")) what = Tab; else if (Is(L"Toolbar")) what = Tool; else if (Is(L"Spin")) what = Spin; else if (Is(L"TrackBar")) what = Track; else if (Is(L"Tooltip")) what = Tip; else if (Is(L"Menu")) what = Menu;
    if (!what) return false;

    Graphics g(dc); g.SetSmoothingMode(SmoothingModeAntiAlias); g.SetPixelOffsetMode(PixelOffsetModeNone); if (clip) g.SetClip(Rect(clip->left, clip->top, clip->right - clip->left, clip->bottom - clip->top), CombineModeIntersect);
    if (GetLayout(dc) & LAYOUT_RTL) return false; RectF r((float)rc.left, (float)rc.top, (float)(rc.right - rc.left), (float)(rc.bottom - rc.top));
    switch (what)
    {
    case Command:                                                      // the bar with Organise and New folder
        if (part == 1) { Tube(g, r, 0xFCFDFE, 0xE9F2FB, 0xDCE7F5, 0xE1EBF8, false); Pen e(C(0xA9BFD6)), w(C(0xFFFFFF)); g.DrawLine(&e, r.X, r.GetBottom() - 1, r.GetRight(), r.GetBottom() - 1); g.DrawLine(&w, r.X, r.Y, r.GetRight(), r.Y); return true; }
        if (part == 3 || part == 4 || part == 5) { if (state == 2 || state == 5 || state == 6) Glass(g, r, Look{ 0x8DB2D8, 0xF8FBFE, 0xEDF4FC, 0xDCE9F8, 0xE6F2FD }, 3 * k); else if (state == 3 || state == 4) Glass(g, r, Look{ 0x7B9CBF, 0xD8E6F4, 0xC8DAEE, 0xBACFE8, 0xCFE2F6 }, 3 * k, false, false); return true; }
        return false;
    case Button: return Buttons(g, r, part, state, k);
    case Bar: return Scroll(g, r, part, state, k);
    case Prog: return Progress(g, r, part, state);
    case List: return part == LVP_LISTITEM && Rows(g, r, state, k);
    case Tree:
        if (part == TVP_TREEITEM) return Rows(g, r, state, k);
        if (part == TVP_GLYPH || part == TVP_HOTGLYPH)
        {
            float x = r.X + r.Width / 2, y = r.Y + r.Height / 2, s = 3.6f * k; bool hot = part == TVP_HOTGLYPH; GraphicsPath p; PointF o[3]; // hollow triangle when closed, dark one when open
            if (state == GLPS_CLOSED) { o[0] = PointF(x - s * .5f, y - s); o[1] = PointF(x + s * .6f, y); o[2] = PointF(x - s * .5f, y + s); } else { o[0] = PointF(x + s * .55f, y - s * .75f); o[1] = PointF(x + s * .55f, y + s * .65f); o[2] = PointF(x - s * .85f, y + s * .65f); }
            p.AddPolygon(o, 3); SolidBrush b(state == GLPS_CLOSED ? C(0xFFFFFF) : C(hot ? 0x1CC4F7 : 0x595959)); g.FillPath(&b, &p); Pen e(C(hot ? 0x1CC4F7 : state == GLPS_CLOSED ? 0x989898 : 0x262626)); g.DrawPath(&e, &p); return true;
        }
        return false;
    case Combo:
        if (part == CP_READONLY) { Glass(g, r, Pick(state, CBXS_HOT, CBXS_PRESSED, CBXS_DISABLED), 3 * k); return true; }
        if (part == CP_DROPDOWNBUTTON || part == CP_DROPDOWNBUTTONRIGHT || part == CP_DROPDOWNBUTTONLEFT) { if (part == CP_DROPDOWNBUTTON && (state == CBXS_HOT || state == CBXS_PRESSED)) Glass(g, r, state == CBXS_HOT ? Hot : Down, 0); Arrow(g, r, 1, state == CBXS_DISABLED ? 0xA0A6AC : 0x303A42, 3.4f * k); return true; }
        return false;
    case Head:
        if (part == HP_HEADERITEM || part == HP_HEADERITEMLEFT || part == HP_HEADERITEMRIGHT)
        {
            int s = (state - 1) % 3; bool sorted = state > 3 && state < 7; SolidBrush w(C(0xFFFFFF)); g.FillRectangle(&w, r);
            if (s || sorted) { DWORD a = s == 2 ? 0xBCE4F9 : s == 1 ? 0xE3F7FF : 0xF2F9FC, b = s == 2 ? 0x8DD6F7 : s == 1 ? 0xBDEDFF : 0xE1F1F9; Tube(g, RectF(r.X, r.Y, r.Width - 1, r.Height - 1), a, a, b, b, false); Pen e(C(s == 2 ? 0x7A9EB1 : s == 1 ? 0x88CBEB : 0x96D9F9)); g.DrawLine(&e, r.X, r.Y, r.X, r.GetBottom() - 1); }
            Pen v(C(0xDEE6EC)), l(C(0xD5DCE2)); g.DrawLine(&v, r.GetRight() - 1, r.Y, r.GetRight() - 1, r.GetBottom() - 1); g.DrawLine(&l, r.X, r.GetBottom() - 1, r.GetRight(), r.GetBottom() - 1); return true;
        }
        return false;
    case Tab:
        if (part >= TABP_TABITEM && part <= TABP_TOPTABITEMBOTHEDGE)
        {
            bool sel = state == TIS_SELECTED || state == TIS_FOCUSED; Look l = sel ? Look{ 0x8C8E94, 0xFFFFFF, 0xFFFFFF, 0xFFFFFF, 0xFFFFFF } : state == TIS_HOT ? Look{ 0x3C7FB1, 0xEAF6FD, 0xD9F0FC, 0xBEE6FD, 0xA7D9F5 } : Look{ 0x8C8E94, 0xF3F3F3, 0xEBEBEB, 0xDDDDDD, 0xCDCDCD };
            Region old; g.GetClip(&old); g.SetClip(r, CombineModeIntersect); RectF q = r; q.Height += 5 * k; GraphicsPath p; q.Width -= 1; Round(p, q, 3 * k); Fill(g, p, r, C(l.a), C(l.b), C(l.c), C(l.d), false); Pen e(C(l.line)); g.DrawPath(&e, &p); g.SetClip(&old); return true;
        }
        if (part == TABP_PANE) { SolidBrush w(C(0xFFFFFF)); g.FillRectangle(&w, r); Pen e(C(0x8C8E94)); g.DrawRectangle(&e, r.X, r.Y, r.Width - 1, r.Height - 1); return true; }
        return false;
    case Tool:
        if (part == TP_SEPARATOR) { Pen a(C(0xA9BCCB)), w(C(0xFFFFFF)); float x = r.X + r.Width / 2; g.DrawLine(&a, x, r.Y + 3, x, r.GetBottom() - 3); g.DrawLine(&w, x + 1, r.Y + 3, x + 1, r.GetBottom() - 3); return true; }
        if (part == TP_BUTTON || part == TP_SPLITBUTTON || part == TP_SPLITBUTTONDROPDOWN || part == TP_DROPDOWNBUTTON)
        {
            if (state == TS_HOT || state == TS_HOTCHECKED || state == TS_NEARHOT || state == TS_OTHERSIDEHOT) Glass(g, r, Look{ 0x8DB2D8, 0xF8FBFE, 0xEDF4FC, 0xDCE9F8, 0xE6F2FD }, 3 * k); else if (state == TS_PRESSED || state == TS_CHECKED) Glass(g, r, Look{ 0x7B9CBF, 0xD8E6F4, 0xC8DAEE, 0xBACFE8, 0xCFE2F6 }, 3 * k, false, false);
            if (part == TP_SPLITBUTTONDROPDOWN) Arrow(g, r, 1, state == TS_DISABLED ? 0xA0A6AC : 0x1E395B, 3 * k); return true;
        }
        return false;
    case Spin:
        if (part >= SPNP_UP && part <= SPNP_DOWNHORZ) { Glass(g, r, Pick(state, 2, 3, 4), 1 * k, false, r.Height > 12); Arrow(g, r, part == SPNP_UP ? 0 : part == SPNP_DOWN ? 1 : part == SPNP_UPHORZ ? 3 : 2, state == 4 ? 0xA0A6AC : 0x303A42, 2.6f * k); return true; }
        return false;
    case Track:
        if (part == TKP_TRACK || part == TKP_TRACKVERT) { Glass(g, r, Look{ 0xA9B3BA, 0xD8DEE2, 0xE3E8EB, 0xECF0F2, 0xF6F8F9 }, 2 * k, part == TKP_TRACKVERT, false); return true; }
        if (part >= TKP_THUMB && part <= TKP_THUMBRIGHT) { bool vert = part == TKP_THUMBVERT || part == TKP_THUMBLEFT || part == TKP_THUMBRIGHT; Glass(g, r, Pick(state, TUS_HOT, TUS_PRESSED, TUS_DISABLED), 3 * k, vert); return true; }
        return false;
    case Tip:
        if (part == TTP_STANDARD || part == TTP_BALLOON) { RectF b = r; b.Width -= 1; b.Height -= 1; LinearGradientBrush br(RectF(r.X, r.Y - 1, r.Width, r.Height + 2), C(0xFFFFFF), C(0xE4E8F2), LinearGradientModeVertical); g.FillRectangle(&br, r); Pen e(C(0x767676)); g.DrawRectangle(&e, b); return true; }
        return false;
    case Menu:
        if (part == MENU_POPUPBACKGROUND) { SolidBrush b(C(0xF4F6F8)); g.FillRectangle(&b, r); return true; }
        if (part == MENU_POPUPITEM && state == MPI_HOT) { RectF q = r; q.Inflate(-2 * k, 0); Soft(g, q, 0xAECFF7, 0xF1F7FE, 0xD8E9FC, 3 * k); return true; }
        if (part == MENU_POPUPGUTTER) { SolidBrush b(C(0xEDF2F6)); g.FillRectangle(&b, r); Pen d(C(0xD6DFE6)), w(C(0xFFFFFF)); float x = r.GetRight() - 2; g.DrawLine(&d, x, r.Y, x, r.GetBottom()); g.DrawLine(&w, x + 1, r.Y, x + 1, r.GetBottom()); return true; }
        if (part == MENU_POPUPSEPARATOR) { Pen d(C(0xD6DFE6)), w(C(0xFFFFFF)); float y = r.Y + (float)(int)(r.Height / 2); g.DrawLine(&d, r.X, y, r.GetRight(), y); g.DrawLine(&w, r.X, y + 1, r.GetRight(), y + 1); return true; }
        if (part == MENU_POPUPCHECKBACKGROUND && state != MCB_DISABLED) { RectF q = r; q.Inflate(-1 * k, -1 * k); Soft(g, q, 0xAECFF7, 0xF1F7FE, 0xD8E9FC, 3 * k); return true; }
        if (part == MENU_BARITEM && (state == MBI_HOT || state == MBI_PUSHED)) { Soft(g, r, 0x99C0EA, state == MBI_HOT ? 0xF4F9FE : 0xD9E8F8, state == MBI_HOT ? 0xD5E7FA : 0xC4DAF3, 2 * k); return true; }
        return false;
    }
    return false;
}
