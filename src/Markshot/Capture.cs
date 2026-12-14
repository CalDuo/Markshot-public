using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Markshot;
public sealed class DesktopCapture : ICapture
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    public BitmapSource? SelectRegion()
    {
        int x = GetSystemMetrics(76), y = GetSystemMetrics(77), w = GetSystemMetrics(78), h = GetSystemMetrics(79);
        if (w <= 0 || h <= 0) throw new InvalidOperationException("No desktop is available to capture.");
        using var image = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = System.Drawing.Graphics.FromImage(image)) graphics.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h), System.Drawing.CopyPixelOperation.SourceCopy);
        IntPtr handle = image.GetHbitmap(); BitmapSource frozen;
        try { frozen = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); frozen.Freeze(); }
        finally { DeleteObject(handle); }
        var window = new CaptureWindow(frozen, x, y, w, h); return window.ShowDialog() == true ? window.Result : null;
    }
}
internal sealed class CaptureWindow : Window
{
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    private readonly BitmapSource image; private readonly Canvas canvas = new() { Background = Brushes.Transparent }; private readonly Rectangle selection = new() { Stroke = Brushes.Yellow, StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(50, 255, 255, 0)), Visibility = Visibility.Collapsed };
    private Point start; private bool dragging; public BitmapSource? Result { get; private set; }
    public CaptureWindow(BitmapSource image, int x, int y, int width, int height)
    {
        this.image = image; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Black; Cursor = Cursors.Cross;
        var grid = new Grid(); var display = new System.Windows.Controls.Image { Source = image, Stretch = Stretch.Fill }; grid.Children.Add(display); grid.Children.Add(canvas); canvas.Children.Add(selection); Content = grid;
        SourceInitialized += (_, _) => SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), x, y, width, height, 0x0040);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { DialogResult = false; } };
        canvas.MouseLeftButtonDown += (_, e) => { start = e.GetPosition(canvas); dragging = true; canvas.CaptureMouse(); selection.Visibility = Visibility.Visible; };
        canvas.MouseMove += (_, e) => { if (!dragging) return; ShowRect(start, e.GetPosition(canvas)); };
        canvas.MouseLeftButtonUp += (_, e) =>
        {
            if (!dragging) return; dragging = false; canvas.ReleaseMouseCapture(); var end = e.GetPosition(canvas);
            var pixels = PixelGeometry.Selection(start, end, new Size(canvas.ActualWidth, canvas.ActualHeight), new Size(image.PixelWidth, image.PixelHeight));
            if (pixels.Width == 0 || pixels.Height == 0) { selection.Visibility = Visibility.Collapsed; return; }
            var result = new CroppedBitmap(image, pixels); result.Freeze(); Result = result; DialogResult = true;
        };
    }
    private void ShowRect(Point a, Point b) { Canvas.SetLeft(selection, Math.Min(a.X, b.X)); Canvas.SetTop(selection, Math.Min(a.Y, b.Y)); selection.Width = Math.Abs(a.X - b.X); selection.Height = Math.Abs(a.Y - b.Y); }
}
