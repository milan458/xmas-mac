using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Threading;
using CozyKit;
using Windows.Devices.Geolocation;

namespace SkyDrift;

/// Live weather for "Live forecast": asks for location only when that option is picked, rounds it
/// to about a kilometre, and reads MET Norway's free forecast every 30 minutes. Twin of
/// WeatherService.swift: Windows' location service stands in for Core Location, and Open-Meteo's free
/// geocoder for CLGeocoder (a typed city is sent to it to find its coordinates).
internal sealed class WeatherService : ServiceObject
{
    public static readonly WeatherService shared = new();

    /// MET Norway asks every client to identify itself with a contact: the product and its site.
    public static string userAgent => $"SkyDrift-Windows/{App.version} (+https://skydriftmac.app)";
    public const double refreshInterval = 30 * 60;

    public abstract record Status
    {
        private Status() { }
        public sealed record Idle : Status;
        public sealed record Locating : Status;
        public sealed record Denied : Status;
        public sealed record Loading : Status;
        public sealed record Ready(WeatherState state) : Status;
        public sealed record Failed(string message) : Status;

        public static readonly Status idle = new Idle();
        public static readonly Status locating = new Locating();
        public static readonly Status denied = new Denied();
        public static readonly Status loading = new Loading();
        public static Status ready(WeatherState state) => new Ready(state);
        public static Status failed(string message) => new Failed(message);
    }

    Status _status = Status.idle;
    public Status status { get => _status; private set => Publish(ref _status, value); }
    /// Who the forecast came from, for the panel's credit line.
    string _source = "MET Norway";
    public string source { get => _source; private set => Publish(ref _source, value); }
    /// The place the forecast is for, when the user typed a city.
    string? _place;
    public string? place { get => _place; private set => Publish(ref _place, value); }

    public WeatherState? current => status is Status.Ready ready ? ready.state : null;

    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
    DispatcherTimer? timer;
    (double latitude, double longitude)? location;
    (string city, double latitude, double longitude)? cityCoordinate;
    /// Cancelled on stop, so nothing that was under way lands afterwards.
    CancellationTokenSource? work;
    DispatcherTimer? locateTimeout;

    bool _active;
    public bool active
    {
        get => _active;
        set
        {
            if (value == _active) return;
            _active = value;
            if (value) start(); else stop();
        }
    }

    /// A city typed by the user. When set, the location service is not used at all.
    string _city = "";
    public string city
    {
        get => _city;
        set
        {
            if (value == _city) return;
            _city = value;
            if (active) restart();
        }
    }

    /// "Try again" in the panel.
    public void retry()
    {
        if (!active) return;
        restart();
    }

    void restart()
    {
        stop();
        start();
    }

    void start()
    {
        status = Status.locating;
        work = new CancellationTokenSource();
        timer = new DispatcherTimer(TimeSpan.FromSeconds(refreshInterval), DispatcherPriority.Background, (_, _) => refresh(),
                                    Dispatcher.CurrentDispatcher);
        timer.Start();
        refresh();
    }

    void stop()
    {
        timer?.Stop();
        timer = null;
        work?.Cancel();
        work = null;
        locateTimeout?.Stop();
        locateTimeout = null;
        location = null;
        place = null;
        status = Status.idle;
    }

    void refresh()
    {
        var city = this.city.Trim();
        if (city.Length == 0) useLocationServices();
        else useCity(city);
    }

    // MARK: A typed city (no permission needed)

    async void useCity(string city)
    {
        if (cityCoordinate is { } cached && cached.city == city)
        {
            fetch(cached.latitude, cached.longitude);
            return;
        }
        if (current is null) status = Status.loading;
        var token = work?.Token ?? CancellationToken.None;
        (string name, double latitude, double longitude)? found = null;
        try { found = await geocode(city, token); }
        catch (Exception) when (!token.IsCancellationRequested) { }
        catch (Exception) { return; }
        if (token.IsCancellationRequested || !active || this.city.Trim() != city) return;
        if (found is not { } mark)
        {
            status = Status.failed($"Couldn't find \u201C{city}\u201D");
            return;
        }
        place = mark.name;
        cityCoordinate = (city, mark.latitude, mark.longitude);
        fetch(mark.latitude, mark.longitude);
    }

    /// Open-Meteo's geocoder: the best match for a place name. "Bath, UK" is tried as "Bath" too.
    static async Task<(string name, double latitude, double longitude)?> geocode(string city, CancellationToken token)
    {
        foreach (var query in new[] { city, city.Split(',')[0].Trim() }.Distinct())
        {
            if (query.Length == 0) continue;
            var url = $"https://geocoding-api.open-meteo.com/v1/search?count=1&format=json&name={Uri.EscapeDataString(query)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd(userAgent);
            using var response = await http.SendAsync(request, token);
            if (!response.IsSuccessStatusCode) continue;
            using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            if (!json.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) continue;
            var first = results[0];
            return (first.TryGetProperty("name", out var name) ? name.GetString() ?? city : city,
                    first.GetProperty("latitude").GetDouble(), first.GetProperty("longitude").GetDouble());
        }
        return null;
    }

    // MARK: The location service

    async void useLocationServices()
    {
        var token = work?.Token ?? CancellationToken.None;
        // Without Wi-Fi a PC often cannot place itself; say so rather than spin forever.
        locateTimeout?.Stop();
        var timeout = new DispatcherTimer(TimeSpan.FromSeconds(20), DispatcherPriority.Background, null, Dispatcher.CurrentDispatcher);
        timeout.Tick += (_, _) =>
        {
            timeout.Stop();
            if (active && status is Status.Locating) status = Status.failed("Couldn't find your location");
        };
        locateTimeout = timeout;
        timeout.Start();
        try
        {
            var access = await Geolocator.RequestAccessAsync();
            if (token.IsCancellationRequested) return;
            if (access == GeolocationAccessStatus.Denied)
            {
                timeout.Stop();
                status = Status.denied;
                return;
            }
            var locator = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
            var position = await locator.GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(20));
            if (token.IsCancellationRequested || !active) return;
            timeout.Stop();
            var point = position.Coordinate.Point.Position;
            location = (point.Latitude, point.Longitude);
            fetch(point.Latitude, point.Longitude);
        }
        catch (UnauthorizedAccessException)
        {
            // Location is off for desktop apps (Settings > Privacy & security > Location).
            if (token.IsCancellationRequested) return;
            timeout.Stop();
            status = Status.denied;
        }
        catch (Exception e)
        {
            if (token.IsCancellationRequested || !active) return;
            Log.Write($"Location failed: {e.Message}");
            if (location is { } known) fetch(known.latitude, known.longitude);
            else if (status is Status.Locating) status = Status.failed("Couldn't find your location");
        }
    }

    // MARK: The forecast

    async void fetch(double latitude, double longitude)
    {
        var lat = ForecastReader.roundedCoordinate(latitude);
        var lon = ForecastReader.roundedCoordinate(longitude);
        var inv = CultureInfo.InvariantCulture;
        var url = string.Format(inv, "https://api.met.no/weatherdata/locationforecast/2.0/compact?lat={0}&lon={1}", lat, lon);
        if (status is not Status.Ready) status = Status.loading;
        var token = work?.Token ?? CancellationToken.None;
        var (state, code) = await get(url, ForecastReader.current, token);
        if (token.IsCancellationRequested || !active) return;
        if (state is { } ready)
        {
            source = "MET Norway";
            status = Status.ready(ready);
            return;
        }
        // MET answers 403 to a client it can't identify, and can be down or rate limited.
        // Open-Meteo needs no contact, so ask it instead.
        fetchOpenMeteo(lat, lon, metCode: code);
    }

    async void fetchOpenMeteo(double lat, double lon, int metCode)
    {
        var query = string.Format(CultureInfo.InvariantCulture,
            "latitude={0}&longitude={1}&current=temperature_2m,weather_code,wind_speed_10m&wind_speed_unit=ms", lat, lon);
        var token = work?.Token ?? CancellationToken.None;
        var (state, code) = await get($"https://api.open-meteo.com/v1/forecast?{query}", ForecastReader.openMeteoCurrent, token);
        if (token.IsCancellationRequested || !active) return;
        if (state is { } ready)
        {
            source = "Open-Meteo";
            status = Status.ready(ready);
        }
        else if (current is null)
        {
            // Keep showing the last forecast if there is one.
            var failed = metCode == 0 && code == 0;
            status = Status.failed(failed ? "Offline" : $"Forecast unavailable ({metCode}, {code})");
        }
    }

    /// The forecast read from `url`, and the HTTP status (0 when there was no answer).
    static async Task<(WeatherState? state, int code)> get(string url, Func<byte[], WeatherState?> read, CancellationToken token)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd(userAgent);
            using var response = await http.SendAsync(request, token);
            var data = await response.Content.ReadAsByteArrayAsync(token);
            var code = (int)response.StatusCode;
            return (read(data), code);
        }
        catch (Exception)
        {
            return (null, 0);
        }
    }
}
