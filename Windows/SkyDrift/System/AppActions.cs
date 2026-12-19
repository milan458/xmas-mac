namespace SkyDrift;

/// One-off things the panel asks for, as opposed to settings that stay on. Twin of AppActions.swift.
internal enum AppAction
{
    snowball,
    snowman,
    clearSnowballs,
    plough,
    bury,
    frost,
    clearSnow,
    /// Settings > Holidays: see the New Year fireworks, the Christmas Day Santa or the wake puff now.
    previewNewYear,
    previewChristmas,
    previewNotchPuff,
    /// Winter toys: the plough follows the pointer; the gingerbread man runs along the drift; two
    /// snowmen have a snowball fight.
    drivePlough,
    gingerbread,
    snowballFight,
    /// Settings > Toys: the icicles that grow while you are away, now.
    previewIcicles,
    /// Santa comes down a rope from the top of the screen with a present.
    callSanta,
    /// The fox comes for a snowman's scarf now.
    sendFox,
    /// The Fox page: throw the companion a snowball, have him roll over, nap, wake, or come back.
    foxBall,
    foxRoll,
    foxNap,
    foxWake,
    foxFind,
    /// The tree's visitors: the yeti and the raccoon.
    yeti,
    treeThief,
    /// Ornaments: open or close the decorations toolbar, hang one of each on the tree, or put them away.
    decorations,
    decorateTree,
    clearOrnaments,
    /// Snowmen: take everything off them, or dress them all as Settings > Toys picks.
    undressSnowmen,
    dressSnowmen,
}

/// The panel calls `perform`; the overlay manager handles it and reports which actions are still going
/// (the plough driving, the screen buried or frosted), so their buttons stay lit.
internal sealed class AppActions
{
    public static readonly AppActions shared = new();
    public Action<AppAction>? handler;
    /// Fires when `running` changes.
    public event Action? RunningChanged;

    HashSet<AppAction> runningSet = new();
    public IReadOnlySet<AppAction> running
    {
        get => runningSet;
        set
        {
            if (runningSet.SetEquals(value)) return;
            runningSet = new HashSet<AppAction>(value);
            RunningChanged?.Invoke();
        }
    }

    public void perform(AppAction action) => handler?.Invoke(action);
}
