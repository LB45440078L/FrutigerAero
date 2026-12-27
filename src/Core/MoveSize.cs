using System;
using System.Drawing;

namespace FrutigerAero
{
    public enum Snap { None, Maximise, Left, Right, TopLeft, TopRight, BottomLeft, BottomRight }

    /// <summary>
    /// The arithmetic of moving and sizing a window with the mouse, without any window: where it belongs while the pointer moves, and which part of the screen
    /// it would take if it were dropped now. Parts have the numbers Windows uses: 2 is the title bar, 10 to 17 are the edges and corners.
    /// </summary>
    public sealed class MoveSize
    {
        readonly Point _from; readonly RECT _start, _normal, _border; readonly int _minW, _minH; readonly bool _snaps, _wasSnapped; bool _changed;
        public readonly int Part; public bool Started { get; private set; } public RECT Now { get; private set; } public Snap Place { get; private set; } public Point Last { get; private set; }
        /// <summary>The size changes too: a snapped window gets its former size back as soon as it is pulled away.</summary>
        public bool Resizes { get; private set; }
        /// <summary>Where the window was, in its ordinary size.</summary>
        public RECT Origin => _wasSnapped ? _normal : _start;

        /// <param name="normal">The former place of a snapped window; the same as <paramref name="now"/> for all others.</param>
        /// <param name="border">How far the window reaches invisibly beyond what is seen, on each side.</param>
        public MoveSize(int part, Point at, RECT now, RECT normal, int minWidth, int minHeight, bool snaps, RECT border)
        {
            Part = part; _from = Last = at; _start = Now = now; _normal = normal; _minW = minWidth; _minH = minHeight; _snaps = snaps && part == 2; _border = border; _wasSnapped = part == 2 && (normal.Width != now.Width || normal.Height != now.Height) && normal.Width > 0; Resizes = part != 2 || _wasSnapped;
        }
        /// <summary>A click that trembles by a pixel or two is not a move.</summary>
        public bool Begin(Point at, int threshold) { if (!Started && (Math.Abs(at.X - _from.X) >= threshold || Math.Abs(at.Y - _from.Y) >= threshold)) Started = true; return Started; }

        /// <param name="actual">Where the window is at this moment. Its size may have changed on the way, for instance on a display of another scale.</param>
        public void Follow(Point at, RECT actual)
        {
            Last = at; int dx = at.X - _from.X, dy = at.Y - _from.Y; if (Part == 2)
            {
                int w = _start.Width, h = _start.Height; if (_wasSnapped) { if (actual.Width != _start.Width || actual.Height != _start.Height) _changed = true; w = _changed ? actual.Width : _normal.Width; h = _changed ? actual.Height : _normal.Height; Resizes = !_changed; } else { w = actual.Width; h = actual.Height; }
                int left = w == _start.Width ? _start.Left + dx : at.X - (int)Math.Round((_from.X - _start.Left) / (double)Math.Max(1, _start.Width) * w); Now = new RECT { Left = left, Top = _start.Top + dy, Right = left + w, Bottom = _start.Top + dy + h }; return;
            }
            var r = _start; bool l = Part == 10 || Part == 13 || Part == 16, ri = Part == 11 || Part == 14 || Part == 17, t = Part == 12 || Part == 13 || Part == 14, b = Part == 15 || Part == 16 || Part == 17;
            if (l) r.Left = Math.Min(r.Left + dx, r.Right - _minW); if (ri) r.Right = Math.Max(r.Right + dx, r.Left + _minW); if (t) r.Top = Math.Min(r.Top + dy, r.Bottom - _minH); if (b) r.Bottom = Math.Max(r.Bottom + dy, r.Top + _minH); Now = r;
        }
        public void Cancel() { Now = _start; Resizes = true; Place = Snap.None; }

        /// <summary>What dropping the window here would do.</summary>
        public Snap Aim(Point at, RECT monitor)
        {
            if (!_snaps || !Started) return Place = Snap.None; const int near = 2; int corner = monitor.Height / 8; bool l = at.X <= monitor.Left + near, r = at.X >= monitor.Right - 1 - near, t = at.Y <= monitor.Top + near, up = at.Y < monitor.Top + corner, down = at.Y >= monitor.Bottom - corner;
            return Place = l ? up ? Snap.TopLeft : down ? Snap.BottomLeft : Snap.Left : r ? up ? Snap.TopRight : down ? Snap.BottomRight : Snap.Right : t ? Snap.Maximise : Snap.None;
        }
        public static RECT Area(Snap s, RECT work)
        {
            int x = work.Left + work.Width / 2, y = work.Top + work.Height / 2; var r = work; if (s == Snap.Left || s == Snap.TopLeft || s == Snap.BottomLeft) r.Right = x; if (s == Snap.Right || s == Snap.TopRight || s == Snap.BottomRight) r.Left = x; if (s == Snap.TopLeft || s == Snap.TopRight) r.Bottom = y; if (s == Snap.BottomLeft || s == Snap.BottomRight) r.Top = y; return r;
        }
        /// <summary>The place of the window itself when it and its glass frame together fill this area.</summary>
        public RECT Inside(RECT area, int strip, int side) => new RECT { Left = area.Left + side - _border.Left, Top = area.Top + strip - _border.Top, Right = area.Right - side + _border.Right, Bottom = area.Bottom - side + _border.Bottom };
    }
}
