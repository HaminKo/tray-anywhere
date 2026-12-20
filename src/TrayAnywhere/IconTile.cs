using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Tray;

namespace TrayAnywhere;

// One icon in the grid: its picture on a flat button. A Button, so Tab, the arrow keys
// and Enter work without extra code. A left click or Enter raises Click; a right click
// or the menu key raises RightClick. It can be dragged to another place (DragButton).
internal sealed class IconTile : DragButton
{
    // Windows sends this after a right click, and for the menu key or Shift+F10 on the
    // focused tile. Unhandled, it goes up to the grid, which would show its Exit menu; a
    // right click on a tile belongs to the tray icon.
    private const int WmContextMenu = 0x007B;

    public IconTile(TrayItem item, Bitmap picture, Color background, Color hoverBorder, int borderWidth)
    {
        Item = item;
        Image = picture;
        UseFlatLook(this, background, hoverBorder, borderWidth);
    }

    // The tiles' look, which the grid's settings gear shares: flat on the background, with
    // a border while the mouse is over it. A lighter background would show the taskbar
    // pictures' own dark background as a square.
    public static void UseFlatLook(Button button, Color background, Color hoverBorder, int borderWidth)
    {
        button.BackColor = background;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = borderWidth;
        button.FlatAppearance.BorderColor = background;
        button.FlatAppearance.MouseOverBackColor = background;
        button.FlatAppearance.MouseDownBackColor = background;
        button.MouseEnter += (_, _) => button.FlatAppearance.BorderColor = hoverBorder;
        button.MouseLeave += (_, _) => button.FlatAppearance.BorderColor = background;
    }

    // The tray icon this tile stands for, from the latest read (the grid replaces it at
    // each refresh, so a click goes to the newest button). The attribute: WinForms asks
    // every settable property of a control to say whether its form designer saves it
    // (build error WFO1000); this app has no designer files.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TrayItem Item { get; set; }

    public event Action? RightClick;

    // Shows a new picture. The old one was made for this tile only.
    public void SetPicture(Bitmap picture)
    {
        var old = Image;
        Image = picture;
        old?.Dispose();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmContextMenu)
        {
            // Not during a drag: a drag never clicks the tray icon.
            if (!Dragging)
            {
                RightClick?.Invoke();
            }
            return;
        }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        // A Button doesn't dispose its Image; this one was made for this tile only.
        var picture = Image;
        base.Dispose(disposing);
        if (disposing)
        {
            picture?.Dispose();
        }
    }
}
