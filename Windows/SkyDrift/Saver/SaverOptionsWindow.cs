using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace SkyDrift;

/// The screen saver's options (`SkyDrift.scr /c`, the Settings… button in Screen Saver Settings): which
/// scenes and how often the next one comes. The Mac's `configureSheet` in CozySaverView.swift.
internal static class SaverOptionsWindow
{
    /// Shows the options as a dialog over `parent` (0 for none) and returns the exit code.
    public static int run(nint parent)
    {
        var options = CozySaverView.Options.load();

        var scenes = new ComboBox { MinWidth = 280 };
        void addScene(string title, string value) => scenes.Items.Add(new ComboBoxItem { Content = title, Tag = value });
        addScene("This season's scenes (by the calendar)", "season");
        addScene("All seasons", "all");
        scenes.Items.Add(new ComboBoxItem
        {
            Content = new Separator(),
            IsEnabled = false,
            Focusable = false,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        });
        var present = new HashSet<string>(CozySaverView.allScenes);
        foreach (var scene in CozySaverView.sceneTitles)
        {
            if (present.Contains(scene.file)) addScene(scene.title, scene.file);
        }
        var current = options.scene ?? "season";
        scenes.SelectedItem = scenes.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == current)
                              ?? scenes.Items[0];

        var changes = new ComboBox { MinWidth = 280 };
        foreach (var choice in CozySaverView.minuteChoices)
            changes.Items.Add(new ComboBoxItem { Content = choice.title, Tag = choice.minutes });
        var minutes = options.minutes ?? 4;
        changes.SelectedItem = changes.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag is int m && m == minutes)
                               ?? changes.Items[1];

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        void addRow(int row, string label, ComboBox box)
        {
            var text = new Label
            {
                Content = label,
                Target = box,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, row == 0 ? 0 : 10, 8, 0),
            };
            box.Margin = new Thickness(0, row == 0 ? 0 : 10, 0, 0);
            Grid.SetRow(text, row);
            Grid.SetRow(box, row);
            Grid.SetColumn(box, 1);
            grid.Children.Add(text);
            grid.Children.Add(box);
        }
        addRow(0, "_Scenes:", scenes);
        addRow(1, "_Next scene:", changes);

        var window = new Window
        {
            Title = "SkyDrift Screen Saver",
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = parent != 0 ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            ShowInTaskbar = parent == 0,
        };
        var done = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 };
        done.Click += (_, _) =>
        {
            options.scene = (scenes.SelectedItem as ComboBoxItem)?.Tag as string ?? "season";
            options.minutes = (changes.SelectedItem as ComboBoxItem)?.Tag as int? ?? 4;
            options.save();
            window.DialogResult = true;
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0),
            Children = { done, cancel },
        };
        var stack = new StackPanel { Margin = new Thickness(20), Children = { grid, buttons } };
        window.Content = stack;
        if (parent != 0) new WindowInteropHelper(window).Owner = parent;
        window.ShowDialog();
        return 0;
    }
}
