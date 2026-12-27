using System.Drawing;
using FrutigerAero;
using Xunit;

namespace FrutigerAero.Tests
{
    public class MoveSizeTests
    {
        static RECT R(int l, int t, int w, int h) => new RECT { Left = l, Top = t, Right = l + w, Bottom = t + h };
        static readonly RECT Screen = R(0, 0, 1920, 1200), Work = R(0, 0, 1920, 1152), None = R(0, 0, 0, 0);
        static MoveSize Make(int part, Point at, RECT now, RECT? normal = null, bool snaps = true) => new MoveSize(part, at, now, normal ?? now, 300, 200, snaps, None);
        static string S(RECT r) => r.Left + "," + r.Top + " " + r.Width + "x" + r.Height;

        [Fact] public void A_trembling_click_is_not_a_move() { var m = Make(2, new Point(500, 90), R(400, 100, 800, 600)); Assert.False(m.Begin(new Point(502, 91), 4)); Assert.True(m.Begin(new Point(505, 91), 4)); Assert.True(m.Begin(new Point(500, 90), 4)); }
        [Fact] public void The_window_follows_the_pointer_exactly() { var r = R(400, 100, 800, 600); var m = Make(2, new Point(500, 90), r); m.Begin(new Point(560, 60), 4); m.Follow(new Point(560, 60), r); Assert.Equal("460,70 800x600", S(m.Now)); Assert.False(m.Resizes); }
        [Fact] public void On_a_display_of_another_scale_the_pointer_keeps_its_place_on_the_title() { var m = Make(2, new Point(800, 90), R(400, 100, 800, 600)); m.Begin(new Point(1000, 90), 4); m.Follow(new Point(1000, 90), R(600, 100, 1200, 900)); Assert.Equal("400,100 1200x900", S(m.Now)); }
        [Fact]
        public void A_snapped_window_gets_its_size_back_when_pulled_away()
        {
            var snapped = R(0, 30, 960, 1100); var m = Make(2, new Point(480, 10), snapped, R(300, 200, 600, 400)); Assert.True(m.Resizes); m.Begin(new Point(500, 40), 4); m.Follow(new Point(500, 40), snapped); Assert.Equal("200,60 600x400", S(m.Now)); Assert.Equal("300,200 600x400", S(m.Origin));
            m.Follow(new Point(520, 40), m.Now); Assert.Equal("220,60 600x400", S(m.Now)); Assert.False(m.Resizes); // once is enough
        }
        [Theory]
        [InlineData(10, 50, 0, "450,100 750x600")] [InlineData(11, 50, 9, "400,100 850x600")] [InlineData(12, 0, -20, "400,80 800x620")] [InlineData(15, 0, 30, "400,100 800x630")]
        [InlineData(13, 10, 10, "410,110 790x590")] [InlineData(17, 10, 10, "400,100 810x610")] [InlineData(14, -10, 20, "400,120 790x580")] [InlineData(16, -10, 20, "390,100 810x620")]
        [InlineData(10, 900, 0, "900,100 300x600")] [InlineData(11, -900, 0, "400,100 300x600")] [InlineData(12, 0, 900, "400,500 800x200")] [InlineData(15, 0, -900, "400,100 800x200")]
        public void Edges_move_alone_and_stop_at_the_smallest_size(int part, int dx, int dy, string to) { var r = R(400, 100, 800, 600); var m = Make(part, new Point(0, 0), r); m.Begin(new Point(dx, dy), 1); m.Follow(new Point(dx, dy), r); Assert.Equal(to, S(m.Now)); }
        [Theory]
        [InlineData(0, 600, Snap.Left)] [InlineData(1919, 600, Snap.Right)] [InlineData(900, 0, Snap.Maximise)] [InlineData(0, 20, Snap.TopLeft)] [InlineData(1919, 1199, Snap.BottomRight)] [InlineData(1919, 5, Snap.TopRight)] [InlineData(0, 1190, Snap.BottomLeft)] [InlineData(900, 600, Snap.None)] [InlineData(900, 1199, Snap.None)]
        public void The_edges_of_the_screen_catch_the_window(int x, int y, Snap s)
        {
            var at = new Point(x, y); var m = Make(2, new Point(950, 500), R(400, 100, 800, 600)); Assert.Equal(Snap.None, m.Aim(at, Screen)); m.Begin(at, 4); Assert.Equal(s, m.Aim(at, Screen));
            var off = Make(2, new Point(950, 500), R(400, 100, 800, 600), null, false); off.Begin(at, 4); Assert.Equal(Snap.None, off.Aim(at, Screen)); // when it is switched off in Windows
            var edge = Make(11, new Point(950, 500), R(400, 100, 800, 600)); edge.Begin(at, 1); Assert.Equal(Snap.None, edge.Aim(at, Screen));
        }
        [Fact]
        public void A_dropped_window_and_its_frame_fill_the_area_together()
        {
            Assert.Equal("0,0 960x1152", S(MoveSize.Area(Snap.Left, Work))); Assert.Equal("960,576 960x576", S(MoveSize.Area(Snap.BottomRight, Work))); Assert.Equal(S(Work), S(MoveSize.Area(Snap.Maximise, Work)));
            var m = new MoveSize(2, new Point(5, 5), R(0, 0, 800, 600), R(0, 0, 800, 600), 100, 100, true, new RECT { Left = 7, Top = 0, Right = 7, Bottom = 7 }); Assert.Equal("0,30 960x1122", S(m.Inside(R(0, 0, 960, 1152), 30, 7)));
        }
        [Fact] public void Breaking_off_puts_everything_back() { var r = R(400, 100, 800, 600); var m = Make(2, new Point(500, 90), r); m.Begin(new Point(0, 600), 4); m.Follow(new Point(0, 600), r); m.Aim(new Point(0, 600), Screen); m.Cancel(); Assert.Equal(S(r), S(m.Now)); Assert.Equal(Snap.None, m.Place); Assert.True(m.Resizes); }
    }
}
