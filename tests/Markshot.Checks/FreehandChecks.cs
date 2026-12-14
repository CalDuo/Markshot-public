using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Markshot;

namespace Markshot.Checks;

internal static partial class Program
{
    private static Point[][] StrokePoints(Mark mark) => mark.Geometry!.Fragments.Select(f => f.ToArray()).ToArray();
    private static void SameStroke(Mark mark, params Point[][] expected)
    {
        var actual = StrokePoints(mark);
        Check(actual.Length == expected.Length, $"Fragment count {actual.Length}, expected {expected.Length}");
        for (int i = 0; i < actual.Length; i++)
            Check(actual[i].SequenceEqual(expected[i]), $"Fragment {i} differs: {string.Join("; ", actual[i])}");
    }
    private static void FreehandValidation()
    {
        var s = new Session(Solid(100, 80));
        var horizontal = s.AddFreehand([new(10, 20), new(20, 20)]);
        var vertical = s.AddFreehand([new(30, 10), new(30, 20)]);
        Check(horizontal.Shape == MarkShape.Freehand && horizontal.Height == 0 && vertical.Width == 0, "Zero-axis stroke discarded or inflated");
        Check(horizontal.Badge == 1 && vertical.Badge == 2 && horizontal.Id != vertical.Id, "Stroke numbering/identity wrong");
        SameStroke(horizontal, new Point[] { new(10, 20), new(20, 20) });
        SameStroke(vertical, new Point[] { new(30, 10), new(30, 20) });
        var png = Decode(Renderer.Png(Renderer.Marked(s)));
        Check(png.PixelWidth == 100 && png.PixelHeight == 80, "Zero-axis PNG resized");
        foreach (Point[] invalid in new Point[][] { [], [new(1, 1)], [new(1, 1), new(1, 1)], [new(double.NaN, 2), new(2, 3)], [new(1, 1), new(double.PositiveInfinity, 3)] })
        {
            var empty = new Session(Solid()); bool threw = false;
            try { empty.AddFreehand(invalid); } catch (ArgumentException) { threw = true; }
            Check(threw && empty.Marks.Count == 0 && !empty.CanUndo, "Invalid stroke changed state/history");
        }
        var clamped = new Session(Solid(100, 80)).AddFreehand([new(-5, 10), new(110, 10)]);
        SameStroke(clamped, new Point[] { new(0, 10), new(100, 10) });
    }
    private static void FreehandHistory()
    {
        var samples = new List<Point> { new(10, 20), new(30, 40), new(70, 20) };
        var expected = samples.ToArray();
        var s = new Session(Solid()); var mark = s.AddFreehand(samples, "original Ω\nsecond line");
        samples[0] = new(299, 199); samples.Clear(); SameStroke(mark, expected);
        bool readOnly = false;
        try { ((IList<Point>)mark.Geometry!.Fragments[0])[0] = new(9, 9); } catch (NotSupportedException) { readOnly = true; }
        Check(readOnly, "Public point collection can mutate history");
        readOnly = false;
        try { ((IList<IReadOnlyList<Point>>)mark.Geometry!.Fragments).Clear(); } catch (NotSupportedException) { readOnly = true; }
        Check(readOnly, "Public fragments can mutate history");
        s.Update(mark with { Note = "current 日本語\n😀", Badge = 999 });
        var revised = s.Marks.Single(); Check(revised.Id == mark.Id && revised.Badge == mark.Badge, "Note revision replaced stable identity");
        s.MoveFreehand(mark.Id, 15, 10); var moved = s.Marks.Single();
        Check(moved.Note == revised.Note && moved.Id == mark.Id && moved.Badge == mark.Badge, "Movement lost numbered note");
        s.Delete(mark.Id); Check(s.Marks.Count == 0, "Stroke deletion failed");
        s.Undo(); SameStroke(s.Marks.Single(), expected.Select(p => new Point(p.X + 15, p.Y + 10)).ToArray());
        s.Undo(); SameStroke(s.Marks.Single(), expected); Check(s.Marks.Single().Note == revised.Note, "Move undo lost note revision");
        s.Undo(); Check(s.Marks.Single() == mark, "Note undo lost original immutable mark");
        s.Undo(); Check(s.Marks.Count == 0, "One stroke was not one history entry");
        s.Redo(); SameStroke(s.Marks.Single(), expected); s.Redo(); s.Redo(); s.Redo();
        Check(s.Marks.Count == 0, "Redo sequence diverged");
        s.Undo(); s.Update(s.Marks.Single() with { Note = "new branch" }); Check(!s.CanRedo, "Stroke revision retained stale redo");
    }
    private static void FreehandMove()
    {
        var s = new Session(Solid(100, 80)); var mark = s.AddFreehand([new(5, 5), new(15, 10)], "move");
        s.MoveFreehand(mark.Id, -10, -10); SameStroke(s.Marks.Single(), new Point[] { new(0, 0), new(10, 5) });
        s.MoveFreehand(mark.Id, 500, 500); SameStroke(s.Marks.Single(), new Point[] { new(90, 75), new(100, 80) });
        s.Undo(); SameStroke(s.Marks.Single(), new Point[] { new(0, 0), new(10, 5) });
        s.Undo(); Check(s.Marks.Single() == mark, "Movement undo changed original geometry/identity");
        s.Redo(); s.Redo(); Check(s.Marks.Single().Note == "move", "Movement redo lost note");
    }
    private static void FreehandCropFragments()
    {
        var s = new Session(Solid(20, 10));
        Point[] points = [new(1, 2), new(4, 2), new(14, 2), new(14, 8), new(4, 8), new(1, 8)];
        var mark = s.AddFreehand(points, "split Ω\nretained"); var crop = new Rect(2, 0, 10, 10);
        Check(s.MarksLostByCrop(crop) == 0, "Retained split stroke counted lost");
        s.Crop(crop); var clipped = s.Marks.Single();
        SameStroke(clipped, [new(0, 2), new(2, 2), new(10, 2)], [new(10, 8), new(2, 8), new(0, 8)]);
        Check(clipped.Id == mark.Id && clipped.Badge == mark.Badge && clipped.Note == mark.Note, "Crop lost stable numbered note");
        Check(!clipped.Geometry!.HitTest(new Point(10, 5), 0.1), "Crop invented connector across removed path");
        s.Undo(); SameStroke(s.Marks.Single(), points); Check(s.Image.PixelWidth == 20, "Crop undo lost source dimensions");
        s.Redo(); SameStroke(s.Marks.Single(), StrokePoints(clipped));
    }
    private static void FreehandCropLoss()
    {
        var s = new Session(Solid(20, 10));
        var outside = s.AddFreehand([new(1, 1), new(10, 1), new(10, 9), new(1, 9)], "outside path, overlapping bounds");
        var inside = s.AddFreehand([new(4, 5), new(8, 5)], "crossing segment");
        var crop = new Rect(5, 4, 2, 2);
        Check(s.MarksLostByCrop(crop) == 1, "Bounds-only crop preflight silently loses path note");
        s.Crop(crop); Check(s.Marks.Single().Id == inside.Id, "Crop kept/lost wrong path");
        SameStroke(s.Marks.Single(), new Point[] { new(0, 1), new(2, 1) });
        s.Undo(); Check(s.Marks.Single(m => m.Id == outside.Id).Note == outside.Note, "Crop undo lost outside note");
    }
    private static void FreehandHitTest()
    {
        var s = new Session(Solid()); var mark = s.AddFreehand([new(20, 20), new(100, 20), new(100, 100)]);
        Check(mark.Geometry!.HitTest(new Point(70, 20), 1), "Horizontal segment not selectable");
        Check(mark.Geometry.HitTest(new Point(100, 70), 1), "Vertical segment not selectable");
        Check(!mark.Geometry.HitTest(new Point(50, 60), 7), "Empty bounding-box interior selects stroke");
        Check(mark.Geometry.HitTest(new Point(70, 23), 4) && !mark.Geometry.HitTest(new Point(70, 23), 2), "Physical hit tolerance ignored");
        var diagonal = s.AddFreehand([new(20, 20), new(100, 100)]);
        Check(diagonal.Geometry!.HitTest(new Point(60, 60), 1) && !diagonal.Geometry.HitTest(new Point(60, 80), 2), "Diagonal projection hit test wrong");
    }
    private static void FreehandRendering()
    {
        var s = new Session(Solid()); s.Redact(new Rect(200, 140, 30, 30));
        s.AddFreehand([new(20, 80), new(60, 80), new(60, 120), new(120, 120)], "yellow Ω\nno fill");
        var marked = Renderer.Marked(s); var review = Renderer.Review(s); var png = Decode(Renderer.Png(marked));
        foreach (var image in new[] { marked, review, png })
        {
            var stroke = Pixel(image, 60, 100);
            Check(stroke.R > 230 && stroke.G > 180 && stroke.B < 40, "Yellow stroke missing from image output");
            Check(Pixel(image, 90, 90) == Pixel(s.Image, 90, 90), "Freehand erroneously fills its bounds");
            Check(Pixel(image, 180, 150) == Pixel(s.Image, 180, 150), "Unmarked source pixel changed");
            Check(Pixel(image, 210, 150) == Colors.Black, "Freehand output bypassed sanitized pixels");
        }
        Check(marked.PixelWidth == 300 && marked.PixelHeight == 200 && png.PixelWidth == 300 && png.PixelHeight == 200, "Freehand output resized source");
        File.WriteAllBytes(Path.Combine(output, "freehand-marked.png"), Renderer.Png(marked));
        File.WriteAllBytes(Path.Combine(output, "freehand-review.png"), Renderer.Png(review));
    }
    private static void FreehandBundle()
    {
        var s = new Session(Solid()); s.Redact(new Rect(200, 140, 30, 30)); s.Crop(new Rect(5, 5, 250, 180));
        var mark = s.AddFreehand([new(20, 80), new(60, 80), new(60, 120), new(120, 120)], "complete Ω\n日本語 😀");
        string path = Bundle.Save(s, output);
        Check(Directory.GetFiles(path).Select(Path.GetFileName).Order().SequenceEqual(new[] { "manifest.json", "marked.png", "notes.md" }), "Freehand bundle leaked unexpected payload");
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(path, "manifest.json"))); var root = json.RootElement;
        Check(root.GetProperty("schemaVersion").GetInt32() == 2, "Freehand metadata not versioned");
        Check(root.GetProperty("sourceWidth").GetInt32() == 300 && root.GetProperty("sourceHeight").GetInt32() == 200 && root.GetProperty("outputWidth").GetInt32() == 250 && root.GetProperty("outputHeight").GetInt32() == 180, "Freehand dimensions stale");
        var serialized = root.GetProperty("marks")[0];
        Check(serialized.GetProperty("id").GetGuid() == mark.Id && serialized.GetProperty("badge").GetInt32() == mark.Badge && serialized.GetProperty("note").GetString() == mark.Note && serialized.GetProperty("shape").GetString() == "freehand", "Freehand metadata lost identity/type/note");
        var fragments = serialized.GetProperty("fragments").EnumerateArray().Select(f => f.EnumerateArray().Select(p => new Point(p.GetProperty("x").GetDouble(), p.GetProperty("y").GetDouble())).ToArray()).ToArray();
        SameStroke(mark, fragments);
        Check(File.ReadAllText(Path.Combine(path, "notes.md")).Contains(mark.Note, StringComparison.Ordinal), "Freehand bundle truncated notes");
        var image = Decode(File.ReadAllBytes(Path.Combine(path, "marked.png")));
        Check(image.PixelWidth == 250 && image.PixelHeight == 180 && Pixel(image, 205, 145) == Colors.Black, "Freehand bundle leaked unredacted/cropped source");
        Check(Pixel(image, 60, 100).R > 230 && Pixel(image, 60, 100).B < 40, "Bundle PNG omitted stroke");
        s.Crop(new Rect(30, 70, 80, 80));
        string croppedPath = Bundle.Save(s, output);
        using var croppedJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(croppedPath, "manifest.json")));
        var croppedFragments = croppedJson.RootElement.GetProperty("marks")[0].GetProperty("fragments").EnumerateArray().Select(f => f.EnumerateArray().Select(p => new Point(p.GetProperty("x").GetDouble(), p.GetProperty("y").GetDouble())).ToArray()).ToArray();
        SameStroke(s.Marks.Single(), croppedFragments);
    }
}
