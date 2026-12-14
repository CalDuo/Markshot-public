using System.Windows;
using System.Windows.Media.Imaging;

namespace Markshot;
public interface ICapture { BitmapSource? SelectRegion(); }
public interface IAnnotationState
{
    BitmapSource Image { get; }
    int SourceWidth { get; }
    int SourceHeight { get; }
    int NextBadge { get; }
    IReadOnlyList<Mark> Marks { get; }
    bool CanUndo { get; }
    bool CanRedo { get; }
    Mark Add(MarkShape shape, Rect rect, string note = "");
    Mark AddFreehand(IEnumerable<Point> points, string note = "");
    void MoveFreehand(Guid id, double dx, double dy);
    void Update(Mark mark);
    void Delete(Guid id);
    void Undo();
    void Redo();
    Rect Clamp(Rect rect);
    void Redact(Rect rect);
    int MarksLostByCrop(Rect rect);
    void Crop(Rect rect);
}
public interface IRenderer
{
    BitmapSource Marked(IAnnotationState state);
    BitmapSource Review(IAnnotationState state);
    string Notes(IAnnotationState state);
    byte[] Png(BitmapSource bitmap);
}
public interface IClipboardService
{
    void CopyImage(BitmapSource bitmap);
    void CopyText(string text);
}
