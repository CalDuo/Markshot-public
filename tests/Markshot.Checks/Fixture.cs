using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Markshot.Checks;

internal static class Fixture
{
    internal static BitmapSource Create(int width = 900, int height = 480)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(29, 45, 64)), null, new Rect(0, 0, width, 72));
            Text(dc, "MARKSHOT • SYNTHETIC REVIEW", 24, 20, 26, Brushes.White);
            Text(dc, "No private content. Do not send the test chat.", 28, 100, 22, Brushes.Black);
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(30, 120, 210)), null, new Rect(28, 160, 250, 150));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(30, 165, 100)), null, new Rect(320, 160, 250, 150));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(210, 80, 65)), null, new Rect(610, 160, 250, 150));
            Text(dc, "1  Review the blue card", 40, 340, 22, Brushes.Black);
            Text(dc, "2  Unicode: café — 日本語", 40, 378, 22, Brushes.Black);
            Text(dc, "3  Synthetic secret: REDACT-ME", 40, 416, 22, Brushes.Black);
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static void Text(DrawingContext dc, string text, double x, double y, double size, Brush brush) =>
        dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), size, brush, 1), new Point(x, y));

    internal static void Show(bool fullscreen = false)
    {
        var app = new Application();
        var image = new System.Windows.Controls.Image { Source = Create(), Stretch = Stretch.Fill };
        var window = new Window
        {
            Title = "Markshot synthetic capture target — no private content",
            Content = image,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Brushes.White
        };
        if (fullscreen)
        {
            window.WindowStyle = WindowStyle.None;
            window.SizeToContent = SizeToContent.Manual;
            window.WindowState = WindowState.Maximized;
        }
        window.Loaded += (_, _) =>
        {
            if (fullscreen) return;
            var dpi = VisualTreeHelper.GetDpi(window);
            image.Width = 900 / dpi.DpiScaleX;
            image.Height = 480 / dpi.DpiScaleY;
            window.UpdateLayout();
            window.Left = Math.Max(0, (SystemParameters.WorkArea.Width - window.ActualWidth) / 2);
            window.Top = Math.Max(0, (SystemParameters.WorkArea.Height - window.ActualHeight) / 2);
        };
        app.Run(window);
    }
    internal static void ShowEditor()
    {
        var app = new Application();
        app.Run(new Editor(Create()));
    }
}
