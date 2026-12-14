using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Markshot;

public sealed class ReviewTooLargeException : Exception { public ReviewTooLargeException(string message) : base(message) { } }
public static class Renderer
{
    private static readonly Typeface Font = new("Segoe UI");
    private static FormattedText Text(string text, double size, Brush color) => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, size, color, 1.0);
    private static readonly Brush Fill = new SolidColorBrush(Color.FromArgb(65, 255, 220, 0));
    private static readonly Pen Outline = new(Brushes.Gold, 3);
    private static readonly Pen FreehandOutline = new(Brushes.Gold, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    public static BitmapSource Marked(IAnnotationState session)
    {
        int w = session.Image.PixelWidth, h = session.Image.PixelHeight;
        var visual = new DrawingVisual(); using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(session.Image, new Rect(0, 0, w, h));
            foreach (var mark in session.Marks)
            {
                if (mark.Decision == Decision.Rejected) continue;
                var r = new Rect(mark.X, mark.Y, mark.Width, mark.Height);
                if (mark.Shape == MarkShape.Freehand) dc.DrawGeometry(null, FreehandOutline, mark.Geometry!.Drawing());
                else if (mark.Shape == MarkShape.Ellipse) dc.DrawEllipse(Fill, Outline, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width / 2, r.Height / 2);
                else dc.DrawRectangle(Fill, Outline, r);
                var text = Text(mark.Badge.ToString(CultureInfo.InvariantCulture), 18, Brushes.Black);
                double diameter = Math.Max(24, text.Width + 10), x = Math.Max(0, Math.Min(w - diameter, r.X)), y = Math.Max(0, Math.Min(h - diameter, r.Y));
                dc.DrawEllipse(Brushes.Gold, new Pen(Brushes.Black, 1), new Point(x + diameter / 2, y + diameter / 2), diameter / 2, diameter / 2);
                dc.DrawText(text, new Point(x + (diameter - text.Width) / 2, y + (diameter - text.Height) / 2));
            }
        }
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bitmap.Render(visual); bitmap.Freeze(); return bitmap;
    }
    public static string Notes(IAnnotationState session)
    {
        var b = new StringBuilder();
        foreach (var m in session.Marks.Where(m => m.Decision != Decision.Rejected))
            b.Append(m.Badge).Append(". ").Append(m.Note).AppendLine().AppendLine();
        return b.ToString();
    }
    public static BitmapSource Review(IAnnotationState session) => Review(session, Marked(session));

    internal static BitmapSource Review(IAnnotationState session, BitmapSource marked)
    {
        const int panelWidth = 440, margin = 24, header = 68;
        int width = checked(marked.PixelWidth + panelWidth);
        var ink = new SolidColorBrush(Color.FromRgb(25, 43, 66));
        var rule = new SolidColorBrush(Color.FromRgb(216, 225, 235));
        var rows = new List<(FormattedText Badge, FormattedText Note, double Height)>();
        double total = header;
        foreach (var m in session.Marks.Where(m => m.Decision != Decision.Rejected))
        {
            if (m.Note.Length > 10000 || m.Note.Count(c => c == '\n') > 500 || total > 16384)
                throw new ReviewTooLargeException("The notes are too long for a practical review image.");
            var badge = Text(m.Badge.ToString(CultureInfo.InvariantCulture), 16, Brushes.Black);
            badge.SetFontWeight(FontWeights.SemiBold);
            var text = Text(string.IsNullOrWhiteSpace(m.Note) ? "No note" : m.Note, 18, ink);
            text.MaxTextWidth = panelWidth - margin * 2 - Math.Max(28, badge.Width + 12) - 14;
            if (text.WidthIncludingTrailingWhitespace > text.MaxTextWidth + 0.5)
                throw new ReviewTooLargeException("A note cannot be wrapped safely into the review panel.");
            double rowHeight = Math.Max(28, Math.Ceiling(text.Height)) + 40;
            rows.Add((badge, text, rowHeight));
            total += rowHeight;
        }
        double neededHeight = Math.Max(marked.PixelHeight, Math.Ceiling(total));
        if (width > 16384 || neededHeight > 16384 || (double)width * neededHeight > 100_000_000)
            throw new ReviewTooLargeException("The notes panel would make the review image impractically large.");
        int height = (int)neededHeight; var visual = new DrawingVisual(); using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, panelWidth, height));
            dc.DrawRectangle(rule, null, new Rect(0, 0, 1, height));
            var title = Text("Review notes", 22, ink);
            title.SetFontWeight(FontWeights.SemiBold);
            dc.DrawText(title, new Point(margin, (header - title.Height) / 2));
            var count = Text(rows.Count == 1 ? "1 mark" : $"{rows.Count} marks", 15, Brushes.SlateGray);
            dc.DrawText(count, new Point(panelWidth - margin - count.Width, (header - count.Height) / 2));
            double y = header;
            foreach (var row in rows)
            {
                dc.DrawRectangle(rule, null, new Rect(margin, y, panelWidth - 2 * margin, 1));
                double badgeWidth = Math.Max(28, row.Badge.Width + 12);
                dc.DrawRoundedRectangle(Brushes.Gold, null, new Rect(margin, y + 20, badgeWidth, 28), 14, 14);
                dc.DrawText(row.Badge, new Point(margin + (badgeWidth - row.Badge.Width) / 2, y + 34 - row.Badge.Height / 2));
                dc.DrawText(row.Note, new Point(margin + badgeWidth + 14, y + 21));
                y += row.Height;
            }
        }
        var panel = new RenderTargetBitmap(panelWidth, height, 96, 96, PixelFormats.Pbgra32); panel.Render(visual);
        int resultStride = checked(width * 4);
        byte[] pixels = new byte[checked(resultStride * height)];
        if (height > marked.PixelHeight) Array.Fill(pixels, byte.MaxValue, resultStride * marked.PixelHeight, resultStride * (height - marked.PixelHeight));
        marked.CopyPixels(new Int32Rect(0, 0, marked.PixelWidth, marked.PixelHeight), pixels, resultStride, 0);
        panel.CopyPixels(new Int32Rect(0, 0, panelWidth, height), pixels, resultStride, checked(marked.PixelWidth * 4));
        var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, resultStride); result.Freeze(); return result;
    }
    public static byte[] Png(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using var stream = new MemoryStream(); encoder.Save(stream); return stream.ToArray();
    }
}
public sealed class WpfRenderer : IRenderer
{
    public BitmapSource Marked(IAnnotationState state) => Renderer.Marked(state);
    public BitmapSource Review(IAnnotationState state) => Renderer.Review(state);
    public string Notes(IAnnotationState state) => Renderer.Notes(state);
    public byte[] Png(BitmapSource bitmap) => Renderer.Png(bitmap);
}
public sealed class ClipboardService : IClipboardService
{
    public void CopyImage(BitmapSource bitmap)
    {
        byte[] png = Renderer.Png(bitmap); var data = new System.Windows.DataObject(); data.SetData(System.Windows.DataFormats.Bitmap, bitmap); data.SetData("PNG", new MemoryStream(png));
        System.Windows.Clipboard.SetDataObject(data, true);
    }
    public void CopyText(string text) => System.Windows.Clipboard.SetText(text);
}
