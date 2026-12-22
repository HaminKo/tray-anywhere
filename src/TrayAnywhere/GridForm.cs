using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Tray;

namespace TrayAnywhere;

// The grid: the app icons in "Pinned" (shown on the taskbar) and "Overflow" (behind the
// arrow), with each icon's tooltip text on hover. It stays on top until its X, Escape,
// the hotkey, its floating button or its settings gear closes it, and can be dragged by
// its title bar within its monitor (owner's choice). Its tiles can be dragged into another
// order within their section, and dividers added there split them into groups; App saves
// that order and sorts each read by it. Typing in it filters the icons (the search box at
// its top). Under the icons, a volume row (VolumeRow). A new grid is made each time it opens, laid out at the
// scale of the monitor it opens on.
internal sealed class GridForm : Form
{
    // Sizes at 100 % scaling, in pixels. The icon is the tray's own size; the tile is the
    // size of a button in Windows' overflow flyout (60 px at 150 %, measured).
    private const int IconSize = 16;
    private const int TileSize = 40;
    // Columns: as many as the longer section needs, within these limits.
    private const int MinColumns = 4;
    private const int MaxColumns = 6;
    private const int TitleHeight = 24;
    // Text height in pixels (9 pt at 100 %).
    private const int TextHeight = 12;
    // Inside the grid's edge, and between the grid and the screen's edge.
    private const int EdgeSpace = 8;
    private const int ScreenGap = 12;
    // Between the grid and the floating button it opens next to.
    private const int ButtonGap = 8;
    // The settings gear: a square as high as a section title, its symbol in this size.
    private const int GearSymbolHeight = 14;
    // The gear symbol in Segoe Fluent Icons, which ships with Windows 11.
    private const string GearSymbol = "";
    // A divider: a strip this high, high enough to grab, with a line across its middle that
    // stops this far from the grid's sides.
    private const int DividerHeight = 12;
    private const int DividerInset = 6;
    // Between the search box and the gear at its right.
    private const int SearchGap = 4;

    // Dark, like the taskbar here: its icon pictures carry its dark background (owner's choice).
    private static readonly Color Background = Color.FromArgb(32, 32, 32);
    private static readonly Color TitleColor = Color.FromArgb(220, 220, 220);
    private static readonly Color ProblemColor = Color.FromArgb(160, 160, 160);
    private static readonly Color HoverBorder = Color.FromArgb(110, 110, 110);
    private static readonly Color DividerColor = Color.FromArgb(80, 80, 80);
    private static readonly Color SearchBackground = Color.FromArgb(45, 45, 45);

    // The scaling of the grid's monitor: 1.5 at 150 %.
    private readonly float scale;
    private readonly Font titleFont;
    private readonly Font textFont;
    private readonly Font gearFont;
    // At the right end of the first line, just under the title bar's X. Windows draws that
    // title bar, so the gear can't go beside the X (To do 19).
    private readonly Button gear;
    // On the first line, left of the gear: while it holds text, only the icons that match
    // show, without dividers, and they can't be dragged (To do 31). Made once, like the gear,
    // so a layout doesn't take the text or the focus away.
    private readonly TextBox search;
    // While a search is on, the grid keeps the height it had without one, so it doesn't
    // jump under the mouse (owner's choice): where its volume row was then.
    private int unfilteredVolumeTop;
    // At the bottom: the speaker, the volume slider and the level. Made once, like the gear,
    // and only placed at each layout, so a refresh can't drop the slider in mid-drag.
    private readonly VolumeRow volume;
    // ShowAlways: also while another window has the focus; the grid stays open then.
    private readonly ToolTip toolTip = new() { ShowAlways = true };
    // The grid's monitor without its taskbar, in physical pixels; the grid stays inside it.
    private readonly Rectangle area;
    // The floating button on the grid's monitor, or null if it has none (by default the main one).
    private readonly FloatingButton? button;
    // Where the user last dragged the grid, or null. Only on a monitor without a button:
    // elsewhere the grid is always next to its button (owner's choice).
    private Point? userPlace;
    // True while the user drags the grid by its title bar.
    private bool beingDragged;
    // The size of the grid without its title bar.
    private Size contentSize;
    // The section titles and the problem line. The grid draws them itself instead of
    // using Labels: WinForms resizes a Label's font when the window's DPI changes, and
    // that happens as the grid opens on the 100 % monitor (logged; see OnLoad).
    private readonly List<Caption> captions = [];
    // The sections shown, Pinned first; an empty one is left out.
    private readonly List<Section> sections = [];
    // The number of tiles in a row, the same in both sections.
    private int columns;
    // The tile or divider the user drags, or null; and its place in its section when the
    // drag began.
    private DragButton? dragged;
    private int draggedFrom;
    // While a divider is dragged: the place it drops into, and the bar that marks that gap.
    private int dividerPlace;
    private Control? gapMark;
    // What the grid shows now.
    private GridContent shown = GridContent.Empty;
    // Where the last right click on the grid's background was, in the grid: "Add divider"
    // adds one to the section there.
    private Point menuClick;

    // content: what to show. monitor: the monitor to open on. place: where the user last
    // dragged the grid on that monitor, or null. button: the floating button there, or
    // null. Without a place the grid opens next to the button, or else in the corner.
    // menu: the right-click menu of its background (AppMenu), disposed with the grid.
    public GridForm(GridContent content, Screen monitor, Point? place, FloatingButton? button, ContextMenuStrip menu)
    {
        Monitor = monitor;
        scale = Dpi.ScaleOf(monitor);
        area = monitor.WorkingArea;
        userPlace = place;
        this.button = button;
        // Sizes in pixels, so the text is the same size on every monitor at its scale.
        titleFont = new Font("Segoe UI Semibold", Px(TextHeight), GraphicsUnit.Pixel);
        textFont = new Font("Segoe UI", Px(TextHeight), GraphicsUnit.Pixel);
        gearFont = new Font("Segoe Fluent Icons", Px(GearSymbolHeight), GraphicsUnit.Pixel);

        Text = "tray-anywhere";
        // Its AutomationId in UI Automation, by which the GUI test finds it.
        Name = "Grid";
        // A small title bar with only an X; dragging it moves the grid.
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        ShowInTaskbar = false;
        TopMost = true;
        // Every size here is already in physical pixels for this monitor: WinForms must
        // not scale them again.
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Background;
        // The grid sees typed letters first, so they reach the search box from any tile
        // (OnKeyPress).
        KeyPreview = true;

        // A right click on the grid's background: the app's menu (AppMenu). Right
        // clicks on tiles don't open it (see IconTile).
        ContextMenuStrip = menu;

        // Its font is set in OnLoad, as WinForms changes a control's font when the
        // window's scaling changes (see OnLoad).
        gear = new Button
        {
            Text = GearSymbol,
            ForeColor = TitleColor,
            // Its AutomationId and its name in UI Automation (screen readers, the GUI test).
            Name = "Gear",
            AccessibleName = "Settings",
            // Not reached with Tab: the grid opens with the focus on its first icon, so
            // Enter right after the hotkey can't open the settings by mistake.
            TabStop = false,
        };
        IconTile.UseFlatLook(gear, Background, HoverBorder, Math.Max(1, Px(1)));
        gear.Click += (_, _) => SettingsClicked?.Invoke();
        Controls.Add(gear);

        // Its font is set in OnLoad, as the gear's.
        search = new TextBox
        {
            // Its AutomationId and its name in UI Automation (screen readers, the GUI test).
            Name = "Search",
            AccessibleName = "Search icons",
            PlaceholderText = "Search",
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = SearchBackground,
            ForeColor = TitleColor,
            // Not reached with Tab, so the grid still opens with the focus on its first icon;
            // typing reaches it anyway.
            TabStop = false,
        };
        search.TextChanged += (_, _) => ShowAnew(shown);
        Controls.Add(search);

        volume = new VolumeRow(scale, textFont, gearFont, Background, TitleColor, HoverBorder)
        {
            // Its AutomationId in UI Automation, by which the GUI test finds it.
            Name = "VolumeRow",
        };
        Controls.Add(volume);

        LayOut(content);
        ClientSize = contentSize;

        // Made in the middle of its monitor; OnLoad moves it to its place there. Not at a
        // corner: a grid dragged into a corner stops exactly there, and OnLoad needs a move.
        StartPosition = FormStartPosition.Manual;
        Location = new Point(area.X + area.Width / 2, area.Y + area.Height / 2);
    }

    // The monitor the grid was opened and laid out for.
    public Screen Monitor { get; }

    // True while the mouse is over the grid, its title bar too. Only the mouse counts
    // (owner's choice, To do 8): a grid left in front, after the hotkey, while the owner
    // is away, would otherwise keep reading every 2 s.
    public bool InUse => Bounds.Contains(Cursor.Position);

    // A click on a tile: its tray icon, the mouse button (Left or Right), and where a menu
    // the click opens belongs (see MenuPoint).
    public event Action<TrayItem, MouseButtons, Point>? IconClicked;

    // The user dragged the grid to this place (its top-left corner). On a monitor with a
    // button, the button has moved along.
    public event Action<Point>? Dragged;

    // The user dragged a tile or a divider to another place, or added or removed a divider:
    // the keys of the section's icons and dividers in their new order (IconOrder).
    public event Action<TrayItemKind, List<string>>? Reordered;

    // A click on the settings gear. App closes the grid and opens the settings window.
    public event Action? SettingsClicked;

    // Where the grid was when the user pressed on its title bar.
    private Point dragStart;

    // Runs once the window exists, just before it shows. WinForms first treats a new
    // window as being at the main monitor's scaling (150 %); on the 100 % monitor, the
    // first move then changes it to 100 % and Windows resizes the title bar (logged).
    // So: move, then set the size, then place it again with that size. That change also
    // shrinks controls' fonts, though they are in pixels (measured for Labels,
    // docs/research/winforms-dpi.md): the gear gets its font after the move.
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Location = Place();
        gear.Font = gearFont;
        search.Font = textFont;
        PlaceSearch();
        volume.ApplyFonts();
        ClientSize = contentSize;
        Location = Place();
    }

    // Shows a newer read of the tray. With the same number of icons in each section, the
    // same dividers between them and the same problem line, the tiles stay and change only
    // where an icon's picture or tooltip did, so a tooltip being read or the hover border
    // doesn't go away at every refresh. Otherwise the grid is laid out again (ShowAnew).
    // Not while the user drags a tile or a divider: a new layout would take it from under
    // the mouse; the next refresh comes within 2 s.
    public void ShowState(GridContent content)
    {
        if (dragged != null)
        {
            return;
        }
        // During a search, what shows can change though the read has the same shape: a
        // changed tooltip can make another icon match.
        var view = Filtered(content);
        var old = Filtered(shown);
        if (!SameShape(content.Pinned, shown.Pinned) || !SameShape(content.Overflow, shown.Overflow)
            || !SameShape(view.Pinned, old.Pinned) || !SameShape(view.Overflow, old.Overflow) || content.Problem != shown.Problem)
        {
            ShowAnew(content);
            return;
        }
        var items = view.Pinned.Concat(view.Overflow).Where(entry => !entry.IsDivider).ToList();
        var tiles = AllTiles();
        for (var i = 0; i < tiles.Count; i++)
        {
            UpdateTile(tiles[i], items[i].Item!);
        }
        shown = content;
    }

    // True when two sections have the same number of places and the same dividers at the
    // same places.
    private static bool SameShape(List<GridEntry> a, List<GridEntry> b) =>
        a.Select(entry => entry.IsDivider ? entry.Key : null).SequenceEqual(b.Select(entry => entry.IsDivider ? entry.Key : null));

    // Lays the grid out again for this content, on the same monitor: in its corner or above
    // its button it grows up and to the left, below its button down and to the left; once
    // dragged it keeps its top-left corner.
    private void ShowAnew(GridContent content)
    {
        LayOut(content);
        ClientSize = contentSize;
        Location = Place();
        // The section titles and the problem line are drawn in OnPaint.
        Invalidate();
    }

    // "Add divider" in the grid's right-click menu: a divider at the end of the section
    // under the click (the first if the click was above both), which the user then drags
    // to its place. It ends a search first: dividers are hidden during one.
    public void AddDivider()
    {
        if (IsDisposed)
        {
            return;
        }
        var kind = (sections.LastOrDefault(s => s.Top - Px(TitleHeight) <= menuClick.Y) ?? sections.FirstOrDefault())?.Kind;
        // Laid out again with every icon; with no match there was no section under the click.
        search.Clear();
        if (sections.Count == 0)
        {
            return;
        }
        var section = sections.FirstOrDefault(s => s.Kind == kind) ?? sections[0];
        var entries = Entries(section);
        entries.Add(new GridEntry(IconOrder.NewDivider(entries.Select(entry => entry.Key)), null));
        Change(section, entries);
    }

    // "Remove divider" in a divider's right-click menu.
    private void RemoveDivider(Section section, Divider divider)
    {
        // The grid may have closed or been laid out anew since the click.
        if (IsDisposed || !sections.Contains(section) || !section.Buttons.Contains(divider))
        {
            return;
        }
        var entries = Entries(section);
        entries.RemoveAll(entry => entry.Key == divider.Key);
        Change(section, entries);
    }

    // Shows a section with these icons and dividers, and sends out its new order to be saved.
    private void Change(Section section, List<GridEntry> entries)
    {
        ShowAnew(WithSection(section.Kind, entries));
        Reordered?.Invoke(section.Kind, entries.Select(entry => entry.Key).ToList());
    }

    // What the grid shows, with this section's icons and dividers in place of its old ones.
    private GridContent WithSection(TrayItemKind kind, List<GridEntry> entries) =>
        kind == TrayItemKind.Pinned ? shown with { Pinned = entries } : shown with { Overflow = entries };

    // A section's icons and dividers in the order they show.
    private static List<GridEntry> Entries(Section section) => section.Buttons
        .Select(button => button is IconTile tile ? new GridEntry(IconOrder.Key(tile.Item), tile.Item) : new GridEntry(((Divider)button).Key, null))
        .ToList();

    // Points a tile to the same icon in a newer read, and redraws it only if its picture
    // or tooltip changed. The tile keeps the newest item, so a click goes to the newest
    // button.
    private void UpdateTile(IconTile tile, TrayItem item)
    {
        // The pictures are PNG bytes: the same bytes, the same picture. No bytes and
        // bytes that aren't a picture both draw the generic icon.
        if (!(tile.Item.Picture ?? []).AsSpan().SequenceEqual(item.Picture ?? []))
        {
            tile.SetPicture(Picture(item, Px(IconSize)));
        }
        var text = TooltipText(item);
        if (text != toolTip.GetToolTip(tile))
        {
            SetText(tile, text);
        }
        tile.Item = item;
    }

    // The tile's tooltip, and the same text as its name in UI Automation, which screen
    // readers read and the GUI test finds tiles by.
    private void SetText(IconTile tile, string text)
    {
        toolTip.SetToolTip(tile, text);
        tile.AccessibleName = text;
    }

    // Where a menu opened by a click on this tile belongs: at the mouse if it is over the
    // grid, else (Enter, the menu key, the GUI test) at the tile's centre.
    private Point MenuPoint(IconTile tile)
    {
        if (InUse)
        {
            return Cursor.Position;
        }
        var bounds = tile.RectangleToScreen(tile.ClientRectangle);
        return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    }

    // Where the user last dragged the grid; or else next to the floating button; or else
    // the bottom-right corner of the monitor's free area, just above its taskbar, where
    // Windows' own flyout opens. Inside the free area always, in case the grid has grown.
    private Point Place()
    {
        var corner = new Point(area.Right - Width - Px(ScreenGap), area.Bottom - Height - Px(ScreenGap));
        return TopWindow.KeepInside(area, userPlace ?? NextToButton() ?? corner, Size);
    }

    // Next to the floating button, where its arrow points: right edges lined up, just
    // above it, or just below it when the button is in the top half of the monitor.
    private Point? NextToButton()
    {
        if (button == null)
        {
            return null;
        }
        var b = button.Bounds;
        var top = button.OpensDown ? b.Bottom + Px(ButtonGap) : b.Top - Px(ButtonGap) - Height;
        return new Point(b.Right - Width, top);
    }

    // Where the button goes while the user drags the grid: the reverse of NextToButton.
    // Right edges lined up, just below the grid; or just above it when below would be in
    // the top half of the monitor, where the button opens the grid downwards.
    private Point ButtonPlace(FloatingButton b)
    {
        var below = new Rectangle(Right - b.Width, Bottom + Px(ButtonGap), b.Width, b.Height);
        var place = FloatingButton.OpensDownAt(below, area)
            ? new Point(below.X, Top - Px(ButtonGap) - b.Height)
            : below.Location;
        return TopWindow.KeepInside(area, place, b.Size);
    }

    // The user is dragging the button: the grid moves along, next to it.
    public void FollowButton() => Location = Place();

    // Windows raises these when the user presses on the title bar and lets go; only a
    // press that moved the grid makes a new place (a click to focus it doesn't).
    protected override void OnResizeBegin(EventArgs e)
    {
        base.OnResizeBegin(e);
        dragStart = Location;
        beingDragged = true;
    }

    // While the user drags the grid, its button moves along (owner's choice: the button
    // and the grid stay together on their monitor).
    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (beingDragged && button != null)
        {
            button.Location = ButtonPlace(button);
        }
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        base.OnResizeEnd(e);
        beingDragged = false;
        if (Location == dragStart)
        {
            return;
        }
        if (button != null)
        {
            // Next to its button again: where the button had no room (at an edge of the
            // monitor), the grid moves a little to make room for it.
            Location = Place();
        }
        else
        {
            userPlace = Location;
        }
        Dragged?.Invoke(Location);
    }

    // Kept on its monitor while dragged: it is laid out for that monitor's scaling only.
    // A right click on its background (also one on the gear, which Windows passes on)
    // opens the menu on this monitor (AppMenu).
    protected override void WndProc(ref Message m)
    {
        if (AppMenu.ClickOf(this, m) is { } click)
        {
            menuClick = PointToClient(click);
        }
        if (!TopWindow.KeepOnMonitor(ref m, area) && !AppMenu.OpenAtClick(this, m))
        {
            base.WndProc(ref m);
        }
    }

    // Makes the tiles and texts for this read, in place of any made before, and works out
    // the grid's size (contentSize). The caller sets the window's size.
    private void LayOut(GridContent content)
    {
        // The tooltips first, so the ToolTip doesn't hold on to disposed tiles. Dispose
        // also takes a tile or divider out of the grid's Controls.
        toolTip.RemoveAll();
        foreach (var button in sections.SelectMany(section => section.Buttons))
        {
            button.Dispose();
        }
        sections.Clear();
        captions.Clear();
        shown = content;
        var view = Filtered(content);

        // The columns from all icons, so a search keeps the grid's width.
        var pinnedCount = content.Pinned.Count(entry => !entry.IsDivider);
        var overflowCount = content.Overflow.Count(entry => !entry.IsDivider);
        columns = Math.Clamp(Math.Max(pinnedCount, overflowCount), MinColumns, MaxColumns);
        var top = Px(EdgeSpace);
        // The first line: the search box, and the gear right-aligned with the tiles. The
        // gear's tooltip again here: RemoveAll above took it too.
        var gearSize = Px(TitleHeight);
        gear.Bounds = new Rectangle(Px(EdgeSpace) + columns * Px(TileSize) - gearSize, top, gearSize, gearSize);
        toolTip.SetToolTip(gear, "Settings");
        search.Bounds = new Rectangle(Px(EdgeSpace), top, gear.Left - Px(SearchGap) - Px(EdgeSpace), search.Height);
        PlaceSearch();
        top += gearSize;
        top = AddSection("Pinned", TrayItemKind.Pinned, view.Pinned, top);
        top = AddSection("Overflow", TrayItemKind.Overflow, view.Overflow, top);
        var noIcons = view.Pinned.All(entry => entry.IsDivider) && view.Overflow.All(entry => entry.IsDivider);
        var problem = content.Problem;
        if (noIcons)
        {
            problem = !Searching ? problem ?? "No tray icons found."
                : problem == null ? "No icons match." : "No icons match. " + problem;
        }
        if (problem != null)
        {
            top = AddProblem(problem, top);
        }
        if (Searching)
        {
            top = Math.Max(top, unfilteredVolumeTop);
        }
        else
        {
            unfilteredVolumeTop = top;
        }
        volume.Bounds = new Rectangle(Px(EdgeSpace), top, columns * Px(TileSize), Px(VolumeRow.RowHeight));
        top = volume.Bottom;
        contentSize = new Size(2 * Px(EdgeSpace) + columns * Px(TileSize), top + Px(EdgeSpace));
    }

    // A section: its title, then its icons in rows, and its dividers. Returns where the
    // next part starts. A section without icons is left out, its dividers too (they stay
    // saved).
    private int AddSection(string title, TrayItemKind kind, List<GridEntry> entries, int top)
    {
        if (entries.All(entry => entry.IsDivider))
        {
            return top;
        }
        var bounds = new Rectangle(Px(EdgeSpace), top, columns * Px(TileSize), Px(TitleHeight));
        captions.Add(new Caption(title, titleFont, TitleColor, bounds, TextFormatFlags.VerticalCenter));
        var section = new Section(kind, top + Px(TitleHeight), []);
        sections.Add(section);

        foreach (var entry in entries)
        {
            DragButton button = entry.Item is { } item ? NewTile(title, item) : NewDivider(section, entry.Key);
            button.DragMoved += () => MoveDragged(section, button);
            button.Dropped += () => Drop(section, button);
            section.Buttons.Add(button);
            Controls.Add(button);
        }
        var slots = Slots(section.Top, section.Buttons);
        for (var i = 0; i < slots.Count; i++)
        {
            section.Buttons[i].Bounds = slots[i];
        }
        section.Bottom = slots[^1].Bottom;
        return section.Bottom;
    }

    private IconTile NewTile(string title, TrayItem item)
    {
        var tile = new IconTile(item, Picture(item, Px(IconSize)), Background, HoverBorder, Math.Max(1, Px(1)))
        {
            // The section ("Pinned" or "Overflow") as the tile's AutomationId in UI
            // Automation, for the GUI test.
            Name = title,
            // Not during a search: where a tile lands among the hidden ones would be unclear.
            CanDrag = !Searching,
        };
        SetText(tile, TooltipText(item));
        // tile.Item, not item: the tile gets the newest item at each refresh.
        tile.Click += (_, _) => IconClicked?.Invoke(tile.Item, MouseButtons.Left, MenuPoint(tile));
        tile.RightClick += () => IconClicked?.Invoke(tile.Item, MouseButtons.Right, MenuPoint(tile));
        return tile;
    }

    private Divider NewDivider(Section section, string key)
    {
        var menu = new DarkMenu();
        var divider = new Divider(key, menu, Background, HoverBorder, DividerColor, Math.Max(1, Px(1)), Px(DividerInset));
        // Once the menu has closed: removing the divider disposes its menu.
        menu.AddItem("Remove divider", () => AppMenu.Later(() => RemoveDivider(section, divider)));
        return divider;
    }

    // The tiles of both sections, in the order they show.
    private List<IconTile> AllTiles() => sections.SelectMany(section => section.Buttons.OfType<IconTile>()).ToList();

    // Where each of these tiles and dividers goes, in this order, in a section whose first
    // row starts at top: tiles in rows, left to right; a divider across the grid under the
    // row before it, and the next tile starts a new row under it.
    private List<Rectangle> Slots(int top, List<DragButton> buttons)
    {
        var tileSize = Px(TileSize);
        var slots = new List<Rectangle>();
        var column = 0;
        foreach (var button in buttons)
        {
            if (button is Divider)
            {
                if (column > 0)
                {
                    column = 0;
                    top += tileSize;
                }
                slots.Add(new Rectangle(Px(EdgeSpace), top, columns * tileSize, Px(DividerHeight)));
                top += Px(DividerHeight);
                continue;
            }
            if (column == columns)
            {
                column = 0;
                top += tileSize;
            }
            slots.Add(new Rectangle(Px(EdgeSpace) + column * tileSize, top, tileSize, tileSize));
            column++;
        }
        return slots;
    }

    // The place in its section for a dragged tile: each place is tried, and the one whose
    // slot is nearest the tile's centre wins, first by row, then by column. So a tile over
    // the empty end of the last row goes last, and a tile dropped outside its section stays
    // in it, as Windows decides what is Pinned and what is Overflow. At most about 30
    // tiles, so trying them all at each mouse move costs nothing.
    private int NearestPlace(Section section, IconTile tile)
    {
        var others = section.Buttons.Where(b => b != tile).ToList();
        var center = Center(tile.Bounds);
        var best = 0;
        var bestDistance = (Rows: int.MaxValue, Columns: int.MaxValue);
        for (var place = 0; place <= others.Count; place++)
        {
            var order = new List<DragButton>(others);
            order.Insert(place, tile);
            var distance = Distance(Center(Slots(section.Top, order)[place]), center);
            if (distance.CompareTo(bestDistance) < 0)
            {
                best = place;
                bestDistance = distance;
            }
        }
        return best;
    }

    // The place for a dragged divider among the others (their places on screen, which hold
    // still during its drag): the gap nearest the mouse, first by row, then by column. A gap
    // is the right edge of what comes before it and the left edge of what comes after it.
    // Returns the place and the gap's bar (GapMark), as high as the tile or divider beside it.
    private (int Place, Rectangle Mark) NearestGap(List<Rectangle> others, Point mouse)
    {
        var best = (Place: 0, Mark: Rectangle.Empty);
        var bestDistance = (Rows: int.MaxValue, Columns: int.MaxValue);
        for (var place = 0; place <= others.Count; place++)
        {
            if (place > 0)
            {
                Consider(others[place - 1], others[place - 1].Right, place);
            }
            if (place < others.Count)
            {
                Consider(others[place], others[place].Left, place);
            }
        }
        return best;

        void Consider(Rectangle beside, int x, int place)
        {
            var distance = Distance(new Point(x, beside.Y + beside.Height / 2), mouse);
            if (distance.CompareTo(bestDistance) < 0)
            {
                var width = Math.Max(2, Px(2));
                best = (place, new Rectangle(x - width / 2, beside.Y, width, beside.Height));
                bestDistance = distance;
            }
        }
    }

    private static (int Rows, int Columns) Distance(Point a, Point b) => (Math.Abs(a.Y - b.Y), Math.Abs(a.X - b.X));

    private static Point Center(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    // A dragged tile moved with the mouse: it takes the place under it, and the section's
    // other tiles and dividers move to make room, as in Windows' overflow flyout. A dragged
    // divider: the others hold still and a bar marks the gap it drops into; they move once
    // it is dropped. Were they to move during its drag, a divider moved down from the middle
    // of a row would pull the icons after it up under the mouse, and land icons too far
    // (code review, To do 32).
    private void MoveDragged(Section section, DragButton button)
    {
        if (dragged == null)
        {
            dragged = button;
            draggedFrom = section.Buttons.IndexOf(button);
            // No tooltip popping up over the tile on the move.
            toolTip.Active = false;
        }
        if (button is Divider)
        {
            var others = section.Buttons.Where(b => b != button).Select(b => b.Bounds).ToList();
            (dividerPlace, var mark) = NearestGap(others, button.Pointer);
            if (gapMark == null)
            {
                gapMark = new Control { BackColor = TitleColor };
                Controls.Add(gapMark);
                gapMark.BringToFront();
            }
            gapMark.Bounds = mark;
            return;
        }
        var place = NearestPlace(section, (IconTile)button);
        section.Buttons.Remove(button);
        section.Buttons.Insert(place, button);
        var slots = Slots(section.Top, section.Buttons);
        for (var i = 0; i < section.Buttons.Count; i++)
        {
            if (section.Buttons[i] != button)
            {
                section.Buttons[i].Bounds = slots[i];
            }
        }
    }

    // The user let go of a dragged tile or divider: it goes into its place, and a new order
    // goes out to be saved. Also called when the grid closes during a drag (Escape): then
    // nothing more happens.
    private void Drop(Section section, DragButton button)
    {
        dragged = null;
        if (Disposing || IsDisposed)
        {
            return;
        }
        toolTip.Active = true;
        if (button is Divider)
        {
            gapMark?.Dispose();
            gapMark = null;
            section.Buttons.Remove(button);
            section.Buttons.Insert(dividerPlace, button);
        }
        var slots = Slots(section.Top, section.Buttons);
        for (var i = 0; i < section.Buttons.Count; i++)
        {
            section.Buttons[i].Bounds = slots[i];
        }
        var place = section.Buttons.IndexOf(button);
        // Tab, the arrow keys and UI Automation (screen readers, the GUI test) go through
        // the tiles in the order of the grid's controls: make it the order they show in.
        var buttons = sections.SelectMany(s => s.Buttons).ToList();
        for (var i = 0; i < buttons.Count; i++)
        {
            buttons[i].TabIndex = i;
            Controls.SetChildIndex(buttons[i], i);
        }
        if (place != draggedFrom)
        {
            // Kept as shown, so the next refresh, sorted by the new order, keeps the tiles.
            var entries = Entries(section);
            shown = WithSection(section.Kind, entries);
            Reordered?.Invoke(section.Kind, entries.Select(entry => entry.Key).ToList());
        }
        // A divider moved, or a tile moved across one, can change the number of rows: then
        // what is below the section and the grid's height must change too, so the whole grid
        // is laid out again. Once the release has run: that disposes this button.
        if (slots[^1].Bottom != section.Bottom)
        {
            AppMenu.Later(() =>
            {
                if (!IsDisposed && dragged == null)
                {
                    ShowAnew(shown);
                }
            });
        }
    }

    // True while the search box holds text.
    private bool Searching => search.Text.Trim() != "";

    // What the grid shows of a read: all of it; or during a search only the icons whose
    // tooltip text or program file name holds the search text, ignoring case, and no
    // dividers. The file name without ".exe": else an "x" or an "e" would match every
    // program (seen in the screenshots).
    private GridContent Filtered(GridContent content)
    {
        if (!Searching)
        {
            return content;
        }
        var text = search.Text.Trim();
        return content with { Pinned = Matching(content.Pinned), Overflow = Matching(content.Overflow) };

        List<GridEntry> Matching(List<GridEntry> entries) => entries
            .Where(entry => entry.Item is { } item
                && (TooltipText(item).Contains(text, StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileNameWithoutExtension(item.ExePath ?? "").Contains(text, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    // The search box in the middle of the first line, as high as its font makes it.
    private void PlaceSearch() => search.Top = gear.Top + (gear.Height - search.Height) / 2;

    // A grey line under the icons saying what couldn't be read, wrapped to the grid's width.
    private int AddProblem(string problem, int top)
    {
        // Wrapped at the grid's width; measured and drawn with the same flags, so the
        // height fits.
        var width = columns * Px(TileSize);
        var height = TextRenderer.MeasureText(problem, textFont, new Size(width, 0), ProblemFlags).Height;
        var bounds = new Rectangle(Px(EdgeSpace), top + Px(EdgeSpace), width, height);
        captions.Add(new Caption(problem, textFont, ProblemColor, bounds, ProblemFlags));
        return bounds.Bottom;
    }

    // A size at 100 % scaling in this monitor's pixels.
    private int Px(int size) => (int)Math.Round(size * scale);

    // The icon at the grid's size, or Windows' generic program icon if there is no
    // picture. The pictures come in sizes from 16 to 64 px (measured); high-quality
    // scaling keeps the big ones clean when made smaller.
    private static Bitmap Picture(TrayItem item, int size)
    {
        var picture = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(picture);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var source = LoadPng(item.Picture) ?? GenericPicture(size);
        graphics.DrawImage(source, 0, 0, size, size);
        return picture;
    }

    // PNG bytes as a picture; null if there are none or they aren't a picture.
    private static Bitmap? LoadPng(byte[]? png)
    {
        if (png == null)
        {
            return null;
        }
        try
        {
            // A Bitmap read from a stream needs that stream for as long as it lives;
            // the copy doesn't.
            using var stream = new MemoryStream(png);
            using var loaded = new Bitmap(stream);
            return new Bitmap(loaded);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static Bitmap GenericPicture(int size)
    {
        using var icon = SystemIcons.GetStockIcon(StockIconId.Application, size);
        return icon.ToBitmap();
    }

    // The tooltip: the icon's name, its lines split on "\r" or "\n" (both occur,
    // measured); for an icon with an empty name, its program's file name.
    private static string TooltipText(TrayItem item)
    {
        var lines = item.Name.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length > 0)
        {
            return string.Join("\n", lines);
        }
        return item.ExePath != null ? Path.GetFileName(item.ExePath) : "(no name)";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        foreach (var caption in captions)
        {
            // NoPrefix: a "&" in an error message is text, not a keyboard shortcut.
            TextRenderer.DrawText(e.Graphics, caption.Text, caption.Font, caption.Bounds, caption.Color, caption.Flags | TextFormatFlags.NoPrefix);
        }
    }

    // Windows can drop the grid's always-on-top flag: opened through the hotkey (which lets
    // the app take the front), the window is created without it, though TopMost is set
    // (traced in To do 3 step B; docs/research/winforms-dpi.md). So the grid sets it again
    // once it shows, after Windows has activated and ordered it; later the app checks it
    // every 0.5 s (App.CheckInFront).
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        TopWindow.KeepOnTop(this);
    }

    // Escape clears the search box, or closes the grid when it is empty. In the search box,
    // Enter clicks the first icon that shows, and Down or Tab moves to it.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (search.Text != "")
            {
                search.Clear();
                search.Focus();
            }
            else
            {
                Close();
            }
            return true;
        }
        if (search.Focused && keyData is Keys.Enter or Keys.Down or Keys.Tab)
        {
            if (AllTiles().FirstOrDefault() is { } first)
            {
                if (keyData == Keys.Enter)
                {
                    first.PerformClick();
                }
                else
                {
                    first.Focus();
                }
            }
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // A letter or digit typed while a tile (or anything but the search box) has the focus
    // goes into the search box, so the user can type without clicking it first. Not during
    // a drag: the search would lay the grid out anew and dispose the dragged tile.
    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (dragged == null && !search.Focused && char.IsLetterOrDigit(e.KeyChar))
        {
            search.Focus();
            search.AppendText(e.KeyChar.ToString());
            e.Handled = true;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DarkTitleBar.Use(Handle);
    }

    protected override void Dispose(bool disposing)
    {
        var menu = ContextMenuStrip;
        base.Dispose(disposing);
        if (disposing)
        {
            menu?.Dispose();
            toolTip.Dispose();
            titleFont.Dispose();
            textFont.Dispose();
            gearFont.Dispose();
        }
    }

    // The problem line wraps at word ends.
    private const TextFormatFlags ProblemFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

    // A text the grid draws itself, in this rectangle, with this font and colour.
    private sealed record Caption(string Text, Font Font, Color Color, Rectangle Bounds, TextFormatFlags Flags);

    // Pinned or Overflow: where its first row of tiles starts, and its tiles and dividers
    // in the order they show. Bottom: where it ended when the grid was laid out.
    private sealed record Section(TrayItemKind Kind, int Top, List<DragButton> Buttons)
    {
        public int Bottom { get; set; }
    }
}
