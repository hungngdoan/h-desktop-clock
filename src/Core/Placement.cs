using System;
using System.Collections.Generic;
using System.Linq;

namespace DesktopClock.Core
{
    public struct PxRect
    {
        public int X, Y, W, H;
        public PxRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public int Right { get { return X + W; } }
        public int Bottom { get { return Y + H; } }
        public override string ToString() { return X + "," + Y + " " + W + "x" + H; }
    }

    public enum Corner { None, TopLeft, TopRight, BottomLeft, BottomRight }

    /// <summary>Pure geometry for moving and resizing, in physical pixels.</summary>
    public static class Placement
    {
        /// <summary>Which corner grip a point is on. Grips shrink with the clock so that a tiny one can still be dragged.</summary>
        public static Corner HitCorner(double x, double y, double w, double h)
        {
            double g = Math.Max(5, Math.Min(26, Math.Min(w, h) * 0.28));
            bool l = x < g, r = x >= w - g, t = y < g, b = y >= h - g;
            if (t && l) return Corner.TopLeft;
            if (t && r) return Corner.TopRight;
            if (b && l) return Corner.BottomLeft;
            if (b && r) return Corner.BottomRight;
            return Corner.None;
        }

        /// <summary>Resizes from a corner. The opposite corner stays put and the proportions follow widthForHeight.</summary>
        public static PxRect Resize(PxRect start, Corner corner, int dx, int dy, double minH, double maxH, Func<double, double> widthForHeight, out double height)
        {
            bool left = corner == Corner.TopLeft || corner == Corner.BottomLeft;
            bool top = corner == Corner.TopLeft || corner == Corner.TopRight;
            double byHeight = start.H + (top ? -dy : dy);
            double byWidth = (start.W + (left ? -dx : dx)) * (double)start.H / start.W;
            height = Math.Max(minH, Math.Min(maxH, Math.Max(byHeight, byWidth)));
            int h = (int)Math.Round(height), w = (int)Math.Round(widthForHeight(height));
            return new PxRect(left ? start.Right - w : start.X, top ? start.Bottom - h : start.Y, w, h);
        }

        public static PxRect AroundCenter(PxRect r, int w, int h)
        {
            return new PxRect((int)Math.Round(r.X + (r.W - w) / 2.0), (int)Math.Round(r.Y + (r.H - h) / 2.0), w, h);
        }

        /// <summary>New size, keeping whichever side is nearer the screen edge where it is, so a clock parked on the right stays there. A clock that was fully on the screen stays fully on it.</summary>
        public static PxRect KeepEdge(PxRect r, int w, int h, PxRect screen)
        {
            bool right = r.X + r.W / 2 > screen.X + screen.W / 2, bottom = r.Y + r.H / 2 > screen.Y + screen.H / 2;
            int x = right ? r.Right - w : r.X;
            if (r.X >= screen.X && r.Right <= screen.Right) x = Math.Max(screen.X, Math.Min(x, screen.Right - w));
            return new PxRect(x, bottom ? r.Bottom - h : r.Y, w, h);
        }

        /// <summary>A free spot for a new clock: below the one it copies, or above it, or slightly offset when there is no room.</summary>
        public static PxRect Near(PxRect r, PxRect area, IList<PxRect> taken, int gap)
        {
            foreach (int way in new[] { 1, -1 })
                for (int y = r.Y + way * (r.H + gap); y >= area.Y && y + r.H <= area.Bottom; y += way * (r.H + gap))
                    if (!taken.Any(t => r.X < t.Right && t.X < r.Right && y < t.Bottom && t.Y < y + r.H)) return new PxRect(r.X, y, r.W, r.H);
            return new PxRect(r.X - gap * 3, r.Y + gap * 3, r.W, r.H);
        }

        /// <summary>One of nine spots on a screen. Column and row run from 0 to 2.</summary>
        public static PxRect Dock(PxRect r, PxRect area, int column, int row, int gap)
        {
            int x = column == 0 ? area.X + gap : column == 1 ? area.X + (area.W - r.W) / 2 : area.Right - r.W - gap;
            int y = row == 0 ? area.Y + gap : row == 1 ? area.Y + (area.H - r.H) / 2 : area.Bottom - r.H - gap;
            return new PxRect(x, y, r.W, r.H);
        }

        /// <summary>True when enough of the clock is inside the area to see it and grab it.</summary>
        public static bool IsReachable(PxRect r, PxRect area)
        {
            int w = Math.Min(r.Right, area.Right) - Math.Max(r.X, area.X), h = Math.Min(r.Bottom, area.Bottom) - Math.Max(r.Y, area.Y);
            return w >= Math.Min(r.W, 40) && h >= Math.Min(r.H, 24);
        }
    }
}
