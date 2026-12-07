using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayAnywhere;

// The app's right-click menu in Windows 11's dark look, as OmniTab (the owner's other app)
// has its tray menu: a rounded box, a rounded highlight under the mouse, thin lines between
// groups, rows of Windows 11's size. WinForms' own menu is light and square, and its spacing
// stays the same pixels on every monitor, so this menu sets its sizes itself, in units of
// 1 px at 100 % scaling, at the scaling of the monitor it shows on
// (docs/research/app-menu.md). Where it opens is AppMenu.OpenAtClick's job.
internal sealed class DarkMenu : ContextMenuStrip
{
    // Windows 11's dark menu colors (OmniTab's): the highlight and the lines are white at
    // alpha 0x0F and 0x15 over the background, mixed here.
    private static readonly Color Background = Color.FromArgb(0x2C, 0x2C, 0x2C);
    private static readonly Color Highlight = Color.FromArgb(0x38, 0x38, 0x38);
    private static readonly Color LineColor = Color.FromArgb(0x3D, 0x3D, 0x3D);
    private static readonly Color TextColor = Color.White;
    // Windows 11's menu text, 14 px at 100 %. In points, so WinForms resizes it for the
    // scaling of the monitor the menu shows on. One for every menu: WinForms gives a menu a
    // new font then and leaves this one as it is (measured).
    private static readonly Font TextFont = new("Segoe UI", 10.5f);
    private const TextFormatFlags TextFlags =
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    // Segoe Fluent Icons' check mark, as Windows 11's menus tick an item.
    private const string TickSymbol = "\uE73E";
    private const string SymbolFont = "Segoe Fluent Icons";

    // Sizes in units.
    private const int RowHeight = 33;
    private const int LineHeight = 9;
    // Left of each text, and right of the longest one.
    private const int TextMargin = 16;
    // In a menu with ticks: the tick's box from the left edge, its size, the symbol's
    // height in it, and where every text starts, so the texts line up ticked or not.
    private const int TickLeft = 12;
    private const int TickSize = 16;
    private const int TickHeight = 12;
    private const int TickedTextMargin = 40;
    // Above the first row and below the last.
    private const int EdgeRoom = 4;
    // The highlight: in from the menu's sides, in from the next row, its corners' radius.
    private const int HighlightSide = 4;
    private const int HighlightGap = 1;
    private const int HighlightRadius = 4;

    // True once the menu has a row that can be ticked (AddChoice).
    private bool hasTicks;

    public DarkMenu()
    {
        Renderer = new Look();
        // No column for pictures in front of the text: the items have none.
        ShowImageMargin = false;
        Font = TextFont;
    }

    // An item that runs the action when clicked.
    public void AddItem(string text, Action click) => Items.Add(new Row(text, click));

    // One of a list of choices, with a tick if it is the current one; every text in the
    // menu then moves right to leave room for the tick.
    public void AddChoice(string text, bool ticked, Action click)
    {
        Items.Add(new Row(text, click) { Checked = ticked });
        hasTicks = true;
    }

    // A thin line between two groups of items.
    public void AddLine() => Items.Add(new Line());

    // As wide as the longest text with its margins; WinForms sizes the menu by this.
    public override Size GetPreferredSize(Size proposedSize)
    {
        var widest = Items.OfType<Row>()
            .Select(row => TextRenderer.MeasureText(row.Text, Font, Size.Empty, TextFlags).Width)
            .DefaultIfEmpty(0)
            .Max();
        return new Size(TextLeft(this) + widest + Px(this, TextMargin), base.GetPreferredSize(proposedSize).Height);
    }

    // Where the texts start, in the menu's pixels.
    private static int TextLeft(ToolStrip menu) => Px(menu, menu is DarkMenu { hasTicks: true } ? TickedTextMargin : TextMargin);

    // The room above the first row and below the last. WinForms asks again when the menu
    // shows at another scaling; a Padding set from outside it would replace by its own.
    protected override Padding DefaultPadding
    {
        get
        {
            var padding = base.DefaultPadding;
            var room = Px(this, EdgeRoom);
            return new Padding(padding.Left, room, padding.Right, room);
        }
    }

    // Rounded corners like Windows 11's own menus, drawn by Windows with a thin border. A
    // shadow only while Windows' "Show shadows under windows" is on: WinForms then asks
    // Windows for one (not seen: it is off on the owner's PC).
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var round = DwmCornerRound;
        DwmSetWindowAttribute(Handle, DwmWindowCornerPreference, ref round, sizeof(int));
    }

    // Units in a menu's pixels: 1.5 px each at 150 %.
    private static int Px(ToolStrip menu, int units) => (int)Math.Round(units * menu.DeviceDpi / 96f);

    private sealed class Row : ToolStripMenuItem
    {
        public Row(string text, Action click) : base(text, null, (_, _) => click()) { }

        public override Size GetPreferredSize(Size constrainingSize) =>
            new(base.GetPreferredSize(constrainingSize).Width, Owner is { } menu ? Px(menu, RowHeight) : RowHeight);
    }

    private sealed class Line : ToolStripSeparator
    {
        public override Size GetPreferredSize(Size constrainingSize) =>
            new(base.GetPreferredSize(constrainingSize).Width, Owner is { } menu ? Px(menu, LineHeight) : LineHeight);
    }

    // Draws the menu: WinForms asks it for each part. What isn't drawn here (a picture
    // column, a border) the menu doesn't have. Each item draws from its own top-left
    // corner, which can be a little right of the menu's left edge (a line's is: 2 px), so
    // the places below are measured from the menu's edge: minus the item's X.
    private sealed class Look : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(Background);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        // The highlight under the mouse, or on the item the arrow keys picked. As wide as
        // the menu: WinForms makes the items wider than the menu sized by GetPreferredSize.
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || e.ToolStrip is not { } menu)
            {
                return;
            }
            var side = Px(menu, HighlightSide);
            var gap = Px(menu, HighlightGap);
            var radius = Px(menu, HighlightRadius);
            var box = new Rectangle(side - e.Item.Bounds.X, gap, menu.Width - 2 * side, e.Item.Height - 2 * gap);
            using var brush = new SolidBrush(Highlight);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            // The size is the corners' width and height, twice their radius (measured).
            e.Graphics.FillRoundedRectangle(brush, box, new Size(2 * radius, 2 * radius));
        }

        // A line across the whole menu in the middle of its item.
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            if (e.ToolStrip is not { } menu)
            {
                return;
            }
            var thickness = Px(menu, 1);
            using var brush = new SolidBrush(LineColor);
            e.Graphics.FillRectangle(brush, -e.Item.Bounds.X, (e.Item.Height - thickness) / 2, menu.Width, thickness);
        }

        // The text, and a ticked choice's tick left of it. WinForms draws no tick itself
        // here: this renderer has none, and the menu no column for one.
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.ToolStrip is not { } menu)
            {
                return;
            }
            var left = TextLeft(menu) - e.Item.Bounds.X;
            var place = new Rectangle(left, 0, e.Item.Width - left, e.Item.Height);
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, place, TextColor, TextFlags);
            if (e.Item is ToolStripMenuItem { Checked: true })
            {
                var size = Px(menu, TickSize);
                var tick = new Rectangle(Px(menu, TickLeft) - e.Item.Bounds.X, (e.Item.Height - size) / 2, size, size);
                // In pixels at the menu's scaling: WinForms resizes only the menu's own font.
                using var font = new Font(SymbolFont, Px(menu, TickHeight), GraphicsUnit.Pixel);
                TextRenderer.DrawText(e.Graphics, TickSymbol, font, tick, TextColor,
                    TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    private const int DwmWindowCornerPreference = 33;
    private const int DwmCornerRound = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
