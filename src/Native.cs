using System.Runtime.InteropServices;
using System.Text;
namespace Driftdesk;

static class Native
{
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20, GWLP_HWNDPARENT = -8;
    public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000;
    public const int WS_THICKFRAME = 0x40000;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_ASYNCWINDOWPOS = 0x4000;
    public static readonly IntPtr HWND_BOTTOM = 1, HWND_TOPMOST = -1, HWND_NOTOPMOST = -2;

    public struct RECT
    {
        public int L, T, R, B;
        public int W => R - L; public int H => B - T;
        public static RECT From(Rectangle r) => new() { L = r.Left, T = r.Top, R = r.Right, B = r.Bottom };
    }
    public struct POINT { public int X, Y; }
    public struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
    public struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT min, max; public RECT normal; }
    public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
    struct BLURBEHIND { public int flags; public bool enable; public IntPtr rgn; public bool transition; }

    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32", SetLastError = true)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] public static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32")] public static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] public static extern IntPtr SetWindowsHookExW(int id, HookProc cb, IntPtr mod, uint tid);
    [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte a, uint f);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfoW(uint a, uint n, StringBuilder s, uint f);
    [DllImport("user32")] public static extern bool LockWorkStation();
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int n);
    [DllImport("dwmapi")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLURBEHIND b);
    [DllImport("gdi32")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
    [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr o);

    public static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowTextW(h, s, 512); return s.ToString(); }
    public static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassNameW(h, s, 256); return s.ToString(); }
    public static bool Cloaked(IntPtr h) => DwmGetWindowAttribute(h, 14, out int v, 4) == 0 && v != 0;
    /// Visible frame, without the invisible resize borders Windows adds.
    public static RECT Frame(IntPtr h)
    {
        if (DwmGetWindowAttribute(h, 9, out RECT r, 16) != 0) GetWindowRect(h, out r);
        return r;
    }
    public static uint Pid(IntPtr h) { GetWindowThreadProcessId(h, out uint p); return p; }
    public static string ProcName(IntPtr h)
    {
        try { using var p = System.Diagnostics.Process.GetProcessById((int)Pid(h)); return p.ProcessName; }
        catch { return ""; }
    }
    public static void MakeTransparent(IntPtr h)
    {
        var rgn = CreateRectRgn(0, 0, -1, -1); // empty region: per-pixel alpha with no blur
        var b = new BLURBEHIND { flags = 3, enable = true, rgn = rgn };
        DwmEnableBlurBehindWindow(h, ref b);
        DeleteObject(rgn);
        SetLong(h, GWL_EXSTYLE, GetLong(h, GWL_EXSTYLE) | WS_EX_LAYERED);
        SetLayeredWindowAttributes(h, 0, 255, 2);
    }

    // ---- app icons
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(Size size, int flags, out IntPtr hbmp); }
    [DllImport("shell32", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string p, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory f);
    struct BITMAP { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; }
    [DllImport("gdi32")] static extern int GetObjectW(IntPtr h, int n, out BITMAP b);

    /// Brings a running app's window to the front. False when it has none.
    public static bool Raise(string process)
    {
        var h = System.Diagnostics.Process.GetProcessesByName(process).Select(p => p.MainWindowHandle).FirstOrDefault(x => x != 0);
        if (h == 0) return false;
        if (IsIconic(h)) ShowWindowAsync(h, 9);
        SetForegroundWindow(h); return true;
    }
    public static byte[] IconPng(string parsingName, int size)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(parsingName, 0, ref iid, out var f) != 0) return null;
        if (f.GetImage(new Size(size, size), 0x4 /* icon only */, out var hb) != 0) return null;
        try
        {
            GetObjectW(hb, Marshal.SizeOf<BITMAP>(), out var b);
            if (b.bits == 0 || b.bpp != 32) return null;
            using var src = new Bitmap(b.w, b.h, b.stride, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, b.bits);
            using var copy = new Bitmap(src);
            copy.RotateFlip(RotateFlipType.RotateNoneFlipY); // DIB rows are bottom-up
            using var ms = new MemoryStream();
            copy.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }
        finally { DeleteObject(hb); }
    }
}
