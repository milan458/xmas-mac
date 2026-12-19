// Twin of Sources/CozyApp/UI/LicenceViews.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CozyKit;

namespace SkyDrift;

/// The licence window and the panel when the snow can't run: the trial is over, or a key needs a
/// check. Also Settings > Licence during the trial and without a key.
internal sealed class LicenceEntryView
{
    readonly LicenceManager licence = LicenceManager.shared;
    readonly bool compact;
    readonly Live live = new();
    public readonly FrameworkElement view;
    TextBox keyField = null!;

    public static readonly Uri giftURL = new("https://skydriftmac.app/gift");
    public const string supportEmail = "business@inertiaprojects.info";

    /// Stored on the order, so sales started from the app can be counted (docs/CONTENT.md): "app-trial"
    /// from the window after the trial, "app" anywhere else in the app.
    string checkoutRef => licence.state is LicenceManager.State.Unlicensed && licence.trialStarted ? "app-trial" : "app";

    string key => keyField.Text;

    public LicenceEntryView(bool compact = false)
    {
        this.compact = compact;

        var titleText = UI.Text("", compact ? UI.headline : UI.title2, FontWeights.SemiBold);
        var subtitleText = UI.Text("", UI.callout, brush: UI.textSecondary);
        var header = UI.HStack(10,
            UI.Icon("snowflake", compact ? 22 : 30, UI.accentBrush),
            UI.Flex(UI.VStack(2, titleText, subtitleText)));

        // A key that hasn't been checked for too long.
        var checkSpinner = UI.Spinner();
        var check = UI.AccentButton("Check Now", () =>
        {
            if (licence.state is LicenceManager.State.NeedsCheck n) licence.check(n.record);
        });
        check.IsDefault = true;
        var checkRow = UI.HStack(8, check, checkSpinner);

        // Buy, or enter a key.
        var buy = UI.AccentButton($"Buy · {LicencePlan.personal.price}", () => this.buy(LicencePlan.personal));
        var family = UI.Button($"Family Pack · {LicencePlan.family.price}", () => this.buy(LicencePlan.family));
        foreach (var b in new[] { buy, family })
        {
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            if (!compact) b.Padding = new Thickness(16, 9, 16, 10);
        }
        var have = UI.Caption(compact ? "Have a key?" : "Already bought it? Enter your key");
        have.Margin = new Thickness(0, 2, 0, 0);
        var field = UI.TextField("1a2b3c4d-…", out keyField, mono: true);
        UI.AutomationName(keyField, "Licence key");
        var activateButton = UI.Button("Activate", activate);
        var activateSpinner = UI.Spinner();
        keyField.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; activate(); }
        };
        var entry = UI.VStack(compact ? 10 : 14,
            UI.HStack(8, UI.Flex(buy), UI.Flex(family)),
            have,
            UI.HStack(8, UI.Flex(field), activateButton, activateSpinner));

        var error = UI.Text("", UI.caption, brush: UI.red);
        var small = UI.Caption($"Personal covers 2 computers; the Family Pack up to 6. One payment, no subscription. Lost your key? Write to {supportEmail}.");
        var gift = UI.Link("Gift it to a friend", () => MenuPanel.OpenURL(giftURL), "gift");
        gift.HorizontalAlignment = HorizontalAlignment.Left;

        void UpdateButtons()
        {
            activateButton.IsEnabled = !licence.busy && key.Trim().Length > 0;
            keyField.IsEnabled = !licence.busy;
        }
        keyField.TextChanged += (_, _) => UpdateButtons();

        live.bind(() =>
        {
            titleText.Text = title;
            subtitleText.Text = subtitle;
            var needsCheck = licence.state is LicenceManager.State.NeedsCheck;
            UI.Show(checkRow, needsCheck);
            UI.Show(entry, !needsCheck);
            check.IsEnabled = !licence.busy;
            UI.Show(checkSpinner, licence.busy);
            UI.Show(activateSpinner, licence.busy);
            UpdateButtons();
            error.Text = licence.error ?? "";
            UI.Show(error, licence.error is not null);
        });

        var stack = UI.VStack(compact ? 10 : 14, header, checkRow, entry, error, small, gift);
        // A key copied from Dodo's purchase page or the email is filled in for you.
        stack.IsVisibleChanged += (_, _) =>
        {
            if (!stack.IsVisible || key.Length > 0) return;
            try
            {
                if (Clipboard.ContainsText() && Clipboard.GetText() is { } copied && LicencePolicy.looksLikeKey(copied))
                    keyField.Text = LicencePolicy.normalise(copied);
            }
            catch (Exception) { }
        };
        view = stack;
        live.attach(view);
    }

    string title => licence.state switch
    {
        LicenceManager.State.NeedsCheck => "Check your licence",
        LicenceManager.State.Trial t => $"Free trial: {Trial.remainingText((t.endsAt - DateTime.UtcNow).TotalSeconds)}",
        _ => licence.trialStarted ? "Your 3 days are up" : compact ? "Enter your licence key" : "Welcome to SkyDrift",
    };

    string subtitle => licence.state switch
    {
        LicenceManager.State.NeedsCheck =>
            "SkyDrift hasn't been able to check your licence for 30 days. Connect to the internet and check now.",
        LicenceManager.State.Trial => "Everything is unlocked until then. Buy SkyDrift to keep it.",
        _ => licence.trialStarted
            ? "Thanks for trying SkyDrift. Buy it to bring the snow back; your settings are kept."
            : "Paste the licence key from your purchase, and the snow starts.",
    };

    void buy(LicencePlan plan) => MenuPanel.OpenURL(licence.mode.checkoutURL(plan, checkoutRef));

    void activate()
    {
        if (licence.busy || key.Trim().Length == 0) return;
        licence.activate(key);
    }
}

/// The quiet trial line at the top of the tray panel: "Free trial: 2 days left · Buy for $9.99".
internal sealed class TrialLine
{
    readonly LicenceManager licence = LicenceManager.shared;
    readonly Live live = new();
    public readonly FrameworkElement view;

    public TrialLine()
    {
        var text = UI.Text("", UI.caption, brush: UI.textSecondary, wrap: false);
        var buy = UI.Link($"Buy for {LicencePlan.personal.price}",
                          () => MenuPanel.OpenURL(licence.mode.checkoutURL(LicencePlan.personal, "app")));
        view = UI.HStack(4, text, UI.Text("·", UI.caption, brush: UI.textTertiary), buy, UI.Spacer());
        live.bind(() =>
        {
            if (licence.state is LicenceManager.State.Trial t)
                text.Text = $"Free trial: {Trial.remainingText((t.endsAt - DateTime.UtcNow).TotalSeconds)}";
        });
        live.attach(view, seconds: 60);
    }
}

/// Settings > Licence.
internal static class LicenceSettings
{
    public static FrameworkElement make()
    {
        var licence = LicenceManager.shared;
        var live = new Live();
        var holder = new ContentControl { Focusable = false };
        string? shown = null;
        FrameworkElement? entry = null;
        live.bind(() =>
        {
            var record = licence.record;
            var signature = record is { } r
                ? $"{r.key}|{r.plan}|{r.customerEmail}|{r.lastValidated:O}|{licence.mode}|{licence.busy}|{licence.error}"
                : "entry";
            if (signature == shown) return;
            shown = signature;
            if (record is { } rec)
            {
                holder.Content = RecordView(rec, holder);
            }
            else
            {
                entry ??= UI.Section((string?)null, new[] { new LicenceEntryView(compact: true).view });
                holder.Content = entry;
            }
        });
        var form = UI.Form(holder);
        live.attach(form);
        return form;
    }

    static FrameworkElement RecordView(LicenceRecord record, FrameworkElement anchor)
    {
        var licence = LicenceManager.shared;
        FrameworkElement value(string title, string text)
        {
            var box = new TextBox
            {
                Text = text,
                IsReadOnly = true,
                BorderThickness = new Thickness(0),
                Background = System.Windows.Media.Brushes.Transparent,
                Foreground = UI.textSecondary,
                HorizontalContentAlignment = HorizontalAlignment.Right,
                Padding = new Thickness(0),
                MinWidth = 0,
            };
            return UI.Row(title, box);
        }
        var rows = new List<UIElement?>
        {
            value("Plan", $"{record.plan.title} · {record.plan.macs} computers"),
            value("Key", record.shortKey),
            record.customerEmail is { } email ? value("Bought by", email) : null,
            value("This PC", LicenceManager.macName),
            value("Last checked", Dates.medium(record.lastValidated)),
            licence.mode == LicenceMode.test
                ? UI.Text("Test mode: this build uses Dodo's test server.", UI.caption, brush: UI.orange)
                : null,
        };
        var deactivate = UI.Button("Deactivate…", () =>
        {
            if (Confirm.Ask(Window.GetWindow(anchor), "Deactivate SkyDrift on this PC?",
                            "The snow stops on this PC. Your key keeps working, and you can enter it here again later.",
                            "Deactivate"))
                licence.deactivate();
        });
        deactivate.IsEnabled = !licence.busy;
        var deactivateRow = UI.HStack(12,
            UI.Flex(UI.VStack(2,
                UI.Text("Deactivate this PC"),
                UI.Caption($"Frees one of your {record.plan.macs} computers so you can use the key on another. SkyDrift stops here until a key is entered again."))),
            deactivate);
        var error = licence.error is { } message ? UI.Text(message, UI.caption, brush: UI.red) : null;
        return UI.VStack(20,
            UI.Section((string?)null, rows),
            UI.Section((string?)null, new UIElement?[] { deactivateRow, error }));
    }
}

/// The window shown when the trial ends without a key, or a key needs checking. SkyDrift lives in the
/// notification area with no window of its own, so without this the snow would just stop with no word
/// why.
internal sealed class LicenceWindow
{
    public static readonly LicenceWindow shared = new();
    Window? window;

    public void show()
    {
        if (window is null)
        {
            var w = UI.MakeWindow("SkyDrift", 440, 300, resizable: false);
            w.SizeToContent = SizeToContent.Height;
            var content = new LicenceEntryView().view;
            content.Margin = new Thickness(24);
            UI.Apply(content);
            w.Content = content;
            w.Closing += (_, e) =>
            {
                e.Cancel = true;
                w.Hide();
            };
            window = w;
        }
        UI.Activate(window);
    }

    public void close() => window?.Hide();
}

/// Date wording for the UI, as Foundation's formatters give it on the Mac.
internal static class Dates
{
    /// `formatted(date: .abbreviated, time: .shortened)`: "19 Dec 2026, 14:05".
    public static string medium(DateTime utc)
    {
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        return $"{local:d MMM yyyy}, {local.ToString("t", System.Globalization.CultureInfo.CurrentCulture)}";
    }

    /// `formatted(.relative(presentation: .named))`: "5 minutes ago", "yesterday", "last week".
    public static string relative(DateTime utc)
    {
        var seconds = (DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc)).TotalSeconds;
        if (seconds < 0) seconds = 0;
        if (seconds < 60) return "now";
        var minutes = (int)(seconds / 60);
        if (minutes < 60) return minutes == 1 ? "1 minute ago" : $"{minutes} minutes ago";
        var hours = minutes / 60;
        if (hours < 24) return hours == 1 ? "1 hour ago" : $"{hours} hours ago";
        var days = hours / 24;
        if (days == 1) return "yesterday";
        if (days < 7) return $"{days} days ago";
        var weeks = days / 7;
        if (weeks == 1) return "last week";
        if (days < 30) return $"{weeks} weeks ago";
        var months = days / 30;
        return months <= 1 ? "last month" : $"{months} months ago";
    }
}
