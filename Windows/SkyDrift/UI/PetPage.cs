// Twin of Sources/CozyApp/UI/PetPage.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

/// What the fox companion is doing, for the Fox page. `CompanionSystem` updates it once a second.
internal sealed class FoxStatus
{
    public static readonly FoxStatus shared = new();
    public string doing { get; private set; } = "";
    public bool asleep { get; private set; }
    /// Fires when either changes.
    public event Action? Changed;

    public void update(string doing, bool asleep)
    {
        var changed = false;
        if (doing != this.doing) { this.doing = doing; changed = true; }
        if (asleep != this.asleep) { this.asleep = asleep; changed = true; }
        if (changed) Changed?.Invoke();
    }
}

/// The main window's Fox page: the companion on or off, what he is up to, things to do with him, and
/// how lively he is. The pictures are his own art.
internal static class PetPage
{
    public static FrameworkElement make(AppSettings settings)
    {
        var status = FoxStatus.shared;
        var live = new Live();
        static void perform(AppAction a) => AppActions.shared.perform(a);

        // Header: his picture, the switch, and what he is doing.
        var headerPicture = new Border { Width = 150, Height = 120, CornerRadius = new CornerRadius(14), Background = UI.quaternary };
        var foxSwitch = new Switch { changed = v => settings.foxCompanion = v, HorizontalAlignment = HorizontalAlignment.Left };
        UI.AutomationName(foxSwitch, "Fox on your desktop");
        var doingText = UI.Text("", UI.title3);
        string? shownSkin = null;
        live.bind(() =>
        {
            foxSwitch.isOn = settings.foxCompanion;
            doingText.Text = settings.foxCompanion ? (status.doing.Length == 0 ? "On his way" : status.doing) : "Off";
            doingText.Foreground = settings.foxCompanion ? UI.textPrimary : UI.textSecondary;
            var skin = settings.foxSkin.picture;
            if (skin == shownSkin) return;
            shownSkin = skin;
            if (UI.Picture(skin) is { } image)
            {
                image.Margin = new Thickness(12);
                headerPicture.Child = image;
            }
            else
            {
                headerPicture.Child = UI.Icon("pawprint", 40, UI.textSecondary);
            }
        });
        var header = UI.HStack(16,
            headerPicture,
            UI.Flex(UI.VStack(6,
                UI.HStack(10, UI.Headline("Fox on your desktop"), foxSwitch),
                doingText,
                UI.Text("He lives on the bottom of the screen, the taskbar and the tops of windows.", UI.callout, brush: UI.textSecondary))));

        // His coat.
        var coatGrid = new Tiles(0, 10, minimum: 104);
        foreach (var skin in FoxSkin.allCases)
        {
            var s = skin;
            FrameworkElement picture = UI.Picture(s.picture, height: 70) ?? (FrameworkElement)UI.Icon("pawprint", 28, UI.textSecondary);
            picture.Height = 70;
            var name = new TextBlock { Text = s.title, FontSize = UI.callout, HorizontalAlignment = HorizontalAlignment.Center };
            var tails = new TextBlock
            {
                Text = s.tails == 1 ? "1 tail" : $"{s.tails} tails",
                FontSize = UI.caption2,
                Foreground = UI.textSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var card = new Border
            {
                Child = UI.VStack(4, picture, name, tails),
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(10),
                Background = UI.cardBackground,
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = true,
            };
            UI.AutomationName(card, $"{s.title}, {(s.tails == 1 ? "one tail" : $"{s.tails} tails")}");
            void choose()
            {
                settings.foxSkin = s;
                if (!settings.foxCompanion) settings.foxCompanion = true;
            }
            card.MouseLeftButtonUp += (_, _) => choose();
            card.KeyDown += (_, e) => { if (e.Key is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space) choose(); };
            live.bind(() =>
            {
                var chosen = settings.foxSkin == s;
                name.FontWeight = chosen ? FontWeights.SemiBold : FontWeights.Normal;
                card.BorderBrush = chosen ? UI.accentBrush : UI.cardStroke;
                card.BorderThickness = new Thickness(chosen ? 2 : 1);
            });
            coatGrid.Children.Add(card);
        }
        var coats = UI.VStack(10,
            UI.VStack(2, UI.Title3("His coat"), UI.Secondary("Each colour has one more tail, up to nine.", UI.callout)),
            coatGrid);

        // Things to do with him.
        FrameworkElement tile(string title, string symbol, string line, string button, AppAction action)
        {
            var go = UI.Button(button, () => perform(action), small: true);
            go.HorizontalAlignment = HorizontalAlignment.Right;
            return UI.Card(UI.VStack(8,
                UI.HStack(4, UI.Flex(UI.Label(title, symbol, UI.headline, FontWeights.SemiBold)), go),
                UI.Caption(line)), radius: 12, padding: 10);
        }
        var wake = tile("Wake him", "sun.max", "He sits up and blinks at you.", "Wake", AppAction.foxWake);
        var nap = tile("Nap", "moon.zzz", "He turns round twice and curls up for a minute or two.", "Nap", AppAction.foxNap);
        live.bind(() =>
        {
            UI.Show(wake, status.asleep);
            UI.Show(nap, !status.asleep);
        });
        var playGrid = new Tiles(0, 12, minimum: 170);
        playGrid.Children.Add(tile("Throw him a snowball", "circle.fill",
                                   "He stalks it, pounces, and bats it about like a cat with a ball.", "Throw", AppAction.foxBall));
        playGrid.Children.Add(tile("Roll in the snow", "arrow.triangle.2.circlepath",
                                   "Over on his back and round, then a good shake.", "Roll", AppAction.foxRoll));
        playGrid.Children.Add(wake);
        playGrid.Children.Add(nap);
        playGrid.Children.Add(tile("Find him", "scope",
                                   "Lost between screens? He comes back to the bottom of the main one.", "Find", AppAction.foxFind));
        var play = UI.VStack(10,
            UI.VStack(2, UI.Title3("Play with him"), UI.Secondary("He does all of these by himself too, now and then.", UI.callout)),
            playGrid);

        // How lively.
        var lively = Segmented.Bound(live, new (string, double)[] { ("Calm", 0.6), ("Normal", 1.0), ("Playful", 1.5) },
                                     () => settings.foxLiveliness, v => settings.foxLiveliness = v);
        lively.MaxWidth = 320;
        lively.HorizontalAlignment = HorizontalAlignment.Left;
        UI.AutomationName(lively, "How lively");
        var liveliness = UI.VStack(8,
            UI.Title3("How lively"),
            lively,
            UI.Caption("Calm sits and naps more; playful is up to something most of the time."));

        static FrameworkElement tip(string symbol, string text)
        {
            var icon = UI.Icon(symbol, UI.callout + 1, UI.textSecondary);
            icon.Width = 22;
            icon.VerticalAlignment = VerticalAlignment.Top;
            var row = UI.HStack(6, icon, UI.Flex(UI.Text(text, UI.callout)));
            return row;
        }
        var pointer = UI.VStack(8,
            UI.Title3("With the pointer"),
            tip("hand.tap", "Click him and he laughs. Click a sleeping fox to wake him."),
            tip("hand.draw", "Move the pointer back and forth over him to stroke him."),
            tip("hand.raised", "Drag him to pick him up by the scruff; let go to drop or throw him."),
            tip("circle.fill", "Snowballs you roll are his to play with too."));
        var year = UI.VStack(8,
            UI.Title3("Through the year"),
            tip("snowflake", "Winter: rolls in fresh snow, noses a snowball along until it is big, dives into drifts."),
            tip("leaf", "Autumn: dives into fallen leaves and carries one up to a window."),
            tip("ladybug", "Spring and summer: chases butterflies, and watches the fireflies at night."),
            tip("moon.zzz", "He naps while you type and wanders about while you're away."));

        var content = UI.VStack(22, header, coats, play, liveliness, pointer, year);
        content.Margin = new Thickness(20);
        var view = UI.Scroll(content);
        Action changed = live.refresh;
        view.IsVisibleChanged += (_, _) =>
        {
            if (view.IsVisible) status.Changed += changed;
            else status.Changed -= changed;
        };
        live.attach(view);
        return view;
    }
}
