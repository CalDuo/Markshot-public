using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Markshot;

// A review is an explicit, editable local export. Only the current pixels and
// marks cross this boundary. The original file and undo stack never do.
internal static class Review
{
    private const int Version = 3;
    private const int MaxJsonBytes = 16 * 1024 * 1024;
    private const int MaxMarks = 1000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.General)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private sealed record Sample(double X, double Y);
    private sealed record Finding(string Shape, double X, double Y, double Width, double Height, string Note,
        Guid? Id = null, int? Badge = null, string? Decision = null, Sample[][]? Fragments = null);
    private sealed record Document(Finding[] Marks, int? SchemaVersion = null, int? SourceWidth = null,
        int? SourceHeight = null, int? OutputWidth = null, int? OutputHeight = null, int? NextBadge = null, string? BaseSha256 = null);

    private static Finding ToFinding(Mark mark, bool includeDecision) =>
        new(mark.Shape.ToString().ToLowerInvariant(), mark.X, mark.Y, mark.Width, mark.Height, mark.Note, mark.Id, mark.Badge,
            includeDecision ? mark.Decision.ToString().ToLowerInvariant() : null,
            mark.Geometry?.Fragments.Select(f => f.Select(p => new Sample(p.X, p.Y)).ToArray()).ToArray());

    internal static string AcceptedJson(IAnnotationState state)
    {
        var accepted = state.Marks.Where(m => m.Decision == Decision.Accepted).Select(m => ToFinding(m, true)).ToArray();
        return JsonSerializer.Serialize(new Document(accepted, OutputWidth: state.Image.PixelWidth, OutputHeight: state.Image.PixelHeight), Json);
    }

    internal static string Manifest(IAnnotationState state, byte[]? basePng = null)
    {
        bool editable = basePng != null;
        var findings = state.Marks.Where(m => editable || m.Decision != Decision.Rejected)
            .Select(m => ToFinding(m, editable)).ToArray();
        int version = editable ? Version : findings.Any(f => f.Fragments != null) ? 2 : 1;
        var document = new Document(findings, version, state.SourceWidth, state.SourceHeight,
            state.Image.PixelWidth, state.Image.PixelHeight, editable ? state.NextBadge : null,
            editable ? Convert.ToHexString(SHA256.HashData(basePng!)) : null);
        string json = JsonSerializer.Serialize(document, Json);
        if (editable && (findings.Length > MaxMarks || System.Text.Encoding.UTF8.GetByteCount(json) > MaxJsonBytes))
            throw new InvalidDataException("Review exceeds 1,000 marks or 16 MiB of JSON. Save a share bundle instead.");
        if (editable && state.NextBadge > 1_000_001)
            throw new InvalidDataException("Badge numbers above 1,000,000 cannot be saved to an editable review.");
        return json;
    }

    internal static Session Example()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "examples");
        return Read(Path.Combine(path, "dashboard.png"), Path.Combine(path, "findings.json"));
    }

    internal static Session Open(string path)
    {
        string folder = Directory.Exists(path) ? Path.GetFullPath(path) : Path.GetDirectoryName(Path.GetFullPath(path))!;
        string manifest = Directory.Exists(path) ? Path.Combine(folder, "manifest.json") : path;
        return Read(Path.Combine(folder, "base.png"), manifest, requireEditable: true);
    }

    internal static Session Read(string imagePath, string annotationsPath, bool requireEditable = false)
    {
        using var input = File.OpenRead(annotationsPath);
        if (input.Length > MaxJsonBytes) throw new InvalidDataException("Annotations exceed 16 MiB.");
        var doc = JsonSerializer.Deserialize<Document>(input, Json);
        if (doc?.Marks == null || doc.Marks.Length > MaxMarks)
            throw new InvalidDataException("Expected an object with a marks array of up to 1,000 findings.");
        if (doc.SchemaVersion is not (null or 1 or 2 or Version))
            throw new InvalidDataException("Unknown manifest version.");
        if (requireEditable && doc.SchemaVersion != Version)
            throw new InvalidDataException("This is a share bundle. Open a review saved with Save review instead.");
        bool editable = doc.SchemaVersion == Version;
        if (editable && (doc.NextBadge == null || doc.BaseSha256 == null || doc.OutputWidth == null ||
                         doc.OutputHeight == null || doc.SourceWidth == null || doc.SourceHeight == null))
            throw new InvalidDataException("Incomplete editable review metadata.");
        using var imageFile = File.OpenRead(imagePath);
        if (doc.BaseSha256 != null)
        {
            if (!string.Equals(doc.BaseSha256, Convert.ToHexString(SHA256.HashData(imageFile)), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The base image no longer matches this review.");
            imageFile.Position = 0;
        }
        var image = LoadImage(imageFile);
        int w = image.PixelWidth, h = image.PixelHeight;
        if ((doc.OutputWidth ?? w) != w || (doc.OutputHeight ?? h) != h ||
            (doc.SourceWidth ?? w) < w || (doc.SourceHeight ?? h) < h)
            throw new InvalidDataException("The image dimensions do not match the annotations.");

        var marks = new List<Mark>();
        var ids = new HashSet<Guid>();
        var badges = new HashSet<int>();
        int highest = 0;
        const double epsilon = 1e-8;
        foreach (var f in doc.Marks)
        {
            InvalidDataException Invalid(string reason) => new($"Mark {marks.Count + 1}: {reason}");
            if (f == null || f.Note == null || (editable && (f.Id == null || f.Badge == null || f.Decision == null)))
                throw Invalid("Incomplete finding.");
            if (f.Note.Contains('\0')) throw Invalid("Notes cannot contain NUL characters.");
            Guid id = f.Id ?? Guid.NewGuid();
            int badge = f.Badge ?? (highest + 1);
            if (id == Guid.Empty || !ids.Add(id) || badge <= 0 || badge > 1_000_000 || !badges.Add(badge))
                throw Invalid("IDs and positive badge numbers must be unique and valid.");
            highest = Math.Max(highest, badge);
            var decision = f.Decision switch
            {
                "accepted" => Decision.Accepted, "rejected" => Decision.Rejected,
                "pending" or null => Decision.Pending, _ => throw Invalid("Unknown decision.")
            };
            var shape = f.Shape switch
            {
                "rectangle" => MarkShape.Rectangle, "ellipse" => MarkShape.Ellipse,
                "freehand" => MarkShape.Freehand, _ => throw Invalid("Unknown shape.")
            };
            if (!Inside(f.X, f.Y) || f.Width < 0 || f.Height < 0 || !Inside(f.X + f.Width, f.Y + f.Height))
                throw Invalid("Geometry must fit inside the screenshot in physical pixels.");
            FreehandGeometry? geometry = null;
            if (shape == MarkShape.Freehand)
            {
                if (f.Fragments is not { Length: > 0 }) throw Invalid("Freehand marks need fragments.");
                foreach (var fragment in f.Fragments)
                    if (fragment == null || fragment.Length < 2 ||
                        fragment.Any(p => p == null || !Inside(p.X, p.Y)) || fragment.All(p => p == fragment[0]))
                        throw Invalid("Invalid freehand fragment.");
                geometry = new FreehandGeometry(f.Fragments.Select(part => part.Select(p => new Point(p.X, p.Y))));
                if (Math.Abs(geometry.Bounds.X - f.X) > epsilon || Math.Abs(geometry.Bounds.Y - f.Y) > epsilon ||
                    Math.Abs(geometry.Bounds.Width - f.Width) > epsilon || Math.Abs(geometry.Bounds.Height - f.Height) > epsilon)
                    throw Invalid("Freehand bounds disagree with the path.");
            }
            else if (f.Fragments != null || f.X < 0 || f.Y < 0 || f.X >= w || f.Y >= h ||
                     f.X + f.Width <= f.X || f.Y + f.Height <= f.Y)
                throw Invalid("Rectangles and ellipses need a positive area inside the image and no fragments.");
            var bounds = geometry?.Bounds ?? new Rect(f.X, f.Y, f.Width, f.Height);
            marks.Add(new Mark(id, badge, shape, bounds.X, bounds.Y, bounds.Width, bounds.Height, f.Note)
                { Geometry = geometry, Decision = decision });
        }
        int next = doc.NextBadge ?? highest + 1;
        if (next <= highest || next > 1_000_001) throw new InvalidDataException("Invalid next badge number.");
        return new Session(image, marks, next, doc.SourceWidth ?? w, doc.SourceHeight ?? h);

        // Clipping a segment to the crop edge can leave sub-pixel floating point noise.
        bool Inside(double x, double y) => x >= -epsilon && y >= -epsilon && x <= w + epsilon && y <= h + epsilon;
    }

    internal static BitmapSource LoadImage(Stream file)
    {
        // Decode on demand to check dimensions before allocating a full pixel buffer.
        var image = BitmapFrame.Create(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        Session.CheckSize(image);
        return image;
    }
}
