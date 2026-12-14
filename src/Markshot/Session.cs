using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Markshot;

public enum MarkShape { Rectangle, Ellipse, Freehand }
public enum Decision { Pending, Accepted, Rejected }
public sealed record Mark(Guid Id, int Badge, MarkShape Shape, double X, double Y, double Width, double Height, string Note)
{
    public FreehandGeometry? Geometry { get; init; }
    public Decision Decision { get; init; }
}

// All coordinates are physical pixels in the current sanitized base image.
public sealed class Session : IAnnotationState
{
    private sealed record Snapshot(BitmapSource Image, List<Mark> Marks, int NextBadge);
    private readonly Stack<Snapshot> undo = new(), redo = new();
    private List<Mark> marks = new();
    private IReadOnlyList<Mark> marksView;
    private int nextBadge = 1;
    public int NextBadge => nextBadge;
    public BitmapSource Image { get; private set; }
    public int SourceWidth { get; }
    public int SourceHeight { get; }
    public IReadOnlyList<Mark> Marks => marksView;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public Session(BitmapSource image)
    {
        marksView = marks.AsReadOnly(); Image = Normalize(image); SourceWidth = Image.PixelWidth; SourceHeight = Image.PixelHeight;
    }
    // Import the validated current state without reconstructing sensitive undo history.
    internal Session(BitmapSource image, IEnumerable<Mark> annotations, int next, int sourceWidth, int sourceHeight) : this(image)
    {
        marks.AddRange(annotations);
        nextBadge = next;
        SourceWidth = sourceWidth;
        SourceHeight = sourceHeight;
    }
    internal static void CheckSize(BitmapSource image)
    {
        if (image.PixelWidth > 16384 || image.PixelHeight > 16384 || (long)image.PixelWidth * image.PixelHeight > 40_000_000)
            throw new System.IO.InvalidDataException("Use an image up to 40 megapixels and 16,384 pixels per side.");
    }
    private static BitmapSource Normalize(BitmapSource image)
    {
        CheckSize(image);
        var converted = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
        int stride = checked(converted.PixelWidth * 4); byte[] pixels = new byte[checked(stride * converted.PixelHeight)];
        converted.CopyPixels(pixels, stride, 0);
        var result = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        result.Freeze(); return result;
    }
    private Snapshot Current() => new(Image, new List<Mark>(marks), nextBadge);
    private void Save() { undo.Push(Current()); redo.Clear(); }
    private void Restore(Snapshot s) { Image = s.Image; marks = new(s.Marks); marksView = marks.AsReadOnly(); nextBadge = s.NextBadge; }
    public void Undo() { if (undo.Count == 0) return; redo.Push(Current()); Restore(undo.Pop()); }
    public void Redo() { if (redo.Count == 0) return; undo.Push(Current()); Restore(redo.Pop()); }
    public Mark Add(MarkShape shape, Rect rect, string note = "")
    {
        if (shape == MarkShape.Freehand) throw new ArgumentException("Use AddFreehand for a stroke.");
        rect = Clamp(rect); if (rect.Width < 1 || rect.Height < 1) throw new ArgumentException("Mark must have an area.");
        Save(); var mark = new Mark(Guid.NewGuid(), nextBadge++, shape, rect.X, rect.Y, rect.Width, rect.Height, note);
        marks.Add(mark); return mark;
    }
    public Mark AddFreehand(IEnumerable<Point> points, string note = "")
    {
        ArgumentNullException.ThrowIfNull(points);
        var samples = new List<Point>();
        foreach (var point in points)
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y)) throw new ArgumentException("Stroke points must be finite.", nameof(points));
            var p = new Point(Math.Clamp(point.X, 0, Image.PixelWidth), Math.Clamp(point.Y, 0, Image.PixelHeight));
            if (samples.Count == 0 || samples[^1] != p) samples.Add(p);
        }
        if (samples.Count < 2) throw new ArgumentException("Stroke must have nonzero length.", nameof(points));
        var geometry = new FreehandGeometry(new[] { samples }); var bounds = geometry.Bounds;
        Save(); var mark = new Mark(Guid.NewGuid(), nextBadge++, MarkShape.Freehand, bounds.X, bounds.Y, bounds.Width, bounds.Height, note) { Geometry = geometry }; marks.Add(mark); return mark;
    }
    public void MoveFreehand(Guid id, double dx, double dy)
    {
        if (!double.IsFinite(dx) || !double.IsFinite(dy)) throw new ArgumentException("Movement must be finite.");
        int i = marks.FindIndex(m => m.Id == id); if (i < 0 || marks[i].Shape != MarkShape.Freehand || marks[i].Geometry == null) throw new ArgumentException("Unknown freehand mark.", nameof(id));
        var m = marks[i]; dx = Math.Clamp(dx, -m.X, Image.PixelWidth - m.X - m.Width); dy = Math.Clamp(dy, -m.Y, Image.PixelHeight - m.Y - m.Height);
        if (dx == 0 && dy == 0) return;
        var geometry = m.Geometry!.Translate(dx, dy); var bounds = geometry.Bounds; Save(); marks[i] = m with { X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height, Geometry = geometry };
    }
    public void Update(Mark mark)
    {
        int i = marks.FindIndex(m => m.Id == mark.Id); if (i < 0) throw new ArgumentException("Unknown mark.");
        if (marks[i].Shape == MarkShape.Freehand)
        {
            if (mark.Shape != MarkShape.Freehand || !ReferenceEquals(mark.Geometry, marks[i].Geometry) || mark.X != marks[i].X || mark.Y != marks[i].Y || mark.Width != marks[i].Width || mark.Height != marks[i].Height) throw new ArgumentException("Use MoveFreehand to move a stroke.");
            mark = marks[i] with { Note = mark.Note, Decision = mark.Decision }; if (marks[i] == mark) return; Save(); marks[i] = mark; return;
        }
        if (mark.Shape == MarkShape.Freehand || mark.Geometry != null) throw new ArgumentException("Cannot change mark to freehand.");
        Rect r = Clamp(new Rect(mark.X, mark.Y, mark.Width, mark.Height));
        // A crop may retain a positive, sub-pixel part of a mark. Its note must stay editable.
        if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) throw new ArgumentException("Mark must have an area.");
        mark = mark with { Badge = marks[i].Badge, X = r.X, Y = r.Y, Width = r.Width, Height = r.Height };
        if (marks[i] == mark) return; Save(); marks[i] = mark;
    }
    public void Delete(Guid id) { int i = marks.FindIndex(m => m.Id == id); if (i < 0) return; Save(); marks.RemoveAt(i); }
    public Rect Clamp(Rect r) { r.Intersect(new Rect(0, 0, Image.PixelWidth, Image.PixelHeight)); return r.IsEmpty ? Rect.Empty : r; }
    public void Redact(Rect rect)
    {
        rect = PixelCrop(rect); if (rect.IsEmpty || rect.Width == 0 || rect.Height == 0) return;
        var converted = new FormatConvertedBitmap(Image, PixelFormats.Pbgra32, null, 0);
        int stride = checked(Image.PixelWidth * 4); byte[] pixels = new byte[checked(stride * Image.PixelHeight)]; converted.CopyPixels(pixels, stride, 0);
        for (int y = (int)rect.Top; y < (int)rect.Bottom; y++) for (int x = (int)rect.Left; x < (int)rect.Right; x++) { int p = y * stride + x * 4; pixels[p] = pixels[p + 1] = pixels[p + 2] = 0; pixels[p + 3] = 255; }
        var b = BitmapSource.Create(Image.PixelWidth, Image.PixelHeight, 96, 96, PixelFormats.Pbgra32, null, pixels, stride); b.Freeze(); Save(); Image = b;
    }
    // Caller must confirm deletion of marks that lie entirely outside the crop.
    public int MarksLostByCrop(Rect rect) { rect = PixelCrop(rect); if (rect.IsEmpty || rect.Width == 0 || rect.Height == 0) return marks.Count; return marks.Count(m => { if (m.Shape == MarkShape.Freehand) return m.Geometry!.Clip(rect) == null; var clipped = new Rect(m.X, m.Y, m.Width, m.Height); clipped.Intersect(rect); return clipped.IsEmpty || clipped.Width <= 0 || clipped.Height <= 0; }); }
    private Rect PixelCrop(Rect rect)
    {
        rect = Clamp(rect); if (rect.IsEmpty) return Rect.Empty;
        double x = Math.Floor(rect.X), y = Math.Floor(rect.Y), right = Math.Ceiling(rect.Right), bottom = Math.Ceiling(rect.Bottom);
        return new Rect(x, y, right - x, bottom - y);
    }
    public void Crop(Rect rect)
    {
        rect = PixelCrop(rect); if (rect.IsEmpty) return;
        var cropped = new CroppedBitmap(Image, new Int32Rect((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height)); cropped.Freeze();
        var result = new List<Mark>(); foreach (var m in marks) { if (m.Shape == MarkShape.Freehand) { var geometry = m.Geometry!.Clip(rect); if (geometry != null) { var b = geometry.Bounds; result.Add(m with { X = b.X, Y = b.Y, Width = b.Width, Height = b.Height, Geometry = geometry }); } } else { var r = new Rect(m.X, m.Y, m.Width, m.Height); r.Intersect(rect); if (!r.IsEmpty && r.Width > 0 && r.Height > 0) result.Add(m with { X = r.X - rect.X, Y = r.Y - rect.Y, Width = r.Width, Height = r.Height }); } }
        Save(); Image = cropped; marks = result; marksView = marks.AsReadOnly();
    }
}
