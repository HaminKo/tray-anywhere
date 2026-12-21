using System.Drawing;
using System.Windows.Forms;

namespace TrayAnywhere;

// A line across the grid that splits a section's icons into groups (To do 32): the icons
// after it start a new row. "Add divider" in the grid's right-click menu adds one; the user
// drags it up and down to its place (the grid decides where it lands) and removes it with
// "Remove divider" in its own right-click menu. A button, so it can be dragged like a
// tile (DragButton), with a border while the mouse is over it, as the tiles have.
internal sealed class Divider : DragButton
{
    private readonly Color lineColor;
    private readonly int lineWidth;
    // Between the line's ends and the grid's sides.
    private readonly int inset;

    // menu: its right-click menu, disposed with it.
    public Divider(string key, ContextMenuStrip menu, Color background, Color hoverBorder, Color lineColor, int lineWidth, int inset)
    {
        Key = key;
        this.lineColor = lineColor;
        this.lineWidth = lineWidth;
        this.inset = inset;
        IconTile.UseFlatLook(this, background, hoverBorder, lineWidth);
        ContextMenuStrip = menu;
        // Its AutomationId and its name in UI Automation (screen readers, the GUI test).
        Name = "Divider";
        AccessibleName = "Divider";
        // Not reached with Tab: it does nothing on Enter or Space.
        TabStop = false;
    }

    // Its key in the saved icon order (IconOrder).
    public string Key { get; }

    protected override bool MovesSideways => false;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var brush = new SolidBrush(lineColor);
        e.Graphics.FillRectangle(brush, inset, (Height - lineWidth) / 2, Width - 2 * inset, lineWidth);
    }

    // A right click: its own menu, on this monitor at the click (AppMenu).
    protected override void WndProc(ref Message m)
    {
        if (!AppMenu.OpenAtClick(this, m))
        {
            base.WndProc(ref m);
        }
    }

    protected override void Dispose(bool disposing)
    {
        // A control doesn't dispose its ContextMenuStrip; this one was made for this divider only.
        var menu = ContextMenuStrip;
        base.Dispose(disposing);
        if (disposing)
        {
            menu?.Dispose();
        }
    }
}
