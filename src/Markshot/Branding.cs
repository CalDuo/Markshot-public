using System.IO;
using System.Windows.Media.Imaging;

namespace Markshot;

internal static class Branding
{
    private const string ResourceName = "Markshot.Branding.markshot.ico";

    internal static Stream OpenIcon() => typeof(Branding).Assembly.GetManifestResourceStream(ResourceName)
        ?? throw new InvalidOperationException("The Markshot icon resource is missing.");

    internal static BitmapFrame WindowIcon { get; } = LoadWindowIcon();

    private static BitmapFrame LoadWindowIcon()
    {
        using var stream = OpenIcon();
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        frame.Freeze();
        return frame;
    }
}
