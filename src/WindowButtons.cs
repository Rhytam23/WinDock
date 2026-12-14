// WinDock - the Mac-style close, minimise and zoom buttons at the top-left of WinDock's own windows (SPEC 7).
// Other apps keep the title bars Windows gives them. The buttons are drawn in code; no Apple artwork is used.
using System;
using System.Drawing;

namespace WinDock
{
    public static class WindowButtons
    {
        public const int Close = 0, Minimize = 1, Zoom = 2;
        const float Diameter = 12, Step = 20;

        /// <summary>The three button circles, starting at (x, y), scaled by u.</summary>
        public static RectangleF[] Rects(float x, float y, float u)
        {
            float d = Diameter * u, step = Step * u;
            return new[]
            {
                new RectangleF(x, y, d, d),
                new RectangleF(x + step, y, d, d),
                new RectangleF(x + step * 2, y, d, d),
            };
        }

        /// <summary>The button under p, or -1.</summary>
        public static int HitTest(RectangleF[] rs, PointF p)
        {
            for (int i = 0; i < rs.Length; i++)
                if (rs[i].Contains(p)) return i;
            return -1;
        }

        /// <summary>True when p is over the group, which is when the glyphs show.</summary>
        public static bool Hot(RectangleF[] rs, PointF p)
        {
            RectangleF group = RectangleF.Union(rs[Close], rs[Zoom]);
            group.Inflate(4, 4);
            return group.Contains(p);
        }

        /// <summary>
        /// Draws the buttons. A button with enabled[i] false is drawn grey with no glyph. Colours show when the
        /// window is active or the group is hot, as on the Mac.
        /// </summary>
        public static void Draw(Graphics g, RectangleF[] rs, bool active, bool hot, bool[] enabled, float u)
        {
            Color[] lit = { Color.FromArgb(255, 95, 87), Color.FromArgb(254, 188, 46), Color.FromArgb(40, 200, 64) };
            Color idle = Theme.Current.Dark ? Color.FromArgb(80, 80, 84) : Color.FromArgb(205, 205, 208);
            for (int i = 0; i < rs.Length; i++)
            {
                bool on = (active || hot) && enabled[i];
                using (var b = new SolidBrush(on ? lit[i] : idle)) g.FillEllipse(b, rs[i]);
                using (var pen = new Pen(Color.FromArgb(40, 0, 0, 0), 1)) g.DrawEllipse(pen, rs[i]);
                if (!hot || !enabled[i]) continue;

                RectangleF r = rs[i];
                float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, k = r.Width * 0.24f;
                using (var pen = new Pen(Color.FromArgb(150, 0, 0, 0), Math.Max(1.2f, 1.3f * u)))
                {
                    if (i == Close)
                    {
                        g.DrawLine(pen, cx - k, cy - k, cx + k, cy + k);
                        g.DrawLine(pen, cx - k, cy + k, cx + k, cy - k);
                    }
                    else if (i == Minimize)
                    {
                        g.DrawLine(pen, cx - k * 1.2f, cy, cx + k * 1.2f, cy);
                    }
                    else
                    {
                        using (var fill = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                        {
                            g.FillPolygon(fill, new[] { new PointF(cx - k * 1.1f, cy - k * 1.1f), new PointF(cx + k * 0.5f, cy - k * 1.1f), new PointF(cx - k * 1.1f, cy + k * 0.5f) });
                            g.FillPolygon(fill, new[] { new PointF(cx + k * 1.1f, cy + k * 1.1f), new PointF(cx - k * 0.5f, cy + k * 1.1f), new PointF(cx + k * 1.1f, cy - k * 0.5f) });
                        }
                    }
                }
            }
        }
    }
}
