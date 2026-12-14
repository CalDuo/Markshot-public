using System.Windows;

namespace Markshot;
using System.Windows.Media;

public sealed class FreehandGeometry
{
    public IReadOnlyList<IReadOnlyList<Point>> Fragments { get; }
    internal Rect Bounds { get; }
    private readonly StreamGeometry drawing;
    internal FreehandGeometry(IEnumerable<IEnumerable<Point>> fragments)
    {
        Fragments = Array.AsReadOnly(fragments.Select(f => (IReadOnlyList<Point>)Array.AsReadOnly(f.ToArray())).ToArray());
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        drawing = new StreamGeometry();
        using (var context = drawing.Open())
        {
            foreach (var fragment in Fragments)
            {
                context.BeginFigure(fragment[0], false, false);
                for (int i = 0; i < fragment.Count; i++)
                {
                    var p = fragment[i]; minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
                    if (i > 0) context.LineTo(p, true, false);
                }
            }
        }
        Bounds = new Rect(new Point(minX, minY), new Point(maxX, maxY)); drawing.Freeze();
    }
    internal StreamGeometry Drawing() => drawing;
    internal bool HitTest(Point point, double tolerance)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) || !double.IsFinite(tolerance) || tolerance < 0) return false;
        foreach (var fragment in Fragments) for (int i = 1; i < fragment.Count; i++)
        {
            var a = fragment[i - 1]; var delta = fragment[i] - a; double length = delta.LengthSquared;
            double t = length == 0 ? 0 : Math.Clamp(Vector.Multiply(point - a, delta) / length, 0, 1);
            if ((point - (a + delta * t)).LengthSquared <= tolerance * tolerance) return true;
        }
        return false;
    }
    internal FreehandGeometry Translate(double dx, double dy) => new(Fragments.Select(f => f.Select(p => new Point(p.X + dx, p.Y + dy))));
    internal FreehandGeometry? Clip(Rect rect)
    {
        var result = new List<List<Point>>();
        foreach (var fragment in Fragments)
        {
            List<Point>? current = null;
            for (int i = 1; i < fragment.Count; i++)
            {
                if (!ClipSegment(fragment[i - 1], fragment[i], rect, out var a, out var b) || a == b) { current = null; continue; }
                a.Offset(-rect.X, -rect.Y); b.Offset(-rect.X, -rect.Y);
                if (current == null || current[^1] != a) { current = new List<Point> { a, b }; result.Add(current); }
                else if (current[^1] != b) current.Add(b);
            }
        }
        return result.Count == 0 ? null : new FreehandGeometry(result);
    }
    private static bool ClipSegment(Point a, Point b, Rect r, out Point start, out Point end)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, low = 0, high = 1;
        bool Edge(double p, double q) { if (p == 0) return q >= 0; double t = q / p; if (p < 0) { if (t > high) return false; low = Math.Max(low, t); } else { if (t < low) return false; high = Math.Min(high, t); } return true; }
        bool hit = Edge(-dx, a.X - r.Left) && Edge(dx, r.Right - a.X) && Edge(-dy, a.Y - r.Top) && Edge(dy, r.Bottom - a.Y);
        start = new Point(a.X + low * dx, a.Y + low * dy); end = new Point(a.X + high * dx, a.Y + high * dy); return hit;
    }
}
