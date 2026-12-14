using System.IO;
using System.Text.RegularExpressions;

namespace Markshot;

public static class Bundle
{
    public static string Save(IAnnotationState session, string parentDirectory) =>
        Write(session, NewFolder(parentDirectory), editable: false);

    internal static string NewFolder(string parent) =>
        Path.Combine(parent, $"Markshot-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}");

    internal static string Write(IAnnotationState state, string output, bool editable)
    {
        string final = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        if (Directory.Exists(final) || File.Exists(final))
            throw new IOException("Choose a new output folder. Markshot never overwrites a review.");
        string staging = Path.Combine(Path.GetDirectoryName(final)!, $".markshot-{Guid.NewGuid():N}.tmp");
        byte[]? basePng = editable ? Renderer.Png(state.Image) : null;
        string manifest = Review.Manifest(state, basePng);
        var marked = Renderer.Marked(state);
        // Markdown auto-renumbers gaps and can interpret remote images in notes.
        // A fence longer than any run in the input preserves literal text.
        string notes = Renderer.Notes(state);
        string fence = new('~', Math.Max(3, Regex.Matches(notes, "~+").Select(m => m.Length + 1).DefaultIfEmpty().Max()));
        Directory.CreateDirectory(staging);
        try
        {
            string FileInFolder(string name) => Path.Combine(staging, name);
            File.WriteAllBytes(FileInFolder("marked.png"), Renderer.Png(marked));
            File.WriteAllText(FileInFolder("notes.md"), $"{fence}\n{notes}\n{fence}\n");
            File.WriteAllText(FileInFolder("manifest.json"), manifest);
            if (basePng != null)
            {
                File.WriteAllBytes(FileInFolder("base.png"), basePng);
                try { File.WriteAllBytes(FileInFolder("review.png"), Renderer.Png(Renderer.Review(state, marked))); }
                catch (ReviewTooLargeException) { /* Preserve all notes and editable marks even without a preview. */ }
            }
            Directory.Move(staging, final);
            return final;
        }
        catch
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            throw;
        }
    }
}
