using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using static GuiTest.Checks;
using static GuiTest.Win32;

namespace GuiTest;

// The screenshots (dotnet run --project src/GuiTest -- screenshots): on each secondary
// monitor the right-click menu by its floating button, the settings window, the grid
// with its button as a click on the button shows it (a divider at the top of each
// section), the grid with a search on, and the output devices' menu by the
// grid's arrow, one PNG each per monitor in the
// test's temp folder, for Claude to look at after a change to the look. Like the test, it works the app through messages, not
// the real mouse.
internal static class Screenshots
{
    // A plain grey for what is around the two windows (TakeOne).
    private static readonly Color Outside = Color.FromArgb(128, 128, 128);

    public static void Take(string folder, string settingsPath, List<Screen> monitors)
    {
        // No saved places: each button in its corner above the clock, the grid above it,
        // as on the first start. So every run takes the same pictures. With two or more
        // monitors, the last one's button in Windows' accent color and large, so the
        // pictures show a button in its default look and one in another.
        var looks = new Dictionary<string, Look>();
        if (monitors.Count > 1)
        {
            looks[Program.Key(monitors[^1])] = new Look("Accent", "Large", OnTop: true);
        }
        Program.WriteSettings(settingsPath, new(new(), new(), looks));
        // A divider at the top of each section, so the grid's picture shows one (To do 32).
        // At the top, as the test doesn't know the icons' keys to put one between them.
        Program.WriteSetting(settingsPath, "PinnedOrder", new JsonArray("|divider|1"));
        Program.WriteSetting(settingsPath, "OverflowOrder", new JsonArray("|divider|1"));
        foreach (var monitor in monitors)
        {
            TakeSettings(folder, settingsPath, monitor);
        }
        using var app = new TestedApp(settingsPath);
        foreach (var monitor in monitors)
        {
            var name = Program.Key(monitor);
            var button = WaitFor($"the floating button on {name}", () => app.Buttons().Find(b => Program.IsOn(b, monitor)));
            // A click on another monitor's button moves an open grid there.
            button.Click();
            var grid = Program.WaitForGrid(app, monitor, "a click on it opens the grid");
            WaitUntil("it shows icons", () => TestedApp.Tiles(grid).Count > 0);
            // Windows fades a window in as it opens, and the app paints the tiles a moment
            // after they exist.
            Thread.Sleep(500);
            // The title bar drawn inactive, so every run takes the same picture. The test
            // keeps the front with the user's window, and without this the grid's title bar
            // showed active in some runs and inactive in others (measured). After a real
            // click the user sees it active: a white title and a red X.
            SendMessage(grid.Handle, WmNcActivate, IntPtr.Zero, IntPtr.Zero);
            Thread.Sleep(200);
            TakeOne(Path.Combine(folder, $"grid-{name}.png"), grid, button);
            TakeSearch(folder, name, grid, button);
            if (SoundLevel.Outputs() == null)
            {
                // The arrow is greyed then (code review).
                Skipped($"outputs-{name}.png: Windows has no output device");
                continue;
            }
            // The output devices' over the grid, its first device picked with the Down
            // key, so the highlight shows beside the tick; after the fade-in.
            new AppWindow(WaitFor("the grid's sound output arrow", () => grid.ControlWithId("Outputs"))).Click();
            var menu = new AppWindow(WaitFor("a click on it opens the output devices' menu", () => Program.GridMenu(grid)));
            menu.PressKey(VkDown);
            Thread.Sleep(500);
            TakeOne(Path.Combine(folder, $"outputs-{name}.png"), menu, grid);
            menu.PressEscape();
            WaitUntil("Escape closes it", () => !menu.IsOpen);
        }
    }

    // The grid with a search on (To do 31): the first three letters of its last tile's name
    // typed, the first one to the grid and the rest into the search box, which then has
    // the focus; Escape clears it again.
    private static void TakeSearch(string folder, string name, AppWindow grid, AppWindow button)
    {
        var text = new string(TestedApp.Tiles(grid)[^1].Name.TakeWhile(char.IsLetterOrDigit).Take(3).ToArray());
        if (text == "")
        {
            Skipped($"grid-search-{name}.png: the last tile's name starts with no letter or digit");
            return;
        }
        var box = new AppWindow(WaitFor("the grid's search box", () => grid.ControlWithId("Search")));
        grid.Type(text[..1]);
        Thread.Sleep(200);
        box.Type(text[1..]);
        Thread.Sleep(500);
        SendMessage(grid.Handle, WmNcActivate, IntPtr.Zero, IntPtr.Zero);
        Thread.Sleep(200);
        TakeOne(Path.Combine(folder, $"grid-search-{name}.png"), grid, button);
        grid.PressEscape();
        Thread.Sleep(500);
    }

    // The right-click menu of this monitor's button, and the settings window as the menu's
    // "Settings..." opens it, in a copy of the app of its own: once the window has shown, the app opens no more
    // menus from the test's messages (see Program.SettingsWindow). It isn't always on top,
    // so the picture is taken while it is in front, as it comes after the menu.
    private static void TakeSettings(string folder, string settingsPath, Screen monitor)
    {
        using var app = new TestedApp(settingsPath);
        var name = Program.Key(monitor);
        var button = WaitFor($"the floating button on {name}", () => app.Buttons().Find(b => Program.IsOn(b, monitor)));
        button.RightClick();
        var item = WaitFor("its right-click menu opens, with Settings...", () => app.MenuItem("Settings..."));
        // First a picture of the menu by its button, its first item picked with the Down
        // key, so the highlight shows too; after the fade-in.
        var menu = app.Menus()[0];
        menu.PressKey(VkDown);
        Thread.Sleep(500);
        TakeOne(Path.Combine(folder, $"menu-{name}.png"), menu, button);
        AppWindow.Invoke(item);
        var window = WaitFor("a click on it opens the settings window there", () => app.SettingsWindow() is AppWindow open && Program.IsOn(open, monitor) ? open : null);
        // As for the grid: the fade-in, and the title bar drawn inactive.
        Thread.Sleep(500);
        SendMessage(window.Handle, WmNcActivate, IntPtr.Zero, IntPtr.Zero);
        Thread.Sleep(200);
        TakeOne(Path.Combine(folder, $"settings-{name}.png"), window);
        app.GiveFrontBack();
    }

    // A picture of what the screen shows inside the box around these windows' visible
    // frames, saved at this path.
    private static void TakeOne(string path, params AppWindow[] windows)
    {
        var frames = windows.Select(window => window.VisibleBounds).ToList();
        var box = frames.Aggregate(Rectangle.Union);
        using var picture = new Bitmap(box.Width, box.Height);
        using (var graphics = Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen(box.Location, Point.Empty, box.Size);
            // Grey over the rest of the box (for the grid: the gap to its button, the strip
            // beside the narrower button), so a window behind them doesn't land in the picture.
            using var rest = new Region(new Rectangle(Point.Empty, box.Size));
            foreach (var frame in frames)
            {
                rest.Exclude(Within(box, frame));
            }
            using var grey = new SolidBrush(Outside);
            graphics.FillRegion(grey, rest);
        }
        picture.Save(path, ImageFormat.Png);
        Console.WriteLine($"saved {path}");
    }

    // A rectangle on the screen as a place in the picture of the box.
    private static Rectangle Within(Rectangle box, Rectangle screen) =>
        new(screen.X - box.X, screen.Y - box.Y, screen.Width, screen.Height);
}
