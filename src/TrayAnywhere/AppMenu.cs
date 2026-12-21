using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace TrayAnywhere;

// The right-click menu of the floating buttons and of the grid's background, made in
// one place so they all offer the same. Each window gets a menu of its own: a window
// disposes its menu when it closes. The settings are in the settings window (SettingsForm).
// DarkMenu gives it Windows 11's dark look.
internal static class AppMenu
{
    // What Windows sends a window after a right click, or the menu key or Shift+F10.
    private const int WmContextMenu = 0x007B;

    // openSettings: what "Settings..." does. resetIconOrder: what "Reset icon order" does.
    // addDivider: what "Add divider" does, only in the grid's menu (null: no such item).
    public static ContextMenuStrip Create(Action openSettings, Action resetIconOrder, Action? addDivider = null)
    {
        var menu = new DarkMenu();
        // Once the menu has closed, so the settings window doesn't open while the menu
        // still holds the keyboard.
        menu.AddItem("Settings...", () => Later(openSettings));
        if (addDivider != null)
        {
            // Later too: the grid lays itself out again, and gets a new size.
            menu.AddItem("Add divider", () => Later(addDivider));
        }
        // Back to the tray's order, after icons were dragged in the grid.
        menu.AddItem("Reset icon order", resetIconOrder);
        // Exit set apart, as in OmniTab's menu.
        menu.AddLine();
        menu.AddItem("Exit tray-anywhere", Application.Exit);
        return menu;
    }

    // For a window's WndProc: a right click, or the menu key, opens the window's menu
    // (its ContextMenuStrip) and returns true. WinForms would open it to the right of the
    // click even at a monitor's right edge, and then show it on the monitor beyond
    // (docs/research/winforms-dpi.md); here it opens on the click's monitor, to the left
    // or above when there is no room to the right or below, as Windows' own menus do.
    // False for any other message, and for a click on the window's frame (the grid's title
    // bar), which goes on to Windows for its own window menu. Also for a control in a
    // window (a divider in the grid), with a menu of its own.
    public static bool OpenAtClick(Control window, Message m)
    {
        if (window.ContextMenuStrip is not { } menu || ClickOf(window, m) is not { } click)
        {
            return false;
        }
        Open(menu, window, click);
        return true;
    }

    // Where on screen the right click is that this message is about, or null if it isn't
    // one or it is outside the window's inside.
    public static Point? ClickOf(Control window, Message m)
    {
        if (m.Msg != WmContextMenu)
        {
            return null;
        }
        if (m.LParam == -1)
        {
            // The menu key or Shift+F10: in the window's middle, as WinForms opens it.
            return window.PointToScreen(new Point(window.ClientSize.Width / 2, window.ClientSize.Height / 2));
        }
        // The click on screen, in physical pixels: x in the low 16 bits and y in the high
        // ones, each below 0 on a monitor left of or above the main one.
        var point = m.LParam.ToInt64();
        var click = new Point((short)(point & 0xFFFF), (short)((point >> 16) & 0xFFFF));
        return window.ClientRectangle.Contains(window.PointToClient(click)) ? click : null;
    }

    // Opens a menu with a corner at this point on screen, as a right click there would:
    // right of and below it where it fits on the point's monitor, else left of or above
    // it. owner: the control the menu belongs to, under the point.
    public static void Open(ContextMenuStrip menu, Control owner, Point click)
    {
        var area = Screen.FromPoint(click).WorkingArea;
        // Opened towards where it fits by its size before it shows, so WinForms keeps it
        // on this monitor...
        var guess = Place(click, menu.GetPreferredSize(Size.Empty), area);
        var left = guess.X < click.X;
        var above = guess.Y < click.Y;
        var direction = above
            ? (left ? ToolStripDropDownDirection.AboveLeft : ToolStripDropDownDirection.AboveRight)
            : (left ? ToolStripDropDownDirection.BelowLeft : ToolStripDropDownDirection.BelowRight);
        menu.Show(owner, owner.PointToClient(click), direction);
        // ...then placed again by its real size. That size is known only once it shows:
        // before, it is a little off, and on a monitor with other scaling than the menu
        // had, WinForms places it with its old size and then resizes it (measured: 52 px
        // left of the click; docs/research/winforms-dpi.md).
        var place = Place(click, menu.Size, area);
        if (menu.Location != place)
        {
            menu.Location = place;
        }
    }

    // A menu's top-left corner for a click: the menu right of and below the click where it
    // fits in the monitor's free area, else left of or above it.
    private static Point Place(Point click, Size size, Rectangle area) => new(
        click.X + size.Width > area.Right ? click.X - size.Width : click.X,
        click.Y + size.Height > area.Bottom ? click.Y - size.Height : click.Y);

    // Runs the action after the current click, once the UI thread is free again.
    public static void Later(Action action) => SynchronizationContext.Current?.Post(_ => action(), null);
}
