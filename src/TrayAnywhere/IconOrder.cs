using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Tray;

namespace TrayAnywhere;

// The order of the grid's icons that the user set by dragging them (To do 14), kept in
// settings.json as a list of keys per section. Only the grid's order: the real tray keeps
// Windows' order. Each read of the tray is sorted by the saved keys before it shows. The
// list also holds the section's dividers (To do 32), each by a key of its own.
internal static class IconOrder
{
    // A divider's key starts with this, then its number in its section. "|" can't be in a
    // file name, so no program's key starts so.
    private const string DividerStart = "|divider|";

    // What tells an icon apart from one read to the next: its program's file name
    // ("steam.exe"), not its full path, which changes when an app updates itself into a
    // new folder (Discord's app-1.0.x). Without a program, its name: that can change with
    // the tooltip, and the icon then counts as new (1 of 16 icons on the owner's PC,
    // measured in To do 14).
    public static string Key(TrayItem item) =>
        item.ExePath != null ? Path.GetFileName(item.ExePath) : item.Name.Trim();

    // A null key (a hand-edited settings.json) is no divider, and matches no icon.
    public static bool IsDivider(string? key) => key != null && key.StartsWith(DividerStart, StringComparison.Ordinal);

    // A key for a new divider in a section with these keys: one more than the highest
    // number there, so each of its dividers has a key of its own.
    public static string NewDivider(IEnumerable<string> keys)
    {
        var numbers = keys.Where(IsDivider).Select(key => int.TryParse(key[DividerStart.Length..], out var n) ? n : 0);
        return DividerStart + (numbers.DefaultIfEmpty(0).Max() + 1);
    }

    // A section as the grid shows it: the icons with a saved key and every saved divider,
    // in the saved order; the other icons after them, in tray order, so a new icon joins
    // the last group. Icons with the same key (one program's two icons) keep their tray
    // order among themselves: OrderBy keeps the order of equal ones.
    public static List<GridEntry> Arrange(List<TrayItem> items, List<string> saved) =>
        items.Select(item => new GridEntry(Key(item), item))
            .Concat(saved.Where(IsDivider).Select(key => new GridEntry(key, null)))
            .OrderBy(entry => PlaceOf(entry.Key, saved))
            .ToList();

    // The keys to save after a change in the grid: the section's icons and dividers in their
    // new order, and the saved keys of icons that aren't there now at their old places, so a
    // program that was closed during the drag gets its place back when it starts again. A
    // saved divider that isn't there was removed: the grid shows every saved divider.
    public static List<string> Merge(List<string> shown, List<string> saved)
    {
        var keys = shown.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        for (var i = 0; i < saved.Count; i++)
        {
            if (!IsDivider(saved[i]) && !keys.Contains(saved[i], StringComparer.OrdinalIgnoreCase))
            {
                keys.Insert(Math.Min(i, keys.Count), saved[i]);
            }
        }
        return keys;
    }

    // A key's place in the saved order; after all of them if it isn't there. Ignores case:
    // Windows writes a program's path in either case ("ONENOTEM.EXE").
    private static int PlaceOf(string key, List<string> saved)
    {
        var place = saved.FindIndex(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
        return place < 0 ? int.MaxValue : place;
    }
}

// One place in a section of the grid: a tray icon, or a divider (Item null). Key: the
// icon's (IconOrder.Key) or the divider's own.
internal sealed record GridEntry(string Key, TrayItem? Item)
{
    public bool IsDivider => Item == null;
}

// What the grid shows: each section's icons and dividers in their order, and what couldn't
// be read (TrayState.Problem).
internal sealed record GridContent(List<GridEntry> Pinned, List<GridEntry> Overflow, string? Problem)
{
    public static readonly GridContent Empty = new([], [], null);
}
