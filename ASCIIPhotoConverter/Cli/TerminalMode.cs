using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ASCIIPhotoConverter.Cli;

[SupportedOSPlatform("windows")]
internal sealed class TerminalMode : IDisposable
{
    private const int StandardOutput = -11;
    private const uint VirtualTerminalProcessing = 0x0004;
    private readonly IntPtr handle;
    private readonly uint original;

    private TerminalMode(IntPtr handle, uint original)
    {
        this.handle = handle;
        this.original = original;
    }

    public static TerminalMode? EnableAnsi()
    {
        IntPtr handle = GetStdHandle(StandardOutput);
        if (!GetConsoleMode(handle, out uint mode) || (mode & VirtualTerminalProcessing) != 0 ||
            !SetConsoleMode(handle, mode | VirtualTerminalProcessing))
            return null;
        return new TerminalMode(handle, mode);
    }

    public void Dispose() => SetConsoleMode(handle, original);

    [DllImport("kernel32")]
    private static extern IntPtr GetStdHandle(int standardHandle);

    [DllImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);
}
