using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace SkyDrift;

/// The Windows stand-in for the Mac's `ObservableObject` with `@Published` properties, shared by the
/// services in System/. `PropertyChanged` fires at once for each changed property (WPF bindings);
/// `Changed` fires once per dispatcher pass after any of them, like `objectWillChange` (the overlay
/// manager and code-built views listen to it), the same as `AppSettings.Changed`.
internal abstract class ServiceObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    /// After any published property changes (coalesced to once per dispatcher pass).
    public event Action? Changed;

    DispatcherOperation? pendingChanged;

    /// Sets a published field and announces it when the value differs. Returns true if it changed.
    protected bool Publish<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Announce(name);
        return true;
    }

    /// Announces a change made some other way (`objectWillChange.send()`).
    protected void Announce(string name = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        var dispatcher = Dispatcher.FromThread(Thread.CurrentThread);
        if (dispatcher is null)
        {
            // Off the UI thread (it should not happen): hand the notice to the app's dispatcher.
            if (App.wpf?.Dispatcher is { } ui) ui.BeginInvoke(() => Changed?.Invoke());
            else Changed?.Invoke();
            return;
        }
        if (pendingChanged is not null) return;
        pendingChanged = dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            pendingChanged = null;
            Changed?.Invoke();
        });
    }

    /// Runs on the UI thread (`DispatchQueue.main.async`).
    protected static void OnMain(Action action)
    {
        var ui = App.wpf?.Dispatcher;
        if (ui is null || ui.CheckAccess()) action();
        else ui.BeginInvoke(action);
    }
}

/// Small JSON files in %APPDATA%\SkyDrift that stand in for the Mac's UserDefaults keys the services
/// keep for themselves (AppSettings holds the user's settings).
internal static class ServiceStore
{
    public static readonly string folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyDrift");

    public static T? Load<T>(string name) where T : class
    {
        try
        {
            var path = Path.Combine(folder, name);
            if (!File.Exists(path)) return null;
            return System.Text.Json.JsonSerializer.Deserialize<T>(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            Log.Write($"{name} unreadable: {e.Message}");
            return null;
        }
    }

    public static void Save<T>(string name, T value)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, System.Text.Json.JsonSerializer.Serialize(value,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) { Log.Write($"{name} not saved: {e.Message}"); }
    }

    public static void Delete(string name)
    {
        try { File.Delete(Path.Combine(folder, name)); }
        catch (Exception) { }
    }
}
