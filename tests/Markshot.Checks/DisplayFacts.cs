using System.Runtime.InteropServices;

namespace Markshot.Checks;

internal static class DisplayFacts
{
    [StructLayout(LayoutKind.Sequential)]
    private struct AdvancedColorInfo
    {
        public uint Type, Size, AdapterLow;
        public int AdapterHigh;
        public uint Id, Flags, Encoding, BitsPerChannel;
    }
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths, IntPtr pathInfo, ref uint modes, IntPtr modeInfo, IntPtr topology);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo info);

    internal static int Print()
    {
        Console.WriteLine($"System DPI: {GetDpiForSystem()} (read-only)");
        int result = GetDisplayConfigBufferSizes(2, out uint paths, out uint modes);
        if (result != 0) { Console.WriteLine($"Display configuration query unavailable: {result}"); return 1; }
        IntPtr pathBuffer = Marshal.AllocHGlobal(checked((int)paths * 72));
        IntPtr modeBuffer = Marshal.AllocHGlobal(checked((int)modes * 64));
        try
        {
            result = QueryDisplayConfig(2, ref paths, pathBuffer, ref modes, modeBuffer, IntPtr.Zero);
            if (result != 0) { Console.WriteLine($"Active display paths unavailable: {result}"); return 1; }
            Console.WriteLine($"Active display paths: {paths}");
            for (int i = 0; i < paths; i++)
            {
                IntPtr target = pathBuffer + i * 72 + 20;
                var info = new AdvancedColorInfo
                {
                    Type = 9, Size = (uint)Marshal.SizeOf<AdvancedColorInfo>(),
                    AdapterLow = unchecked((uint)Marshal.ReadInt32(target)),
                    AdapterHigh = Marshal.ReadInt32(target, 4),
                    Id = unchecked((uint)Marshal.ReadInt32(target, 8))
                };
                int status = DisplayConfigGetDeviceInfo(ref info);
                Console.WriteLine(status == 0
                    ? $"Target {info.Id}: advancedColorSupported={(info.Flags & 1) != 0}, advancedColorEnabled={(info.Flags & 2) != 0}, bitsPerChannel={info.BitsPerChannel}, encoding={info.Encoding}; SDR={(info.Flags & 2) == 0}"
                    : $"Target {info.Id}: advanced-color state unverified, error {status}");
            }
            return 0;
        }
        finally { Marshal.FreeHGlobal(pathBuffer); Marshal.FreeHGlobal(modeBuffer); }
    }
}
