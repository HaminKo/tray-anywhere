using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace TrayAnywhere;

// A button in the grid that the user can drag to another place: pressed and moved, it
// follows the mouse within the grid (DragMoved), and the release drops it (Dropped)
// instead of clicking. The grid's icon tiles (IconTile) and dividers (Divider) are ones;
// the grid decides where a dragged one lands.
internal class DragButton : Button
{
    // The user drags the button: it has just moved with the mouse.
    public event Action? DragMoved;

    // The user let go of the button after dragging it.
    public event Action? Dropped;

    // True from a left press until its release.
    private bool pressed;
    // Where in the button the left button went down; it stays under the mouse during a drag.
    private Point pressPoint;
    // True while the release that ends a drag runs: it isn't a click.
    private bool ignoreClick;

    // True once the press has moved far enough to be a drag.
    protected bool Dragging { get; private set; }

    // False for a button that moves only up and down while dragged (a divider).
    protected virtual bool MovesSideways => true;

    // Where the mouse is in the grid during a drag, for a button that doesn't move with it
    // sideways (a divider): its place depends on the mouse, not on the button.
    public Point Pointer { get; private set; }

    // False while it can only be clicked, not dragged (the grid during a search). The
    // attribute: see IconTile.Item.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool CanDrag { get; set; } = true;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && CanDrag)
        {
            pressed = true;
            Dragging = false;
            pressPoint = e.Location;
        }
    }

    // As FloatingButton's drag, but from the message's place in the button rather than
    // Cursor.Position, so the GUI test can drag with messages and not the real mouse.
    // WinForms holds on to the mouse from press to release, so moves keep coming here
    // even when the mouse is outside the button.
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!pressed)
        {
            return;
        }
        var moved = new Size(e.X - pressPoint.X, e.Y - pressPoint.Y);
        // A small shake while clicking stays a click: Windows' own distance for a drag.
        var dragSize = SystemInformation.DragSize;
        if (!Dragging && Math.Abs(moved.Width) <= dragSize.Width / 2 && Math.Abs(moved.Height) <= dragSize.Height / 2)
        {
            return;
        }
        if (!Dragging)
        {
            Dragging = true;
            // In front of the other buttons while it passes over them.
            BringToFront();
        }
        Pointer = new Point(Left + e.X, Top + e.Y);
        // The press point under the mouse again, the whole button inside the grid.
        var area = Parent!.ClientSize;
        var place = Location + moved;
        var x = MovesSideways ? Math.Clamp(place.X, 0, area.Width - Width) : Left;
        Location = new Point(x, Math.Clamp(place.Y, 0, area.Height - Height));
        DragMoved?.Invoke();
    }

    // Button runs its click inside OnMouseUp when the mouse is over it at the release, as
    // it is over a dragged button: ignoreClick keeps that from clicking.
    protected override void OnMouseUp(MouseEventArgs e)
    {
        ignoreClick = Dragging;
        base.OnMouseUp(e);
        ignoreClick = false;
        if (e.Button == MouseButtons.Left)
        {
            EndPress();
        }
    }

    protected override void OnClick(EventArgs e)
    {
        if (!ignoreClick)
        {
            base.OnClick(e);
        }
    }

    // The mouse was taken away during a press (another window took it): a drag ends
    // where the button is. After a normal release WinForms lets go of the mouse too, but
    // OnMouseUp has ended the press by then.
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        EndPress();
    }

    private void EndPress()
    {
        pressed = false;
        if (Dragging)
        {
            Dragging = false;
            Dropped?.Invoke();
        }
    }
}
