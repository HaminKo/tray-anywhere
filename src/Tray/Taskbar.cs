using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using Microsoft.Win32;

namespace Tray;

// Reads the Windows taskbar's tray through UI Automation. Everything that depends on
// how the taskbar is built (window classes, AutomationIds) is in this file, so a
// Windows update that changes it is fixed here. The tree is described in
// docs/research/uia-tray.md.
public static class Taskbar
{
    // A XAML pane: inside the primary taskbar's window, and inside the overflow window.
    // In the overflow the tray buttons are its direct children. On the taskbar they were
    // too, beside TaskbarFrame (Start and the task list); since 2026-12-20 (build
    // 26300.10251) they are TaskbarFrame's children, after the task list (measured).
    // Searching only direct children skips the task list's buttons either way.
    private const string TrayPaneClass = "Windows.UI.Input.InputSite.WindowClass";
    private const string TaskbarFrameId = "TaskbarFrame";

    // The overflow flyout (behind the "Show Hidden Icons" arrow) is its own top-level
    // window. Explorer creates it the first time the flyout opens; from then on it exists
    // while the flyout is closed, hidden, and keeps its buttons up to date (measured on
    // build 26300). Its pane is a child of the bridge window, which is a child of the
    // overflow window.
    private const string OverflowWindowClass = "TopLevelWindowForOverflowXamlIsland";
    private const string OverflowBridgeClass = "Windows.UI.Composition.DesktopWindowContentBridge";

    // The overflow arrow's name. Nothing else tells it apart from the input indicators
    // (measured), so this only works while Windows' display language is English.
    private const string OverflowArrowName = "Show Hidden Icons";

    // Settings' "Hidden icon menu" switch (Personalization > Taskbar > Other system tray
    // icons): 1 while on, 0 while off. Off removes the arrow but leaves the hidden icons
    // hidden. Undocumented; found by a registry search (measured on build 26300).
    private const string TrayNotifyKey = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\TrayNotify";
    private const string HiddenIconMenuValue = "SystemTrayChevronVisibility";

    // App icons and Windows' own tray buttons have these AutomationIds.
    private const string AppIconId = "NotifyItemIcon";
    private const string SystemIconId = "SystemTrayIcon";

    // Reads the tray buttons on the primary taskbar, in the taskbar's order (left to right).
    // App icons get their Picture as the taskbar shows it now (null if drawing fails).
    // Throws InvalidOperationException that names the part it could not find.
    public static List<TrayItem> ReadVisibleItems()
    {
        var taskbar = FindTaskbar();
        using var picture = DrawWindow(taskbar, out var pictureBounds);
        var pane = FindTrayPane(taskbar);
        var items = ReadButtons(
            TrayButtonsParent(pane), WindowOf(pane), TrayItemKind.Pinned, picture, pictureBounds);

        // The clock and Show Desktop are always there, so none at all means the tree changed.
        if (items.Count == 0)
        {
            throw new InvalidOperationException(
                $"UI Automation found no tray buttons ({AppIconId} or {SystemIconId}) under {TrayPaneClass}.");
        }
        return items;
    }

    // Reads the app icons in the overflow, in the flyout's order, from its hidden window.
    // While the flyout is closed they have no position: their Bounds are empty.
    // After Explorer starts, the overflow window doesn't exist until the flyout has been
    // opened once. With openIfMissing, this then opens and closes the flyout (a flash of
    // about 0.2 s; the keyboard focus moves to the taskbar) and sets openedFlyout. Pass
    // false when reading every few seconds, so a failure can't flash it again and again.
    // With no window and no arrow, nothing is hidden: returns an empty list, unless Settings'
    // "Hidden icon menu" is off: then hidden icons can't be read, and it throws.
    // Throws InvalidOperationException that names the part it could not find.
    public static List<TrayItem> ReadOverflowItems(bool openIfMissing, out bool openedFlyout)
    {
        openedFlyout = false;
        if (FindWindowEx(IntPtr.Zero, IntPtr.Zero, OverflowWindowClass, null) == IntPtr.Zero)
        {
            // Windows removes the arrow when every icon is on the taskbar, and also while
            // the "Hidden icon menu" switch is off, which leaves the hidden icons hidden.
            // Without the arrow nothing can make Explorer create the window (measured).
            // The arrow is found by its name, so on a Windows in another language this
            // also reads as "nothing hidden" (accepted: docs/decisions.md).
            var arrow = FindArrow();
            if (arrow == null)
            {
                if (HiddenIconMenuIsOff())
                {
                    throw new InvalidOperationException(
                        "Windows' \"Hidden icon menu\" is off, so hidden icons, if any, can't be read "
                        + "(Settings > Personalization > Taskbar > Other system tray icons).");
                }
                return [];
            }
            if (openIfMissing)
            {
                OpenAndCloseOverflow(arrow);
                openedFlyout = true;
            }
        }

        // UI Automation doesn't walk down into a hidden window, so find the pane's own
        // window with Win32 and start UI Automation there.
        var overflowWindow = FindWindowByClass(
            IntPtr.Zero, OverflowWindowClass, "the overflow flyout; Explorer creates it the first time the flyout opens");
        var bridge = FindWindowByClass(overflowWindow, OverflowBridgeClass, $"inside {OverflowWindowClass}");
        var paneWindow = FindWindowByClass(bridge, TrayPaneClass, $"inside {OverflowBridgeClass}");

        // No buttons is fine: every icon may be shown on the taskbar. No pictures: the
        // window is hidden, so there is nothing to draw.
        return ReadButtons(
            AutomationElement.FromHandle(paneWindow), paneWindow, TrayItemKind.Overflow, null, Rectangle.Empty);
    }

    // The primary taskbar's window.
    private static IntPtr FindTaskbar() => FindWindowByClass(IntPtr.Zero, "Shell_TrayWnd", "the primary taskbar");

    // The XAML pane in the primary taskbar that holds the tray buttons.
    private static AutomationElement FindTrayPane(IntPtr taskbar)
    {
        var isTrayPane = new PropertyCondition(AutomationElement.ClassNameProperty, TrayPaneClass);
        return AutomationElement.FromHandle(taskbar).FindFirst(TreeScope.Children, isTrayPane)
            ?? throw new InvalidOperationException($"UI Automation found no {TrayPaneClass} under Shell_TrayWnd.");
    }

    // The element whose direct children are the taskbar's tray buttons: the pane, or
    // TaskbarFrame inside it on newer builds (see TrayPaneClass). The pane wins while it
    // holds any, so the older layout still reads.
    private static AutomationElement TrayButtonsParent(AutomationElement pane)
    {
        if (pane.FindFirst(TreeScope.Children, IsTrayButton) != null)
        {
            return pane;
        }
        var isFrame = new PropertyCondition(AutomationElement.AutomationIdProperty, TaskbarFrameId);
        return pane.FindFirst(TreeScope.Children, isFrame) ?? pane;
    }

    // The window an element belongs to. TaskbarFrame and the buttons have none of their own
    // (0), so this is asked of the pane.
    private static IntPtr WindowOf(AutomationElement pane) => new(pane.Current.NativeWindowHandle);

    // The overflow arrow on the primary taskbar, found by its name; null if there is none.
    private static AutomationElement? FindArrow()
    {
        var isArrow = new PropertyCondition(AutomationElement.NameProperty, OverflowArrowName);
        return TrayButtonsParent(FindTrayPane(FindTaskbar())).FindFirst(TreeScope.Children, isArrow);
    }

    // Whether Settings' "Hidden icon menu" switch is off. A missing value (a Windows
    // without the switch) counts as on.
    private static bool HiddenIconMenuIsOff()
    {
        using var key = Registry.CurrentUser.OpenSubKey(TrayNotifyKey);
        return key?.GetValue(HiddenIconMenuValue) is int value && value == 0;
    }

    // Opens the flyout by invoking the overflow arrow, waits until the overflow window
    // shows (124 ms on a first opening, measured), then invokes the arrow again, which
    // closes it. The window then stays, hidden. Waits at most 3 s, far more than measured,
    // so that a slow opening isn't left open on screen; then throws.
    private static void OpenAndCloseOverflow(AutomationElement arrow)
    {
        var invoke = (InvokePattern)arrow.GetCurrentPattern(InvokePattern.Pattern);
        invoke.Invoke();

        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 3000)
        {
            var window = FindWindowEx(IntPtr.Zero, IntPtr.Zero, OverflowWindowClass, null);
            if (window != IntPtr.Zero && IsWindowVisible(window))
            {
                // Invoking the arrow again closes the flyout. Only now: had it not opened
                // yet, a second invoke could leave it open.
                invoke.Invoke();
                return;
            }
            Thread.Sleep(10);
        }
        throw new InvalidOperationException(
            $"Invoked \"{OverflowArrowName}\", but no {OverflowWindowClass} showed within 3 s.");
    }

    // App icons and Windows' own tray buttons, by their AutomationId.
    private static readonly OrCondition IsTrayButton = new(
        new PropertyCondition(AutomationElement.AutomationIdProperty, AppIconId),
        new PropertyCondition(AutomationElement.AutomationIdProperty, SystemIconId));

    // Reads the tray buttons that are parent's direct children, in order. paneWindow: the
    // pane's own window (TrayPaneClass), where a right click starts looking for the button.
    // App icons get appIconKind and, if a picture of the window is given, their part of it;
    // Windows' own buttons get System.
    private static List<TrayItem> ReadButtons(
        AutomationElement parent, IntPtr paneWindow, TrayItemKind appIconKind, Bitmap? windowPicture, Rectangle windowBounds)
    {
        var buttons = parent.FindAll(TreeScope.Children, IsTrayButton);

        var items = new List<TrayItem>();
        foreach (AutomationElement button in buttons)
        {
            var info = button.Current;
            var kind = info.AutomationId == AppIconId ? appIconKind : TrayItemKind.System;
            var picture = kind != TrayItemKind.System && windowPicture != null
                ? CutOutIcon(button, windowPicture, windowBounds)
                : null;
            items.Add(new TrayItem(info.Name, kind, ToRectangle(info.BoundingRectangle), Picture: picture)
            {
                Button = new TrayButton(button, paneWindow),
            });
        }
        return items;
    }

    // Draws a window as it looks now, even where other windows cover it (a full-screen
    // window over the taskbar, measured), in physical pixels; 34-59 ms for the taskbar
    // (measured). bounds: where the window is on screen. Returns null if Windows can't
    // draw it, e.g. while it is hidden.
    private static Bitmap? DrawWindow(IntPtr window, out Rectangle bounds)
    {
        // Physical pixels, like UI Automation's rectangles: without this, a program that
        // isn't DPI aware gets the window's rectangle scaled to its own scale.
        var oldContext = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try
        {
            GetWindowRect(window, out var r);
            bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return null;
            }
            var picture = new Bitmap(bounds.Width, bounds.Height);
            bool drawn;
            using (var graphics = Graphics.FromImage(picture))
            {
                var dc = graphics.GetHdc();
                drawn = PrintWindow(window, dc, PwRenderFullContent);
                graphics.ReleaseHdc(dc);
            }
            if (!drawn)
            {
                picture.Dispose();
                return null;
            }
            return picture;
        }
        catch (ExternalException)
        {
            // GDI+ couldn't make the picture (e.g. out of memory): no pictures this time,
            // but the icons are still read.
            bounds = Rectangle.Empty;
            return null;
        }
        finally
        {
            SetThreadDpiAwarenessContext(oldContext);
        }
    }

    // A button's icon cut out of the window's picture, as PNG bytes. The icon is the
    // button's first Image child (24x24 here): the button itself can be wider (Session
    // Inbox's was 613 px once, measured). Null if it isn't inside the picture.
    private static byte[]? CutOutIcon(AutomationElement button, Bitmap windowPicture, Rectangle windowBounds)
    {
        var isImage = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Image);
        var image = button.FindFirst(TreeScope.Children, isImage);
        if (image == null)
        {
            return null;
        }
        var place = ToRectangle(image.Current.BoundingRectangle);
        place.Offset(-windowBounds.X, -windowBounds.Y);
        if (place.Width <= 0 || place.Height <= 0 || !new Rectangle(0, 0, windowPicture.Width, windowPicture.Height).Contains(place))
        {
            return null;
        }
        using var icon = windowPicture.Clone(place, windowPicture.PixelFormat);
        using var png = new MemoryStream();
        icon.Save(png, ImageFormat.Png);
        return png.ToArray();
    }

    // Win32: the first window with this class among the parent's direct children;
    // IntPtr.Zero as the parent searches the top-level windows. Throws if there is none.
    // Asking UI Automation to search the desktop's windows instead took 100-370 ms per
    // read; this takes 1-5 ms (measured).
    private static IntPtr FindWindowByClass(IntPtr parent, string className, string where)
    {
        var window = FindWindowEx(parent, IntPtr.Zero, className, null);
        if (window == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Found no window with class {className} ({where}).");
        }
        return window;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    private struct Win32Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Win32Rect rect);

    // PW_RENDERFULLCONTENT: also draws what DirectComposition draws, such as the taskbar's
    // XAML content.
    private const uint PwRenderFullContent = 2;

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

    // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2.
    private static readonly IntPtr PerMonitorAwareV2 = new IntPtr(-4);

    // Sets the DPI awareness of the calling thread only; returns the old one.
    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    // UI Automation gives pixels as doubles; WinForms uses whole numbers.
    // An element that isn't drawn reports an empty rectangle with infinite values.
    private static Rectangle ToRectangle(Rect r)
    {
        if (r.IsEmpty)
        {
            return Rectangle.Empty;
        }
        return new Rectangle(
            (int)Math.Round(r.X), (int)Math.Round(r.Y), (int)Math.Round(r.Width), (int)Math.Round(r.Height));
    }
}
