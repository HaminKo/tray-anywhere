using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Tray;

// Finds the program behind each app icon, and Windows' stored picture of it, by matching
// the icons to Windows' list of tray icons (IconSettings). Nothing links an icon to its
// entry exactly (measured: docs/research/uia-tray.md "Spike step C"), so this is a guess:
// 1. Candidates: entries whose program runs now and that sit where the icon is (on the
//    taskbar or in the overflow), in Windows' order, which is the tray's order. A program
//    that runs as SYSTEM counts by its file name (ProcessesOf).
// 2. An icon whose name points to a candidate takes the first such candidate after the
//    previous match. Else, if its name points to one before that, it takes the nearest
//    such one: two copies of a program (two VLC windows) share one entry, which the
//    first copy's icon took already (measured, docs/research/uia-tray.md "2026-12-05").
// 3. Icons without such a name, between two matches, take the candidates between those
//    two in order; extra icons stay without a program. Extra candidates there are programs
//    that run without an icon (VLC, measured), and one before an icon would push it onto
//    the wrong program; so then only the candidates Explorer says are shown take part
//    (ShownIcons), and if that doesn't leave one per icon, the icons get no program.
public static class IconOwners
{
    // A candidate entry, with what its icon's name may contain, and the processes that run
    // its program.
    private sealed record Candidate(IconSetting Setting, string FileName, string Description, List<int> ProcessIds);

    // Returns the items with ExePath, OwnerFoundBy and Picture filled in where an owner was
    // found; a Picture the item already has (drawn from the taskbar) is kept. Windows'
    // own buttons (kind System) are left as they are.
    // Throws InvalidOperationException if Windows' list of tray icons can't be read.
    public static List<TrayItem> Find(List<TrayItem> items)
    {
        var settings = IconSettings.ReadAll();
        var running = RunningPrograms();
        // Lists every window only when step 3 needs to ask Explorer.
        var shown = new Lazy<ShownIcons>(() => new ShownIcons());
        var result = new List<TrayItem>(items);
        foreach (var kind in new[] { TrayItemKind.Pinned, TrayItemKind.Overflow })
        {
            var onTaskbar = kind == TrayItemKind.Pinned;
            var candidates = settings
                .Where(s => s.IsPromoted == onTaskbar)
                .Select(s => (Setting: s, ProcessIds: ProcessesOf(s, running)))
                .Where(c => c.ProcessIds != null)
                .Select(c => new Candidate(
                    c.Setting, Path.GetFileNameWithoutExtension(c.Setting.ExePath), Description(c.Setting.ExePath), c.ProcessIds!))
                .ToList();
            var icons = Enumerable.Range(0, result.Count).Where(i => result[i].Kind == kind).ToList();
            MatchInOrder(result, icons, candidates, shown);
        }
        return result;
    }

    // Steps 2 and 3 above, for one part of the tray. icons: positions in items, in tray order.
    private static void MatchInOrder(List<TrayItem> items, List<int> icons, List<Candidate> candidates, Lazy<ShownIcons> shown)
    {
        var next = 0;                    // the first candidate after the previous match
        var waiting = new List<int>();   // icons without a matching name since then
        foreach (var i in icons)
        {
            var named = candidates.FindIndex(next, c => NamePointsTo(items[i].Name, c));
            if (named < 0)
            {
                // A second copy's icon: it takes the entry by name, and doesn't wait, where it
                // would push the icons after it onto the wrong programs. It has no entry of its
                // own, so it says nothing about Windows' order: next and waiting stay as they are.
                var earlier = candidates.GetRange(0, next).FindLastIndex(c => NamePointsTo(items[i].Name, c));
                if (earlier >= 0)
                {
                    items[i] = WithOwner(items[i], candidates[earlier], OwnerFoundBy.Name);
                }
                else
                {
                    waiting.Add(i);
                }
                continue;
            }
            PairInOrder(items, waiting, candidates.GetRange(next, named - next), shown);
            waiting.Clear();
            items[i] = WithOwner(items[i], candidates[named], OwnerFoundBy.Name);
            next = named + 1;
        }
        PairInOrder(items, waiting, candidates.GetRange(next, candidates.Count - next), shown);
    }

    // The first waiting icon gets the first candidate, and so on, as far as both go.
    // With more candidates than icons, only the ones Explorer shows count, and they must
    // come out one per icon; else a wrong picture would be likely, and none is better.
    // Only here: asking Explorer for every candidate would also drop icons it can't find by
    // their stored number (Task Manager's), which their names match fine.
    private static void PairInOrder(List<TrayItem> items, List<int> waiting, List<Candidate> candidates, Lazy<ShownIcons> shown)
    {
        if (waiting.Count > 0 && candidates.Count > waiting.Count)
        {
            candidates = candidates.Where(c => shown.Value.IsShown(c.Setting, c.ProcessIds)).ToList();
            if (candidates.Count != waiting.Count)
            {
                return;
            }
        }
        for (var k = 0; k < waiting.Count && k < candidates.Count; k++)
        {
            items[waiting[k]] = WithOwner(items[waiting[k]], candidates[k], OwnerFoundBy.Order);
        }
    }

    // The picture: the one drawn from the taskbar, else Windows' stored one, else (none, or
    // nothing visible in it: Little Big Mouse's is fully see-through, measured) the icon of
    // the program's exe, which is closer to the real icon than the grid's generic picture.
    private static TrayItem WithOwner(TrayItem item, Candidate owner, OwnerFoundBy foundBy)
    {
        item = item with { ExePath = owner.Setting.ExePath, OwnerFoundBy = foundBy };
        if (item.Picture != null)
        {
            return item;
        }
        if (HasVisiblePixel(owner.Setting.Snapshot))
        {
            return item with { Picture = owner.Setting.Snapshot };
        }
        var exeIcon = ExeIcon(owner.Setting.ExePath);
        return item with { Picture = exeIcon, PictureFromExe = exeIcon != null };
    }

    // Whether the PNG has a pixel that isn't fully see-through. False if there is none or
    // the bytes aren't a picture. Stops at the first such pixel, so a normal picture costs
    // almost nothing.
    private static bool HasVisiblePixel(byte[]? png)
    {
        if (png == null)
        {
            return false;
        }
        try
        {
            using var stream = new MemoryStream(png);
            using var picture = new Bitmap(stream);
            for (var y = 0; y < picture.Height; y++)
            {
                for (var x = 0; x < picture.Width; x++)
                {
                    if (picture.GetPixel(x, y).A > 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
        catch (Exception e) when (e is ArgumentException or OutOfMemoryException or ExternalException)
        {
            // Not a picture: GDI+ reports broken image bytes with any of these.
            return false;
        }
    }

    // The exe's own icon as PNG bytes, or null if the exe is gone or has no readable icon.
    private static byte[]? ExeIcon(string exePath)
    {
        if (!File.Exists(exePath))
        {
            return null;
        }
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(exePath);
            if (icon == null)
            {
                return null;
            }
            using var bitmap = icon.ToBitmap();
            using var png = new MemoryStream();
            bitmap.Save(png, ImageFormat.Png);
            return png.ToArray();
        }
        catch (Exception e) when (e is ArgumentException or IOException or ExternalException)
        {
            // Removed meanwhile, or not a file Windows reads icons from, or GDI+ failed.
            return null;
        }
    }

    // Whether an icon's name points to this candidate: the name starts with the entry's first
    // tooltip ("New quick note"), or holds the program's file name ("Steam") or its
    // description ("Google Drive" for GoogleDriveFS.exe). Ignores case.
    private static bool NamePointsTo(string name, Candidate candidate)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            return false;
        }
        var firstTooltip = candidate.Setting.InitialTooltip.Trim();
        return (firstTooltip.Length > 0 && name.StartsWith(firstTooltip, StringComparison.OrdinalIgnoreCase))
            || (candidate.FileName.Length > 0 && name.Contains(candidate.FileName, StringComparison.OrdinalIgnoreCase))
            || (candidate.Description.Length > 0 && name.Contains(candidate.Description, StringComparison.OrdinalIgnoreCase));
    }

    // The exe's description from its version info ("Google Drive"), or "" if there is none.
    // A running program's exe can be gone: an update may replace it while it runs.
    private static string Description(string exePath) =>
        File.Exists(exePath) ? FileVersionInfo.GetVersionInfo(exePath).FileDescription ?? "" : "";

    // The programs that run now, each with its processes' IDs. ByPath: by full path.
    // ByNameOnly: by file name without ".exe", for processes whose path can't be read.
    private sealed record RunningProcesses(Dictionary<string, List<int>> ByPath, Dictionary<string, List<int>> ByNameOnly);

    // The processes that run an entry's program, or null if none does. A process whose path
    // can't be read counts by its file name, but only while the entry's exe exists: a driver
    // update leaves NVIDIA's entries for the old driver folder behind (measured), and such an
    // entry, counted as running, would take part in the order matching.
    private static List<int>? ProcessesOf(IconSetting setting, RunningProcesses running)
    {
        if (running.ByPath.TryGetValue(setting.ExePath, out var processIds))
        {
            return processIds;
        }
        var name = Path.GetFileNameWithoutExtension(setting.ExePath);
        if (running.ByNameOnly.TryGetValue(name, out processIds) && File.Exists(setting.ExePath))
        {
            return processIds;
        }
        return null;
    }

    // Asks each process for its path with limited rights, which Windows also grants for
    // programs that run as administrator (Task Manager often does); .NET's
    // Process.MainModule needs more rights and fails there. A program that runs as SYSTEM
    // refuses even that (NVIDIA's NVDisplay.Container.exe, which has tray icons, measured),
    // but its name comes with the process list, without asking it. Only processes in this
    // session count by name: another signed-in user's programs aren't ours (NVIDIA runs one
    // copy in this session, measured).
    private static RunningProcesses RunningPrograms()
    {
        using var self = Process.GetCurrentProcess();
        var thisSession = self.SessionId;
        var running = new RunningProcesses(
            new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase));
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                var exePath = ExePathOf(process.Id);
                if (exePath != null)
                {
                    Add(running.ByPath, exePath, process.Id);
                }
                else if (process.SessionId == thisSession)
                {
                    Add(running.ByNameOnly, process.ProcessName, process.Id);
                }
            }
        }
        return running;
    }

    // The process's full exe path, or null if Windows refuses it.
    private static string? ExePathOf(int processId)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }
        var path = new StringBuilder(1024);
        var length = path.Capacity;
        var exePath = QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : null;
        CloseHandle(handle);
        return exePath;
    }

    private static void Add(Dictionary<string, List<int>> programs, string key, int processId)
    {
        if (!programs.TryGetValue(key, out var processIds))
        {
            processIds = [];
            programs[key] = processIds;
        }
        processIds.Add(processId);
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll")]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int length);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
