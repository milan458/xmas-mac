// Twin of Sources/CozyKit/DockLayout.swift
namespace CozyKit;

/// An estimate of how wide a bottom Dock is, from what is in it, for Macs where the window list
/// does not give the Dock's size. On current macOS the Dock's window covers the whole screen, and
/// the only other way to measure it is the Accessibility permission, which SkyDrift never asks
/// for. The Dock's height comes from the screen's visible frame (exact); its width is worked out
/// here from its own settings (icon size, pinned apps, stacks) and the apps that are open.
///
/// Layout of a bottom Dock, left to right: Finder, the pinned apps (and spacers), then open apps
/// that are not pinned. With "Show suggested and recent apps" on, those open apps and up to three
/// recent ones sit after a divider instead. Then a divider, the stacks (Downloads and other folders)
/// and the Trash. Every icon takes one slot a little wider than the icon size; the plate reaches a
/// little past the first and last slot. Minimised windows also get slots, after the stacks (unless
/// they go into their app's icon): `MinimisedWindows` counts them.
public static class DockLayout
{
    /// A class with `copy()` rather than a struct: it holds lists, and Swift copies it to change one.
    public sealed class Contents : IEquatable<Contents>
    {
        /// Bundle ids of the pinned apps in order, nil for a pinned item that is not an app.
        public List<string?> pinned;
        /// Spacer tiles among the pinned apps: a full one counts 1, a small one 0.5.
        public double spacers;
        /// Pinned stacks and folders on the right (Downloads and so on), not counting the Trash.
        public int stacks;
        /// Bundle ids of open apps that show in the Dock (regular apps), in any order.
        public List<string> running;
        /// Bundle ids of recent apps, most recent first.
        public List<string> recent;
        public bool showRecents;
        public int recentCount;
        /// Minimised windows with their own tile (zero when they go into their app's icon).
        public int minimised;

        // Swift puts `spacers` before `stacks`; C# needs defaults last, so call it with names.
        public Contents(IEnumerable<string?> pinned, int stacks, IEnumerable<string> running, double spacers = 0,
                        IEnumerable<string>? recent = null, bool showRecents = true, int recentCount = 3,
                        int minimised = 0)
        {
            this.minimised = minimised;
            this.pinned = pinned.ToList();
            this.spacers = spacers;
            this.stacks = stacks;
            this.running = running.ToList();
            this.recent = recent?.ToList() ?? [];
            this.showRecents = showRecents;
            this.recentCount = recentCount;
        }

        /// Swift's `var copy = contents`.
        public Contents copy() => new(pinned, stacks, running, spacers, recent, showRecents, recentCount, minimised);

        public bool Equals(Contents? o) =>
            o is not null && pinned.SequenceEqual(o.pinned) && spacers == o.spacers && stacks == o.stacks
            && running.SequenceEqual(o.running) && recent.SequenceEqual(o.recent) && showRecents == o.showRecents
            && recentCount == o.recentCount && minimised == o.minimised;

        public override bool Equals(object? o) => Equals(o as Contents);
        public override int GetHashCode() => HashCode.Combine(pinned.Count, spacers, stacks, running.Count, showRecents);
    }

    public const string finder = "com.apple.finder";

    // Measured on macOS 27 (owner's Mac, 15 Dec 2026): icon size 55, icons 59 points apart, a Dock
    // 81 points tall, plate 922 points wide with 15 icons and one divider.

    /// Distance between neighbouring icons, as a multiple of the icon size.
    public const double pitch = 1.075;
    /// Gap a divider adds, in icon slots.
    public const double dividerWidth = 0.45;
    /// How far the plate reaches past the outer edge of the first and last slot, in slots.
    public const double endPadding = 0.08;
    /// Points either side of an estimated Dock where the drift is not drawn, in case the estimate is a
    /// little narrow. The drift runs on behind the Dock (it keeps filling there, out of sight), so it
    /// meets the Dock's sides and stays put when the Dock grows or shrinks; a wide clear margin here
    /// read as an invisible wall that moved with the Dock (owner, 15 Dec 2026).
    public const double groundMargin = 4.0;
    /// The Dock's height over its icon size, used when the icon size setting is missing.
    public const double heightPerTile = 1.47;

    /// Icons in each part of the Dock. The right-hand part holds the stacks, minimised windows and Trash.
    public static (double apps, int recents, int stacks) slots(Contents c)
    {
        var pinnedIDs = c.pinned.Where(p => p is not null).Select(p => p!).Append(finder).ToHashSet();
        var unpinned = new List<string>();
        foreach (var id in c.running)
            if (!pinnedIDs.Contains(id) && !unpinned.Contains(id)) unpinned.Add(id);
        var apps = 1 + (double)c.pinned.Count + c.spacers;
        var recents = 0;
        if (c.showRecents)
        {
            // Open apps that are not pinned, plus recent ones up to the recent count.
            var shown = new List<string>(unpinned);
            var added = 0;
            foreach (var id in c.recent)
            {
                if (!(added < c.recentCount && !pinnedIDs.Contains(id))) continue;
                added += 1;
                if (!shown.Contains(id)) shown.Add(id);
            }
            recents = shown.Count;
        }
        else
        {
            apps += unpinned.Count;
        }
        return (apps, recents, c.stacks + 1 + c.minimised);
    }

    /// The plate's width in points for icons of `tileSize` points.
    public static double width(double tileSize, Contents contents)
    {
        var s = slots(contents);
        var dividers = 1 + (s.recents > 0 ? 1 : 0);
        var icons = s.apps + s.recents + s.stacks;
        return tileSize * pitch * (icons + dividers * dividerWidth + 2 * endPadding);
    }

    /// The icon size of a Dock `height` points tall, for when the setting is missing.
    public static double tileSize(double dockHeight) => Math.Min(128, Math.Max(16, dockHeight / heightPerTile));

    /// The Dock's top edge on a screen whose frame starts at `screenMinX` and is `screenWidth`
    /// wide: centred, and never wider than the screen (the Dock shrinks its icons to fit).
    public static (double minX, double width) edge(double screenMinX, double screenWidth, double tileSize,
                                                   Contents contents)
    {
        var w = Math.Min(screenWidth - 8, width(tileSize, contents));
        return (screenMinX + (screenWidth - w) / 2, w);
    }
}
