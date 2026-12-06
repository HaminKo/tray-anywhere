using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayAnywhere;

// What the app's own windows share: the grid and the floating buttons stay on top, and
// they and the settings window stay inside the free area of their own monitor.
internal static class TopWindow
{
    // Puts a window in front again with its always-on-top flag, only when needed: Windows
    // can drop the flag (the grid), and a window can sink below normal windows with the
    // flag kept (the buttons; what sinks them is unknown; docs/research/winforms-dpi.md).
    // Only when needed, because setting it also lifts the window above other always-on-top
    // windows, such as notification popups in the same corner. Not through Form.TopMost,
    // which would also activate the window and take the keyboard focus.
    public static void KeepOnTop(Form window)
    {
        var handle = window.Handle;
        if ((GetWindowLong(handle, GwlExStyle) & WsExTopmost) == 0 || Sunk(handle))
        {
            SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate);
        }
    }

    // True when a window the user can see, and that isn't always on top, is in front of
    // this one where the two overlap: Windows keeps such windows behind the always-on-top
    // ones, so this one has sunk. Only where they overlap: a taskbar that Windows took the
    // flag from during a full-screen program stays in front of other windows (measured,
    // docs/research/full-screen.md), and lifting the window for one that covers nothing
    // would put it above notification popups for nothing. EnumWindows gives the top
    // windows from the front, so in its place it stops after the few always-on-top windows
    // in front of this one.
    private static bool Sunk(IntPtr window)
    {
        if (!FullScreen.VisibleBounds(window, out var bounds))
        {
            return false;
        }
        var sunk = false;
        // Returns true to go on to the next window, false to stop.
        EnumWindows((other, _) =>
        {
            if (other == window)
            {
                return false;
            }
            sunk = IsWindowVisible(other) && !FullScreen.IsCloaked(other) && (GetWindowLong(other, GwlExStyle) & WsExTopmost) == 0
                && FullScreen.VisibleBounds(other, out var visible) && Overlap(visible, bounds);
            return !sunk;
        }, IntPtr.Zero);
        return sunk;
    }

    // An area in common, not only a shared edge or a window 0 pixels wide.
    private static bool Overlap(Rectangle a, Rectangle b)
    {
        var common = Rectangle.Intersect(a, b);
        return common.Width > 0 && common.Height > 0;
    }

    // The point nearest to the given place where a window of this size is fully inside
    // the area (a monitor without its taskbar).
    public static Point KeepInside(Rectangle area, Point place, Size size) => new(
        Math.Max(area.Left, Math.Min(place.X, area.Right - size.Width)),
        Math.Max(area.Top, Math.Min(place.Y, area.Bottom - size.Height)));

    // For a window's WndProc: while the user drags the window by its title bar, Windows
    // asks with WM_MOVING where it may go; this keeps it inside the area (its monitor's
    // free area). A window laid out for one monitor's scaling stays there: moved to a
    // monitor with another scaling, WinForms resizes its text but not the window
    // (docs/research/winforms-dpi.md). Returns true when it handled the message.
    public static bool KeepOnMonitor(ref Message m, Rectangle area)
    {
        if (m.Msg != WmMoving)
        {
            return false;
        }
        var r = Marshal.PtrToStructure<Win32Rect>(m.LParam);
        var size = new Size(r.Right - r.Left, r.Bottom - r.Top);
        var place = KeepInside(area, new Point(r.Left, r.Top), size);
        r = new Win32Rect { Left = place.X, Top = place.Y, Right = place.X + size.Width, Bottom = place.Y + size.Height };
        Marshal.StructureToPtr(r, m.LParam, false);
        // Handled: Windows moves the window to the changed rectangle.
        m.Result = 1;
        return true;
    }

    // The always-on-top flag among a window's extended styles.
    public const int WsExTopmost = 0x8;
    private const int GwlExStyle = -20;
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoSize = 0x1;
    private const uint SwpNoMove = 0x2;
    private const uint SwpNoActivate = 0x10;
    private const int WmMoving = 0x0216;

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Rect
    {
        public int Left, Top, Right, Bottom;
    }

    private delegate bool EnumWindowsProc(IntPtr window, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
