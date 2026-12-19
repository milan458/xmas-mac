using CozyKit;

namespace SkyDrift;

/// The Mac's Intents.swift holds Shortcuts and Siri actions (snow on or off, weather, snowfall, toys,
/// the focus timer, weather presets) and a Focus filter, all through Apple's App Intents. Windows has no
/// system-wide equivalent an app can add actions to, and its Focus (Do not disturb) tells other apps
/// nothing. Each action is already a skydrift:// link (RemoteControl.cs), which a desktop shortcut, the
/// Run box, PowerToys, AutoHotkey, Stream Deck, Task Scheduler or a script can open. This lists them, with
/// the Mac's titles, for a "Copy link" list in Settings.
internal static class Intents
{
    public readonly record struct Action(string title, RemoteCommand command)
    {
        /// The link to give another program.
        public string link => command.url.OriginalString;
    }

    public static IReadOnlyList<Action> all
    {
        get
        {
            var list = new List<Action>
            {
                new("Turn snow on", RemoteCommand.snow(true)),
                new("Turn snow off", RemoteCommand.snow(false)),
                new("Snow on or off", RemoteCommand.snow(null)),
                new("Weather: snow", RemoteCommand.weather("snow")),
                new("Weather: rain", RemoteCommand.weather("rain")),
                new("Weather: live forecast", RemoteCommand.weather("live")),
                new("Weather: seasons", RemoteCommand.weather("seasons")),
            };
            foreach (var (name, value) in RemoteCommand.intensities)
                list.Add(new($"Snowfall: {char.ToUpperInvariant(name[0])}{name[1..]}", RemoteCommand.intensity(value)));
            list.AddRange(
            [
                new("Call Santa", RemoteCommand.toy(RemoteCommand.Toy.santa)),
                new("Run the plough", RemoteCommand.toy(RemoteCommand.Toy.plough)),
                new("Bury the screen", RemoteCommand.toy(RemoteCommand.Toy.bury)),
                new("Dig out", RemoteCommand.toy(RemoteCommand.Toy.digout)),
                new("Send the fox", RemoteCommand.toy(RemoteCommand.Toy.fox)),
                new("Build a snowman", RemoteCommand.toy(RemoteCommand.Toy.snowman)),
                new("Send the gingerbread man", RemoteCommand.toy(RemoteCommand.Toy.gingerbread)),
                new("Snowball fight", RemoteCommand.toy(RemoteCommand.Toy.fight)),
                new("Frost the screen", RemoteCommand.toy(RemoteCommand.Toy.frost)),
                new("Clear the settled snow", RemoteCommand.toy(RemoteCommand.Toy.clear)),
                new("Start the focus timer", RemoteCommand.focus(true)),
                new("Stop the focus timer", RemoteCommand.focus(false)),
            ]);
            foreach (var preset in WeatherPreset.all)
                list.Add(new($"Weather preset: {preset.title}", RemoteCommand.preset(preset.id)));
            return list;
        }
    }
}
