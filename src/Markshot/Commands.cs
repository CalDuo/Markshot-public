using System.IO;
using System.Windows;

namespace Markshot;

internal static class Commands
{
    private const string Usage = """
        Markshot - local screenshot reviews
        Markshot.exe                                      Start the tray app
        Markshot.exe demo                                 Edit the included sample
        Markshot.exe render --image <file> --annotations <json> --output <new-folder>
        Markshot.exe open <review-folder-or-manifest>
        Markshot.exe accepted <review-folder-or-manifest>   Print accepted findings as JSON
        In PowerShell, pipe render to Out-Host to wait for this Windows application.
        """;

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is ["--help"] or ["-h"])
        {
            output.WriteLine(Usage);
            return 0;
        }
        try
        {
            if (args is ["accepted", var review])
            {
                output.WriteLine(Review.AcceptedJson(Review.Open(review)));
                return 0;
            }
            if (args is ["open", _] or ["demo"])
            {
                var state = args.Length == 1 ? Review.Example() : Review.Open(args[1]);
                var app = new App { ShutdownMode = ShutdownMode.OnMainWindowClose };
                return app.Run(new Editor(state));
            }
            if (args.Length == 7 && args[0] == "render")
            {
                var options = new Dictionary<string, string>();
                for (int i = 1; i < args.Length; i += 2)
                    if (args[i] is not ("--image" or "--annotations" or "--output") ||
                        string.IsNullOrWhiteSpace(args[i + 1]) || !options.TryAdd(args[i], args[i + 1]))
                        return InvalidArguments();
                var state = Review.Read(options["--image"], options["--annotations"]);
                string folder = Bundle.Write(state, options["--output"], editable: true);
                output.WriteLine(folder);
                if (!File.Exists(Path.Combine(folder, "review.png")))
                    error.WriteLine("Review saved without review.png. Use marked.png and notes.md for these large notes or dimensions.");
                return 0;
            }
            return InvalidArguments();
        }
        catch (Exception ex)
        {
            error.WriteLine($"Markshot: {ex.Message}");
            return 1;
        }

        int InvalidArguments()
        {
            error.WriteLine(Usage);
            return 2;
        }
    }
}
