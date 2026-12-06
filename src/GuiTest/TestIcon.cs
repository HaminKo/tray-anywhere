using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GuiTest;

// A tray icon of the test's own, so the test can check that the grid shows a new icon,
// passes left and right clicks on to it and drops it when it goes, without clicking any
// of the user's real icons. Windows puts a new program's icon in the overflow.
internal sealed class TestIcon : IDisposable
{
    // Its tooltip; the tray button and the grid's tile get it as their name.
    public const string Name = "tray-anywhere GUI test";

    private readonly NotifyIcon icon = new() { Icon = SystemIcons.Application, Text = Name, Visible = true };

    public TestIcon() => icon.MouseClick += (_, e) =>
    {
        Clicks.Add(e.Button);
        // As a program does on a right click: its menu, in the wrong place; new ones each
        // time.
        if (e.Button == MouseButtons.Right && OpenMenus != null)
        {
            CloseMenus();
            Menus = OpenMenus();
        }
    };

    // The mouse buttons of the clicks it got, in order. WinForms adds them on this thread
    // while the test waits (Checks.WaitUntil lets its messages through).
    public List<MouseButtons> Clicks { get; } = [];

    // What a right click opens: windows like a program's tray menu (TestWindow.SteamLikeMenu,
    // TestWindow.QtLikeMenu), in the order they show; null: nothing.
    public Func<TestWindow[]>? OpenMenus { get; set; }

    // Those windows, from the last right click.
    public TestWindow[] Menus { get; private set; } = [];

    // Closes the windows from the last right click, if any are open.
    public void CloseMenus()
    {
        foreach (var menu in Menus)
        {
            menu.Dispose();
        }
        Menus = [];
    }

    // A balloon from the icon, as old tray programs show one; Windows shows it as a
    // notification popup (a toast).
    public void ShowBalloon(string text) => icon.ShowBalloonTip(5000, Name, text, ToolTipIcon.None);

    // Takes the icon out of the tray, and closes the windows from its last right click.
    public void Dispose()
    {
        CloseMenus();
        icon.Dispose();
    }
}
