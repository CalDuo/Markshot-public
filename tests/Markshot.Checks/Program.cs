using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Markshot;

namespace Markshot.Checks;

internal static partial class Program
{
    private static int failures, checks;
    private static readonly string Root = RepositoryRoot();
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "Markshot", "Markshot.csproj"))) return dir.FullName;
        throw new DirectoryNotFoundException("Run the Markshot checks from a source checkout.");
    }
    private static string output = "";

    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);

    [STAThread]
    private static int Main(string[] args)
    {
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        if (args.Contains("--display-info")) return DisplayFacts.Print();
        if (args.Length == 2 && args[0] == "--hold-hotkey")
        {
            if (args[1].Length != 1 || args[1][0] < 'A' || args[1][0] > 'Z') return 2;
            if (!RegisterHotKey(IntPtr.Zero, 401, 0x0001 | 0x0002 | 0x4000, args[1][0])) return 3;
            try { Console.WriteLine("HOTKEY LOCKED Ctrl+Alt+" + args[1]); Console.Out.Flush(); Console.ReadLine(); }
            finally { UnregisterHotKey(IntPtr.Zero, 401); }
            return 0;
        }
        if (args.Contains("--fixture")) { Fixture.Show(); return 0; }
        if (args.Contains("--fixture-fullscreen")) { Fixture.Show(fullscreen: true); return 0; }
        if (args.Contains("--editor-fixture")) { Fixture.ShowEditor(); return 0; }
        if (args.Length == 2 && args[0] == "--write-fixture")
        {
            File.WriteAllBytes(Path.GetFullPath(args[1]), Renderer.Png(Fixture.Create()));
            return 0;
        }
        if (args.Contains("--hold-clipboard"))
        {
            if (!OpenClipboard(IntPtr.Zero)) return 2;
            try { Console.WriteLine("CLIPBOARD LOCKED"); Console.Out.Flush(); Console.ReadLine(); }
            finally { CloseClipboard(); }
            return 0;
        }
        if (args.Contains("--inspect-clipboard"))
        {
            var data = Clipboard.GetDataObject();
            Console.WriteLine("Formats: " + string.Join(", ", data?.GetFormats() ?? []));
            var image = Clipboard.GetImage();
            Console.WriteLine(image is null ? "No bitmap" : $"Bitmap: {image.PixelWidth}x{image.PixelHeight}");
            if (image is not null && args.Length == 2)
                File.WriteAllBytes(Path.GetFullPath(args[1]), Renderer.Png(image));
            return image is null ? 1 : 0;
        }
        output = Path.Combine(Root, "artifacts", "checks", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(output);
        Console.WriteLine($"Markshot behavior checks; UTC={DateTime.UtcNow:O}; output={output}");
        Run("DPI/reverse/clamp selection maps physical pixels", Coordinates);
        Run("Repeated inverse-DPI round trips retain exact pixel boundaries", BoundaryRoundTrips);
        Run("Near-integer roundoff snaps without rounding real fractions", NearIntegerEdges);
        Run("Source DPI is normalized without pixel resizing", SourceDpi);
        Run("Stable mark-note IDs survive edit/move/delete/undo/redo", State);
        Run("Redo invalidation and badge uniqueness", RedoBoundary);
        Run("Pixel bounds reject empty marks and clamp updates", Bounds);
        Run("PNG roundtrip retains source resolution and unmarked pixels", PixelFidelity);
        Run("Review appends notes without scaling or covering source", ReviewFidelity);
        Run("Unicode multiline notes retain exact content after revision", Notes);
        Run("Long unbroken/multiline notes explicitly require fallback", LongNotes);
        Run("Solid redaction is baked into marked/review/PNG pixels", Redaction);
        Run("Fractional redaction covers complete intersected pixels", FractionalRedaction);
        Run("Crop translates/clips marks and undo restores association", Crop);
        Run("Bundle contains only sanitized output and complete manifest", BundlePrivacy);
        Run("Export failure leaves no partial bundle", FailedBundle);
        Run("Editor shortcuts respect modifiers and existing clipboard bindings", Shortcuts);
        Run("Text entry protects letters, deletion, clipboard and native undo", TextEntryShortcuts);
        Run("Freehand accepts zero-axis strokes and rejects invalid geometry", FreehandValidation);
        Run("Freehand geometry and numbered notes survive immutable history", FreehandHistory);
        Run("Freehand movement clamps the whole path without deformation", FreehandMove);
        Run("Crop clips freehand into disconnected translated fragments", FreehandCropFragments);
        Run("Crop loss preflight follows stroke geometry instead of its bounds", FreehandCropLoss);
        Run("Freehand hit testing follows segments with physical tolerance", FreehandHitTest);
        Run("Freehand renders yellow in marked, review and PNG without source damage", FreehandRendering);
        Run("Freehand bundle v2 retains ordered geometry and sanitized output", FreehandBundle);
        Run("One sidebar click commits the note without losing target selection", EditorRowSelection);
        ReviewChecks();
        Run("Agent CLI creates a real review, validates inputs and refuses overwrites", RenderCommand);
        Run("Editor decisions commit the current note and survive reopening", EditorDecisions);
        Run("An active drag blocks Finish and other commands until released", DragGuard);
        Console.WriteLine($"RESULT: {checks - failures}/{checks} passed; {failures} failed.");
        return failures == 0 ? 0 : 1;
    }

    private static void Run(string name, Action action)
    {
        checks++;
        try { action(); Console.WriteLine("PASS " + name); }
        catch (Exception e) { failures++; Console.WriteLine("FAIL " + name + "\n" + e); }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static void Shortcuts()
    {
        (Key Key, ShortcutCommand Command)[] tools = [
            (Key.V, ShortcutCommand.Select), (Key.N, ShortcutCommand.New),
            (Key.R, ShortcutCommand.Rectangle), (Key.E, ShortcutCommand.Ellipse),
            (Key.F, ShortcutCommand.Freehand),
            (Key.X, ShortcutCommand.Redact), (Key.C, ShortcutCommand.Crop),
            (Key.Delete, ShortcutCommand.Delete)];
        foreach (var (key, command) in tools)
        {
            Check(ShortcutPolicy.Resolve(key, ModifierKeys.None, false) == command, $"Missing shortcut {key}");
            foreach (var modifiers in new[] { ModifierKeys.Control, ModifierKeys.Alt, ModifierKeys.Shift, ModifierKeys.Control | ModifierKeys.Alt })
                Check(ShortcutPolicy.Resolve(key, modifiers, false) is null, $"Modified {key} hijacked by editor");
        }
        Check(ShortcutPolicy.Resolve(Key.Z, ModifierKeys.Control, false) == ShortcutCommand.Undo, "Undo shortcut absent");
        Check(ShortcutPolicy.Resolve(Key.Y, ModifierKeys.Control, false) == ShortcutCommand.Redo, "Redo shortcut absent");
        Check(ShortcutPolicy.Resolve(Key.Enter, ModifierKeys.Control, false) == ShortcutCommand.Finish, "Finish shortcut absent");
        Check(ShortcutPolicy.Resolve(Key.S, ModifierKeys.Control | ModifierKeys.Alt, false) is null, "Editor intercepted global capture hotkey");
        Check(ShortcutPolicy.Resolve(Key.S, ModifierKeys.Control, false) == ShortcutCommand.SaveReview, "Save review shortcut absent");
        foreach (var key in new[] { Key.C, Key.V, Key.X, Key.A })
            Check(ShortcutPolicy.Resolve(key, ModifierKeys.Control, false) is null, $"Editor hijacked Ctrl+{key}");
    }
    private static void TextEntryShortcuts()
    {
        foreach (Key key in Enum.GetValues<Key>().Distinct())
            foreach (ModifierKeys modifiers in new[] { ModifierKeys.None, ModifierKeys.Shift, ModifierKeys.Control, ModifierKeys.Alt, ModifierKeys.Control | ModifierKeys.Alt })
            {
                var expected = key == Key.Escape ? ShortcutCommand.Cancel :
                    key == Key.S && modifiers == ModifierKeys.Control ? ShortcutCommand.SaveReview :
                    key == Key.Enter && modifiers == ModifierKeys.Control ? ShortcutCommand.Finish : (ShortcutCommand?)null;
                Check(ShortcutPolicy.Resolve(key, modifiers, true) == expected, $"Text entry intercepted {modifiers}+{key}");
            }
    }
    private static void RenderCommand()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        int Execute(params string[] args) => Commands.Run(args, stdout, stderr);
        string example = Path.Combine(Root, "examples");
        string image = Path.Combine(example, "dashboard.png");
        string findings = Path.Combine(example, "findings.json");
        string folder = Path.Combine(output, "review with spaces");
        int Render() => Execute("render", "--annotations", findings, "--output", folder, "--image", image);
        Check(Execute("--help") == 0 && stdout.ToString().Contains("--annotations"), "Missing help");
        Check(Execute("render", "--output", folder) == 2 && !Directory.Exists(folder), "Invalid invocation wrote output");
        Check(Execute("render", "--image", image, "--image", image, "--output", folder) == 2, "Duplicate option accepted");
        Check(Execute("render", "--image", image, "--annotations", "missing.json", "--output", folder) == 1 &&
              !Directory.Exists(folder), "Missing annotations left a folder");
        Check(Render() == 0 && stdout.ToString().Contains(folder), "Render command failed: " + stderr);
        var opened = Review.Open(folder);
        Check(opened.Marks.Count == 3 && opened.Marks.Select(m => m.Badge).SequenceEqual([1, 2, 3]) &&
              opened.Marks.All(m => m.Decision == Decision.Pending), "Unexpected sample review");
        Check(Render() == 1 && stderr.ToString().Contains("new output folder"), "Repeated render overwrote the review");
        Check(Review.Open(folder).Marks.SequenceEqual(opened.Marks), "Repeated render changed IDs");
    }
    private static BitmapSource Solid(int w = 300, int h = 200, double dpi = 96)
    {
        byte[] pixels = new byte[w * h * 4];
        for (int i = 0; i < pixels.Length; i += 4) { pixels[i] = 210; pixels[i + 1] = 120; pixels[i + 2] = 30; pixels[i + 3] = 255; }
        var b = BitmapSource.Create(w, h, dpi, dpi, PixelFormats.Bgra32, null, pixels, w * 4); b.Freeze(); return b;
    }
    private static byte[] Pixels(BitmapSource bitmap)
    {
        var b = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        byte[] pixels = new byte[b.PixelWidth * b.PixelHeight * 4]; b.CopyPixels(pixels, b.PixelWidth * 4, 0); return pixels;
    }
    private static Color Pixel(BitmapSource b, int x, int y)
    {
        byte[] p = new byte[4]; new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), p, 4, 0);
        return Color.FromArgb(p[3], p[2], p[1], p[0]);
    }
    private static BitmapSource Decode(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var b = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); b.Freeze(); return b;
    }
    private static void Coordinates()
    {
        foreach (double scale in new[] { 1d, 1.25, 1.5, 2d })
        {
            var size = new Size(1920 / scale, 1080 / scale);
            var r = PixelGeometry.Selection(new Point(300 / scale, 240 / scale), new Point(900 / scale, 720 / scale), size, new Size(1920, 1080));
            Check(r == new Int32Rect(300, 240, 600, 480), $"Scale {scale}: {r}");
            var reversed = PixelGeometry.Selection(new Point(900 / scale, 720 / scale), new Point(300 / scale, 240 / scale), size, new Size(1920, 1080));
            Check(reversed == r, "Reverse drag changed selection");
        }
        // WPF inverse-DPI mouse mapping multiplies by the inverse matrix, not division.
        // Keep this consumer-visible boundary regression strict until the capture fix.
        var inverse = new Matrix(1 / 1.5, 0, 0, 1 / 1.5, 0, 0);
        var edge = PixelGeometry.Selection(inverse.Transform(new Point(550, 460)),
            inverse.Transform(new Point(750, 560)), new Size(1280, 720), new Size(1920, 1080));
        Check(edge == new Int32Rect(550, 460, 200, 100),
            $"150% inverse-DPI mapping expands physical pixel edges: expected 550,460,200,100; got {edge}");
        // Negative monitor origins are converted to local overlay coordinates before mapping.
        var a = new Point((-1700 - -1920) / 1.5, (80 - -200) / 1.5);
        var b = new Point((-1100 - -1920) / 1.5, (560 - -200) / 1.5);
        Check(PixelGeometry.Selection(a, b, new Size(1280, 720), new Size(1920, 1080)) == new Int32Rect(220, 280, 600, 480), "Negative-origin local mapping");
        Check(PixelGeometry.Selection(new Point(-10, -10), new Point(2100, 1200), new Size(1920, 1080), new Size(1920, 1080)) == new Int32Rect(0, 0, 1920, 1080), "Out of bounds not clamped");
    }
    private static void BoundaryRoundTrips()
    {
        Point[] anchors = [new(548, 458), new(549, 459), new(550, 460),
            new(551, 461), new(552, 462), new(0, 0), new(1720, 980), new(1023, 511)];
        var pixels = new Size(1920, 1080);
        foreach (double scale in new[] { 1.25, 1.5, 1.75, 2d })
        {
            var inverse = new Matrix(1 / scale, 0, 0, 1 / scale, 0, 0);
            var display = new Size(1920 / scale, 1080 / scale);
            foreach (Point anchor in anchors)
            {
                var expected = new Int32Rect((int)anchor.X, (int)anchor.Y, 200, 100);
                var current = expected;
                for (int repeat = 0; repeat < 32; repeat++)
                {
                    Point a = inverse.Transform(new Point(current.X, current.Y));
                    Point b = inverse.Transform(new Point(current.X + current.Width, current.Y + current.Height));
                    var next = repeat % 2 == 0
                        ? PixelGeometry.Selection(a, b, display, pixels)
                        : PixelGeometry.Selection(b, a, display, pixels);
                    if (next != expected)
                        throw new InvalidOperationException($"Scale {scale}, repeat {repeat}: expected {expected}, got {next}");
                    current = next;
                }
            }
        }
    }

    private static void NearIntegerEdges()
    {
        var size = new Size(1920, 1080);
        void Expect(Point a, Point b, Int32Rect expected, string name)
        {
            var actual = PixelGeometry.Selection(a, b, size, size);
            if (actual != expected)
                throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
        }
        var below = new Point(Math.BitDecrement(550d), Math.BitDecrement(460d));
        var above = new Point(Math.BitIncrement(750d), Math.BitIncrement(560d));
        var exact = new Int32Rect(550, 460, 200, 100);
        Expect(below, above, exact, "One-ULP outward roundoff");
        Expect(above, below, exact, "Reversed one-ULP roundoff");
        Expect(below, below, new Int32Rect(550, 460, 0, 0), "Click remains zero area");
        Expect(new Point(550 - 1e-8, 460 - 1e-8), new Point(750 + 1e-8, 560 + 1e-8),
            new Int32Rect(549, 459, 202, 102), "Real near-integer fractions stay outward");
        Expect(new Point(550.6, 460.6), new Point(750.4, 560.4),
            new Int32Rect(550, 460, 201, 101), "Real fractional boundaries are not rounded");
        double x1 = 550, y1 = 460, x2 = 750, y2 = 560;
        for (int i = 0; i < 5; i++)
        {
            x1 = Math.BitDecrement(x1); y1 = Math.BitDecrement(y1);
            x2 = Math.BitIncrement(x2); y2 = Math.BitIncrement(y2);
        }
        Expect(new Point(x1, y1), new Point(x2, y2), new Int32Rect(549, 459, 202, 102),
            "Beyond four-ULP numerical budget stays outward");
        Expect(new Point(-0.25, -0.25), new Point(1920.25, 1080.25),
            new Int32Rect(0, 0, 1920, 1080), "Clamping survives stabilization");
    }

    private static void SourceDpi()
    {
        var s = new Session(Solid(301, 203, 144));
        Check(s.Image.PixelWidth == 301 && s.Image.PixelHeight == 203, "DPI normalization resized pixels");
        Check(s.Image.DpiX == 96 && s.Image.DpiY == 96, "DPI not normalized");
        Check(Pixels(s.Image).SequenceEqual(Pixels(Solid(301, 203))), "Normalization altered source pixels");
    }
    private static void State()
    {
        var s = new Session(Solid()); var a = s.Add(MarkShape.Rectangle, new Rect(10, 20, 60, 40), "alpha\n日本語");
        var b = s.Add(MarkShape.Ellipse, new Rect(120, 30, 40, 50), "beta");
        var edited = a with { X = 25, Width = 80, Note = "edited café\nsecond line" }; s.Update(edited);
        s.Delete(b.Id); Check(s.Marks.Single() == edited, "Deletion changed remaining association");
        s.Undo(); Check(s.Marks.Single(m => m.Id == b.Id).Note == "beta", "Undo lost deleted note");
        s.Undo(); Check(s.Marks.Single(m => m.Id == a.Id) == a, "Undo edit/move lost original");
        s.Redo(); s.Redo(); Check(s.Marks.Single() == edited, "Redo stale mark/note revision");
    }
    private static void RedoBoundary()
    {
        var s = new Session(Solid()); var a = s.Add(MarkShape.Rectangle, new Rect(0, 0, 20, 20));
        var b = s.Add(MarkShape.Ellipse, new Rect(30, 30, 20, 20)); s.Delete(a.Id);
        var c = s.Add(MarkShape.Rectangle, new Rect(60, 60, 20, 20));
        Check(c.Badge > b.Badge && s.Marks.Select(m => m.Badge).Distinct().Count() == 2, "Badge reused after delete");
        s.Undo(); s.Add(MarkShape.Rectangle, new Rect(80, 80, 20, 20), "new branch"); Check(!s.CanRedo, "Redo survived new edit");
    }
    private static void Bounds()
    {
        var s = new Session(Solid()); bool threw = false;
        try { s.Add(MarkShape.Rectangle, new Rect(400, 400, 10, 10)); } catch (ArgumentException) { threw = true; }
        Check(threw && s.Marks.Count == 0 && !s.CanUndo, "Invalid mark changed state");
        var m = s.Add(MarkShape.Ellipse, new Rect(280, 180, 40, 40));
        Check(m.Width == 20 && m.Height == 20, "Add not clamped");
        s.Update(m with { X = -5, Y = -5, Width = 40, Height = 40, Badge = 999 });
        Check(s.Marks[0].X == 0 && s.Marks[0].Width == 35 && s.Marks[0].Badge == m.Badge, "Update bounds or badge changed");
    }
    private static void PixelFidelity()
    {
        var s = new Session(Fixture.Create()); var original = Renderer.Marked(s);
        Check(Pixels(original).SequenceEqual(Pixels(s.Image)), "Unannotated renderer changed pixels");
        s.Add(MarkShape.Rectangle, new Rect(30, 160, 200, 120), "card");
        var marked = Renderer.Marked(s); var decoded = Decode(Renderer.Png(marked));
        Check(decoded.PixelWidth == 900 && decoded.PixelHeight == 480, "PNG resized source");
        Check(Pixel(decoded, 400, 200) == Pixel(s.Image, 400, 200), "Untouched source pixel changed");
        Check(Pixel(decoded, 100, 220) != Pixel(s.Image, 100, 220), "Yellow fill absent");
        File.WriteAllBytes(Path.Combine(output, "marked.png"), Renderer.Png(marked));
    }
    private static void ReviewFidelity()
    {
        var s = new Session(Fixture.Create()); s.Add(MarkShape.Rectangle, new Rect(30, 160, 200, 120), "Review the blue card.\nReadable notes belong beside the screenshot.");
        s.Add(MarkShape.Ellipse, new Rect(340, 180, 160, 90), "Unicode: café — 日本語");
        var marked = Renderer.Marked(s); var review = Renderer.Review(s);
        File.WriteAllBytes(Path.Combine(output, "review.png"), Renderer.Png(review));
        Check(review.PixelWidth > marked.PixelWidth && review.PixelHeight >= marked.PixelHeight, "Missing separate panel");
        var left = new CroppedBitmap(review, new Int32Rect(0, 0, marked.PixelWidth, marked.PixelHeight));
        var sourcePixels = Pixels(marked); var reviewPixels = Pixels(left);
        int differentBytes = sourcePixels.Zip(reviewPixels).Count(p => p.First != p.Second);
        Check(differentBytes == 0, $"Review scaled/overlaid source pixels ({differentBytes} changed bytes)");
        Check(Pixel(review, review.PixelWidth - 1, 1) == Colors.White, "Readable white panel missing");
    }
    private static void Notes()
    {
        var s = new Session(Solid()); const string note = "café — 日本語 😀\nsecond line\n\nfinal line";
        var m = s.Add(MarkShape.Ellipse, new Rect(20, 20, 50, 50), note);
        Check(Renderer.Notes(s).Contains(note, StringComparison.Ordinal), "Unicode/blank line content lost");
        s.Update(m with { Note = "current revision\nΩ" });
        Check(Renderer.Notes(s).Contains("current revision\nΩ") && !Renderer.Notes(s).Contains("final line"), "Notes exported stale revision");
        s.Undo(); Check(Renderer.Notes(s).Contains(note), "Undo note export stale");
    }
    private static void LongNotes()
    {
        foreach (string note in new[] { string.Join("\n", Enumerable.Repeat("Complete long note Ω", 1200)), new string('W', 100000) })
        {
            var s = new Session(Solid()); s.Add(MarkShape.Rectangle, new Rect(20, 20, 30, 30), note);
            bool warned = false; try { Renderer.Review(s); } catch (ReviewTooLargeException) { warned = true; }
            Check(warned, "Impractical notes did not trigger explicit fallback");
            Check(Renderer.Notes(s).Contains(note, StringComparison.Ordinal), "Fallback truncated notes");
            Check(Renderer.Marked(s).PixelWidth == 300, "Fallback changed source resolution");
        }
    }
    private static void Redaction()
    {
        var s = new Session(Solid()); s.Redact(new Rect(50, 50, 80, 60));
        foreach (var b in new[] { s.Image, Renderer.Marked(s), Renderer.Review(s), Decode(Renderer.Png(Renderer.Marked(s))) })
            Check(Pixel(b, 70, 70) == Colors.Black, "Redaction not baked into pixels");
        Check(Pixel(s.Image, 10, 10) == Pixel(Solid(), 10, 10), "Redaction changed unrelated pixels");
        s.Undo(); Check(Pixel(s.Image, 70, 70) != Colors.Black, "Redaction undo failed");
        s.Redo(); Check(Pixel(s.Image, 70, 70) == Colors.Black, "Redaction redo failed");
    }
    private static void FractionalRedaction()
    {
        var s = new Session(Solid()); s.Redact(new Rect(10.3, 20.7, 10.1, 10.2));
        var b = Decode(Renderer.Png(Renderer.Marked(s)));
        Check(Pixel(b, 10, 20) == Colors.Black && Pixel(b, 20, 30) == Colors.Black, "Fractional boundary leaked original pixel detail");
        Check(Pixel(b, 9, 20) != Colors.Black && Pixel(b, 21, 30) != Colors.Black, "Redaction covered unexpected neighboring pixels");
    }
    private static void Crop()
    {
        var s = new Session(Solid()); var kept = s.Add(MarkShape.Rectangle, new Rect(30, 30, 60, 60), "keep");
        var lost = s.Add(MarkShape.Ellipse, new Rect(220, 130, 30, 30), "outside");
        Check(s.MarksLostByCrop(new Rect(40, 40, 100, 100)) == 1, "Crop loss preflight wrong");
        s.Crop(new Rect(40, 40, 100, 100));
        Check(s.Image.PixelWidth == 100 && s.Image.PixelHeight == 100, "Crop dimensions wrong");
        var m = s.Marks.Single(); Check(m.Id == kept.Id && m.Note == "keep" && m.X == 0 && m.Y == 0 && m.Width == 50 && m.Height == 50, "Crop mark clipping/translation lost association");
        s.Undo(); Check(s.Image.PixelWidth == 300 && s.Marks.Single(m => m.Id == lost.Id).Note == "outside", "Crop undo lost content");
        s.Redo(); Check(s.Marks.Single().Id == kept.Id, "Crop redo stale");
        var edge = new Session(Solid());
        edge.Add(MarkShape.Rectangle, new Rect(20, 20, 20, 20), "boundary-touching note");
        Check(edge.MarksLostByCrop(new Rect(40, 20, 100, 100)) == 1,
            "Zero-area crop intersection would silently discard an associated note");
    }
    private static void BundlePrivacy()
    {
        var s = new Session(Fixture.Create()); s.Redact(new Rect(35, 410, 520, 50)); s.Crop(new Rect(20, 80, 850, 380));
        var mark = s.Add(MarkShape.Ellipse, new Rect(300, 100, 200, 100), "complete Ω\nsecond line");
        string path = Bundle.Save(s, output);
        Check(Path.IsPathFullyQualified(path) && Directory.Exists(path), "Not a completed absolute path");
        Check(Directory.GetFiles(path).Select(Path.GetFileName).Order().SequenceEqual(new[] { "manifest.json", "marked.png", "notes.md" }), "Unexpected bundle payload / original leakage");
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(path, "manifest.json"))); var r = json.RootElement;
        Check(r.GetProperty("schemaVersion").GetInt32() == 1, "Schema version wrong");
        Check(r.GetProperty("outputWidth").GetInt32() == 850 && r.GetProperty("outputHeight").GetInt32() == 380, "Manifest output dimensions stale");
        var m = r.GetProperty("marks")[0]; Check(m.GetProperty("id").GetGuid() == mark.Id && m.GetProperty("note").GetString() == mark.Note && m.GetProperty("x").GetDouble() == 300, "Manifest geometry/note revision stale");
        Check(File.ReadAllText(Path.Combine(path, "notes.md")).Contains(mark.Note), "Bundle notes incomplete");
        var image = Decode(File.ReadAllBytes(Path.Combine(path, "marked.png")));
        Check(image.PixelWidth == 850 && image.PixelHeight == 380 && Pixel(image, 50, 350) == Colors.Black, "Bundle leaked crop/redaction pixels");
    }
    private static void FailedBundle()
    {
        string blocker = Path.Combine(output, "not-a-directory"); File.WriteAllText(blocker, "synthetic failure target");
        int count = Directory.GetDirectories(output).Length; bool failed = false;
        try { Bundle.Save(new Session(Solid()), blocker); } catch (IOException) { failed = true; }
        Check(failed && Directory.GetDirectories(output).Length == count, "Failed bundle left partial directory or claimed success");
    }
}
