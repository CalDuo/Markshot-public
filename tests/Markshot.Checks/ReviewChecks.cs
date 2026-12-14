using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Markshot;

namespace Markshot.Checks;

internal static partial class Program
{
    private static void ReviewChecks()
    {
        Run("Agent handoff returns only accepted findings without sharing pixels", AcceptedHandoff);
        Run("Review decisions survive history and filter shared images, notes and manifests", ReviewDecisions);
        Run("Reopened reviews retain sanitized pixels, clipped paths and editable notes", ReviewCrop);
        Run("Legacy manifests require a separate image and preserve geometry", LegacyReview);
        Run("Review reader rejects incomplete, ambiguous and invalid findings", InvalidFindings);
        Run("Review folders resist overwrites and detect a swapped base image", ReviewIntegrity);
        Run("Oversized review notes survive without a preview", ReviewFallback);
    }

    private static string SaveReview(Session session) => Bundle.Write(session, Bundle.NewFolder(output), editable: true);

    private static void AcceptedHandoff()
    {
        var state = Review.Example();
        var outputText = new StringWriter();
        using var empty = JsonDocument.Parse(Review.AcceptedJson(state));
        Check(empty.RootElement.GetProperty("marks").GetArrayLength() == 0, "Pending findings escaped");
        var accepted = state.Marks[1] with { Decision = Decision.Accepted, Note = "承認 ✅" };
        state.Update(accepted);
        state.Update(state.Marks[2] with { Decision = Decision.Rejected });
        var folder = SaveReview(state);
        Check(Commands.Run(["accepted", folder], outputText, TextWriter.Null) == 0, "Failed to retrieve approved work");
        using var json = JsonDocument.Parse(outputText.ToString());
        var item = json.RootElement.GetProperty("marks").EnumerateArray().Single();
        Check(item.GetProperty("id").GetGuid() == accepted.Id && item.GetProperty("badge").GetInt32() == 2 &&
              item.GetProperty("decision").GetString() == "accepted" && item.GetProperty("note").GetString() == accepted.Note,
              "Approved finding was omitted or changed");
        string findings = Path.Combine(output, "accepted.json");
        File.WriteAllText(findings, outputText.ToString());
        Check(Review.Read(Path.Combine(folder, "base.png"), findings).Marks.Single() == accepted, "Handoff did not round-trip");
    }

    private static void ReviewDecisions()
    {
        var s = new Session(Solid());
        var box = s.Add(MarkShape.Rectangle, new Rect(10, 10, 50, 50), "approved");
        s.Update(box with { Decision = Decision.Accepted });
        var stroke = s.AddFreehand([new(90, 90), new(210, 90)], "declined");
        s.Update(stroke with { Decision = Decision.Rejected });
        s.Undo();
        Check(s.Marks[1].Decision == Decision.Pending, "Undo lost the pending decision");
        s.Redo();
        var pending = s.Add(MarkShape.Ellipse, new Rect(220, 120, 40, 40), "check Ω\n~~~~\n![literal](file.png)");
        string folder = SaveReview(s);
        var opened = Review.Open(Path.Combine(folder, "manifest.json"));
        Check(opened.Marks[0] == (box with { Decision = Decision.Accepted }) && opened.Marks[2] == pending,
            "Accepted or pending finding changed on reopen");
        Check(opened.Marks[1].Id == stroke.Id && opened.Marks[1].Decision == Decision.Rejected &&
              opened.Marks[1].Note == stroke.Note, "Review discarded a rejected finding");

        string shared = Bundle.Save(opened, output);
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(shared, "manifest.json")));
        var root = json.RootElement;
        Check(root.GetProperty("schemaVersion").GetInt32() == 1 &&
              root.GetProperty("marks").EnumerateArray().Select(m => m.GetProperty("badge").GetInt32()).SequenceEqual([1, 3]),
              "Share bundle kept the rejected stroke or renumbered remaining marks");
        s.Delete(stroke.Id);
        string expectedNotes = Renderer.Notes(s);
        Check(expectedNotes.Contains("1. approved") && expectedNotes.Contains("3. " + pending.Note) &&
              Renderer.Notes(opened) == expectedNotes, "Copy notes did not preserve visible badges and text");
        foreach (string path in new[] { folder, shared })
        {
            string notes = File.ReadAllText(Path.Combine(path, "notes.md"));
            Check(notes.Contains(expectedNotes) && !notes.Contains(stroke.Note) && notes.StartsWith("~~~~~", StringComparison.Ordinal),
                "Markdown exposed a rejected note or allowed a note to break the literal text fence");
            Check(Pixels(Decode(File.ReadAllBytes(Path.Combine(path, "marked.png")))).SequenceEqual(Pixels(Renderer.Marked(s))),
                "Marked image differs from the visible marks");
        }
        Check(Pixels(Decode(File.ReadAllBytes(Path.Combine(folder, "review.png")))).SequenceEqual(Pixels(Renderer.Review(s))),
            "Review preview includes a rejected mark or note");
    }

    private static void ReviewCrop()
    {
        var s = new Session(Solid());
        s.Redact(new Rect(90, 80, 16, 14));
        s.AddFreehand([new(48, 32), new(272, 32), new(272, 120), new(48, 120)], "split");
        s.Add(MarkShape.Rectangle, new Rect(22.25, 91, 10, 25), "edge");
        s.Add(MarkShape.Ellipse, new Rect(240, 10, 10, 20), "outside");
        s.Crop(new Rect(32, 16, 128, 128));
        s.Update(s.Marks[1] with { Note = "revised 日本語" });
        var opened = Review.Open(SaveReview(s));
        Check(!opened.CanUndo && !opened.CanRedo && opened.SourceWidth == 300 && opened.SourceHeight == 200 &&
              opened.Image.PixelWidth == 128 && opened.Image.PixelHeight == 128, "Review restored unsafe history or stale dimensions");
        Check(Pixel(opened.Image, 60, 65) == Colors.Black && Pixels(opened.Image).SequenceEqual(Pixels(s.Image)),
            "Base image exposed redacted pixels or baked in annotations");
        SameStroke(opened.Marks[0], [new(16, 16), new(128, 16)], [new(128, 104), new(16, 104)]);
        Check(opened.Marks.Count == 2 && opened.Marks[1].Width == 0.25 && opened.Marks[1] == s.Marks[1],
            "Crop lost a subpixel mark or retained an outside note");
        opened.Update(opened.Marks[1] with { Note = "edited again" });
        Check(opened.Marks[1].Note == "edited again" && opened.Add(MarkShape.Rectangle, new Rect(2, 3, 5, 6)).Badge == 4,
            "Reopened mark is not editable or the discarded badge was reused");
    }

    private static void LegacyReview()
    {
        var s = new Session(Solid());
        var box = s.Add(MarkShape.Rectangle, new Rect(1, 2, 25, 26), "legacy");
        string image = Path.Combine(output, "legacy-input.png");
        File.WriteAllBytes(image, Renderer.Png(s.Image));
        string v1 = Bundle.Save(s, output);
        ExpectInvalidReview(() => Review.Open(v1), "Share bundle reopened using flattened pixels");
        Check(Review.Read(image, Path.Combine(v1, "manifest.json")).Marks.Single() == box, "Legacy rectangle changed");
        var stroke = s.AddFreehand([new(30, 10), new(30, 50)], "vertical");
        string v2 = Bundle.Save(s, output);
        var opened = Review.Read(image, Path.Combine(v2, "manifest.json"));
        SameStroke(opened.Marks[1], StrokePoints(stroke));
        Check(opened.Marks[1].Id == stroke.Id && opened.NextBadge == 3, "Legacy path lost identity or numbering");
    }

    private static void ExpectInvalidReview(Action read, string message)
    {
        try { read(); }
        catch (Exception e) when (e is InvalidDataException or JsonException) { return; }
        throw new InvalidOperationException(message);
    }

    private static void InvalidFindings()
    {
        string image = Path.Combine(output, "parser-input.png"), json = Path.Combine(output, "parser-findings.json");
        File.WriteAllBytes(image, Renderer.Png(Solid()));
        const string mark = """{"shape":"ellipse","x":8,"y":3,"width":20,"height":10,"note":"check","badge":1}""";
        void WriteFindings(string marks) => File.WriteAllText(json, "{\"marks\":[" + marks + "]}");
        WriteFindings(mark);
        Check(Review.Read(image, json).Marks.Single().Decision == Decision.Pending, "New findings should default to pending");
        WriteFindings("""{"shape":"freehand","x":0.1,"y":5,"width":0.2,"height":0,"note":"decimal path","fragments":[[{"x":0.1,"y":5},{"x":0.3,"y":5}]]}""");
        var decimalMark = Review.Read(image, json).Marks.Single();
        Check(decimalMark.Width == decimalMark.Geometry!.Bounds.Width, "Bounds were not normalized to actual path");
        foreach (string invalid in new[] {
            mark.Replace("\"x\":8,", ""), mark.Replace("\"x\":8", "\"x\":8,\"x\":9"),
            mark.Replace("\"x\":8", "\"x\":300").Replace("20", "1e-9"),
            mark.Replace("20", "1e-20"),
            mark.Replace("check", "hidden\\u0000text"),
            mark.Replace("20", "500"), mark.Replace("ellipse", "freehand"), mark + "," + mark
        })
        {
            WriteFindings(invalid);
            ExpectInvalidReview(() => Review.Read(image, json), "Accepted malformed finding: " + invalid);
        }
    }

    private static void ReviewIntegrity()
    {
        var s = new Session(Solid());
        string folder = SaveReview(s);
        s.Redact(new Rect(10, 10, 16, 16));
        try { Bundle.Write(s, folder, editable: true); throw new InvalidOperationException("Overwrote an existing review"); }
        catch (IOException) { }
        Check(Pixel(Review.Open(folder).Image, 12, 12) != Colors.Black, "Refused export modified the existing image");
        File.WriteAllBytes(Path.Combine(folder, "base.png"), Renderer.Png(s.Image));
        ExpectInvalidReview(() => Review.Open(folder), "Accepted a different image with matching dimensions");
    }

    private static void ReviewFallback()
    {
        var s = new Session(Solid());
        string note = new string('W', 10001) + " Ω";
        s.Add(MarkShape.Rectangle, new Rect(2, 3, 40, 50), note);
        string folder = SaveReview(s);
        Check(!File.Exists(Path.Combine(folder, "review.png")) && File.Exists(Path.Combine(folder, "marked.png")) &&
              File.ReadAllText(Path.Combine(folder, "notes.md")).Contains(note) && Review.Open(folder).Marks.Single().Note == note,
              "Long note fallback wrote an unusable preview or lost editable content");
    }
}
