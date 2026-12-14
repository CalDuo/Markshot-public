using System.Windows;

namespace Markshot;
public static class PixelGeometry
{
    public static Int32Rect Selection(Point start, Point end, Size display, Size pixels)
    {
        if (display.Width <= 0 || display.Height <= 0 || pixels.Width <= 0 || pixels.Height <= 0) return Int32Rect.Empty;
        int width = checked((int)pixels.Width), height = checked((int)pixels.Height);
        double sx = width / display.Width, sy = height / display.Height;
        int left = (int)Math.Floor(SnapRoundoff(Math.Clamp(Math.Min(start.X, end.X) * sx, 0, width)));
        int top = (int)Math.Floor(SnapRoundoff(Math.Clamp(Math.Min(start.Y, end.Y) * sy, 0, height)));
        int right = (int)Math.Ceiling(SnapRoundoff(Math.Clamp(Math.Max(start.X, end.X) * sx, 0, width)));
        int bottom = (int)Math.Ceiling(SnapRoundoff(Math.Clamp(Math.Max(start.Y, end.Y) * sy, 0, height)));
        return new Int32Rect(left, top, right - left, bottom - top);
    }

    private static double SnapRoundoff(double value)
    {
        // Inverse/forward DPI arithmetic can land a few ULPs outside an integer.
        // Stabilize only that numerical boundary; keep real fractions outward.
        double nearest = Math.Round(value);
        double tolerance = 4 * (Math.BitIncrement(nearest) - nearest);
        return Math.Abs(value - nearest) <= tolerance ? nearest : value;
    }
}
