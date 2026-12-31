using System.Runtime.InteropServices;
using static Driftdesk.Native;
namespace Driftdesk;

/// Hold the right button on the desktop or a widget and drag to move the infinite desktop. A right-click without a drag is passed on.
/// Runs on its own thread, because Windows holds back the mouse everywhere while a hook is busy.
class RightDrag(IntPtr desk, Action<string, int, int> tell)
{
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct INPUT { [FieldOffset(20)] public uint flags; [FieldOffset(32)] public nint extra; } // type 0 is the mouse
    [DllImport("user32")] static extern uint SendInput(int n, INPUT[] i, int size);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32")] static extern bool PostThreadMessageW(uint thread, uint msg, nint w, nint l);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    const nint Ours = 0x44524946; // marks the click we pass on, so it is not caught again
    const int Slack = 6;
    uint thread; bool down, dragging; POINT from; long last;

    public void Set(bool on)
    {
        if (on == (thread != 0)) return;
        if (!on) { PostThreadMessageW(thread, 0x12 /* WM_QUIT */, 0, 0); thread = 0; return; }
        using var started = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            HookProc cb = Hook; var h = SetWindowsHookExW(14, cb, 0, 0); thread = GetCurrentThreadId(); started.Set();
            Application.Run(); UnhookWindowsHookEx(h); GC.KeepAlive(cb); down = false;
        }) { IsBackground = true };
        t.Start(); started.Wait();
    }

    IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code < 0 || !(w == 0x204 || down && w is 0x200 or 0x205)) return CallNextHookEx(0, code, w, l);
        var m = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(l);
        if (m.extra == Ours) return CallNextHookEx(0, code, w, l);
        if (w == 0x204)
        {
            var root = GetAncestor(WindowFromPoint(m.pt), 2);
            if (root != desk && Class(root) is not ("Progman" or "WorkerW")) return CallNextHookEx(0, code, w, l);
            down = true; dragging = false; from = m.pt; return 1;
        }
        int x = m.pt.X - from.X, y = m.pt.Y - from.Y;
        if (w == 0x200)
        {
            if (!dragging && Math.Max(Math.Abs(x), Math.Abs(y)) > Slack) { dragging = true; tell("start", 0, 0); }
            if (dragging && Environment.TickCount64 - last >= 8) { last = Environment.TickCount64; tell("move", x, y); }
            return CallNextHookEx(0, code, w, l);
        }
        down = false;
        if (dragging) { tell("move", x, y); tell("end", 0, 0); }
        else ThreadPool.QueueUserWorkItem(_ => SendInput(2, [new() { flags = 0x8, extra = Ours }, new() { flags = 0x10, extra = Ours }], Marshal.SizeOf<INPUT>()));
        return 1;
    }
}
