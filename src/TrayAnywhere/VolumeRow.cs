using System;
using System.Drawing;
using System.Windows.Forms;

namespace TrayAnywhere;

// The grid's volume row: a speaker button that mutes and unmutes, a slider, the level as
// a number, as Windows' own volume slider shows it, and an arrow that lists the output
// devices to pick from, as Windows 11's Quick Settings has next to its slider. It works
// Windows' default output device (Volume) and reads it again every 0.5 s, so a change made
// elsewhere (the volume keys, Windows' own slider, another device picked) shows within
// about half a second; a read takes about 2 ms (measured). The grid makes it once and only
// places it at each layout: its refresh makes the tiles again, which would drop a slider
// in mid-drag.
internal sealed class VolumeRow : Panel
{
    // The row's height at 100 % scaling, in pixels; the grid sets its width.
    public const int RowHeight = 32;
    // Between the speaker, the slider and the number, at 100 % scaling.
    private const int Gap = 4;
    // Segoe Fluent Icons' speaker symbols: crossed out (muted), and with 0 to 3 waves by
    // level, as Windows' own volume icon.
    private const string MutedSymbol = "\uE74F";
    private static readonly string[] LevelSymbols = ["\uE992", "\uE993", "\uE994", "\uE995"];
    private const string NoDevice = "No sound device";
    // Segoe Fluent Icons' ">", as next to Windows 11's Quick Settings slider.
    private const string OutputsSymbol = "\uE76C";

    private readonly float scale;
    // The grid's fonts, disposed by the grid: the number's, and the speaker symbol's (the
    // gear's).
    private readonly Font textFont;
    private readonly Font symbolFont;
    private readonly Color textColor;
    private readonly Button speaker;
    private readonly TrackBar slider;
    private readonly Button outputs;
    private readonly ToolTip toolTip = new() { ShowAlways = true };
    // The output devices' menu while it is open, or the last one; made again at each
    // opening, as devices come and go.
    private DarkMenu? outputsMenu;
    // When a click in the app last closed that menu, in Environment.TickCount64's
    // milliseconds.
    private long menuClosedByClick;
    private readonly Timer readTimer = new() { Interval = 500 };
    // Where the number goes, at the right end, and the text drawn: the number, or
    // "No sound device" in place of the slider and the number.
    private Rectangle numberBounds;
    private string shownText = "";
    // What the last read found: an output device, and whether it is muted.
    private bool hasDevice;
    private bool muted;
    // True while the slider is set to a read, so that isn't sent back to Windows as a
    // change: 40.37 % read and shown as 40 would set it to 40 %.
    private bool showingRead;

    public VolumeRow(float scale, Font textFont, Font symbolFont, Color background, Color textColor, Color hoverBorder)
    {
        this.scale = scale;
        this.textFont = textFont;
        this.symbolFont = symbolFont;
        this.textColor = textColor;
        BackColor = background;
        // The number is drawn in OnPaint at every move of the slider: drawn off screen
        // first, so it doesn't flicker (code review).
        DoubleBuffered = true;

        // Its font is set in ApplyFonts, as for the gear (see GridForm.OnLoad).
        speaker = new Button
        {
            ForeColor = textColor,
            // Its AutomationId in UI Automation, by which the GUI test finds it.
            Name = "Speaker",
            // Not reached with Tab, as the gear and the slider.
            TabStop = false,
        };
        IconTile.UseFlatLook(speaker, background, hoverBorder, Math.Max(1, Px(1)));
        speaker.Click += (_, _) =>
        {
            Volume.SetMuted(!muted);
            ShowVolume();
        };

        // A slider without tick marks, in Windows' own look. Once clicked, the arrow keys
        // move it by 1, Page Up and Page Down by 10, as does a click beside the thumb.
        slider = new TrackBar
        {
            Minimum = 0,
            Maximum = 100,
            SmallChange = 1,
            LargeChange = 10,
            TickStyle = TickStyle.None,
            // Its height is the row's, not the one WinForms works out from Windows' sizes.
            AutoSize = false,
            BackColor = background,
            // Not reached with Tab, and so never given the focus by the grid: in a grid
            // without icons it would have it at opening, and after a refresh that drops the
            // focused tile (WinForms moves the focus to the next tab stop), so the arrow keys
            // meant for the icons would change the volume (code review). A click on it gives
            // it the focus.
            TabStop = false,
            Name = "Volume",
            AccessibleName = "Volume",
        };
        // Every change: the user's (the mouse, the keys, the wheel, UI Automation) and a
        // read's. Only the user's goes to Windows.
        slider.ValueChanged += (_, _) =>
        {
            if (!showingRead)
            {
                Volume.SetLevel(slider.Value / 100f);
                // A move unmutes, as the keyboard's volume keys do (code review).
                if (muted)
                {
                    Volume.SetMuted(false);
                    muted = false;
                }
            }
            ShowLevel();
        };

        outputs = new Button
        {
            Text = OutputsSymbol,
            ForeColor = textColor,
            Name = "Outputs",
            AccessibleName = "Sound output",
            TabStop = false,
        };
        IconTile.UseFlatLook(outputs, background, hoverBorder, Math.Max(1, Px(1)));
        outputs.Click += (_, _) => OpenOutputs();
        // The tooltip names the device that plays now, read when the mouse comes onto the
        // arrow, before the tooltip shows: the 0.5 s read doesn't ask for the name.
        toolTip.SetToolTip(outputs, "Sound output");
        outputs.MouseEnter += (_, _) => toolTip.SetToolTip(outputs, $"Sound output: {Volume.DefaultName()}");

        Controls.Add(speaker);
        Controls.Add(slider);
        Controls.Add(outputs);
        ShowVolume();
        // Not while the user holds the slider's thumb: a read would pull it back from under
        // the mouse.
        readTimer.Tick += (_, _) =>
        {
            if (!slider.Capture)
            {
                ShowVolume();
            }
        };
        readTimer.Start();
    }

    // Called by the grid once it is on its monitor, as for the gear: WinForms changes a
    // control's font when the window moves to a monitor with other scaling, though it is
    // in pixels (docs/research/winforms-dpi.md).
    public void ApplyFonts()
    {
        speaker.Font = symbolFont;
        outputs.Font = symbolFont;
    }

    // The output devices as a menu at the arrow, the default one ticked. It opens at the
    // arrow's top-right corner as a right click there would: right of and below it where
    // it fits, else left of or above it; so up and to the left, over the grid, while the
    // grid is at its monitor's bottom right (where it opens by default).
    private void OpenOutputs()
    {
        // A click on the arrow while its menu is open only closes it, as on Windows' own
        // drop-down buttons: WinForms closes the menu as the mouse button goes down, then
        // passes the click on to the arrow, which would open it again (code review).
        if (Environment.TickCount64 - menuClosedByClick < 500)
        {
            return;
        }
        var devices = Volume.Outputs();
        if (devices.Count == 0)
        {
            return;
        }
        outputsMenu?.Dispose();
        outputsMenu = new DarkMenu();
        foreach (var device in devices)
        {
            // Once the menu has closed, as the right-click menu's Settings...: the switch
            // takes a few Core Audio calls (code review).
            outputsMenu.AddChoice(device.Name, device.IsDefault, () => AppMenu.Later(() => Switch(device)));
        }
        outputsMenu.Closed += (_, e) =>
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked)
            {
                menuClosedByClick = Environment.TickCount64;
            }
        };
        AppMenu.Open(outputsMenu, outputs, outputs.PointToScreen(new Point(outputs.Width, 0)));
    }

    // Makes the device Windows' default; the row then shows its level. If Windows didn't
    // switch, a note at the arrow says so for 3 s and the device stays as it was.
    private void Switch(Volume.OutputDevice device)
    {
        if (!OutputSwitch.MakeDefault(device.Id))
        {
            toolTip.Show($"Windows didn't switch to {device.Name}", outputs, 0, outputs.Height, 3000);
        }
        ShowVolume();
    }

    // Reads Windows' volume and shows it.
    private void ShowVolume()
    {
        var read = Volume.Read();
        hasDevice = read != null;
        muted = read?.Muted ?? false;
        if (read is { } volume)
        {
            showingRead = true;
            slider.Value = (int)Math.Round(volume.Level * 100);
            showingRead = false;
        }
        // No device: "No sound device" in place of the slider and the number.
        slider.Visible = hasDevice;
        speaker.Enabled = hasDevice;
        outputs.Enabled = hasDevice;
        ShowLevel();
    }

    // The speaker's symbol, name and tooltip, and the number, after a read or a move of the
    // slider. Each is set only when it changes: the read comes every 0.5 s, and setting a
    // tooltip again restarts it.
    private void ShowLevel()
    {
        var symbol = !hasDevice || muted ? MutedSymbol : LevelSymbols[WavesFor(slider.Value)];
        if (speaker.Text != symbol)
        {
            speaker.Text = symbol;
        }
        var action = muted ? "Unmute" : "Mute";
        if (speaker.AccessibleName != action)
        {
            speaker.AccessibleName = action;
            toolTip.SetToolTip(speaker, action);
        }
        // The number, or "No sound device", is drawn in OnPaint.
        var text = hasDevice ? slider.Value.ToString() : NoDevice;
        if (text != shownText)
        {
            shownText = text;
            Invalidate();
        }
    }

    // The speaker symbol's waves, as Windows' own icon: none at 0, then one, two or three.
    private static int WavesFor(int level) => level == 0 ? 0 : level <= 33 ? 1 : level <= 66 ? 2 : 3;

    // The speaker at the left and the arrow at the right, each as high as the row and as
    // wide; the number left of the arrow, as wide as "100"; the slider between them.
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        var height = Height;
        speaker.Bounds = new Rectangle(0, 0, height, height);
        outputs.Bounds = new Rectangle(Width - height, 0, height, height);
        var numberWidth = TextRenderer.MeasureText("100", textFont).Width;
        numberBounds = new Rectangle(outputs.Left - numberWidth, 0, numberWidth, height);
        var sliderLeft = speaker.Right + Px(Gap);
        slider.Bounds = new Rectangle(sliderLeft, 0, numberBounds.Left - Px(Gap) - sliderLeft, height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (hasDevice)
        {
            TextRenderer.DrawText(e.Graphics, shownText, textFont, numberBounds, textColor, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        else
        {
            var bounds = Rectangle.FromLTRB(slider.Left, 0, outputs.Left, Height);
            TextRenderer.DrawText(e.Graphics, shownText, textFont, bounds, textColor, TextFormatFlags.VerticalCenter);
        }
    }

    // A size at 100 % scaling in this monitor's pixels.
    private int Px(int size) => (int)Math.Round(size * scale);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            readTimer.Dispose();
            toolTip.Dispose();
            outputsMenu?.Dispose();
        }
    }
}
