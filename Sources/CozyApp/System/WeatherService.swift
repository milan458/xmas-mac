import Combine
import CoreLocation
import CozyKit
import Foundation

/// Live weather for "Live forecast": asks for location only when that option is picked, rounds it
/// to about a kilometre, and reads MET Norway's free forecast every 30 minutes.
final class WeatherService: NSObject, ObservableObject, CLLocationManagerDelegate {
    static let shared = WeatherService()

    /// MET Norway asks every client to identify itself with a contact. Placeholder until the owner
    /// picks the product name and a support address or site (docs/PLAN.md, section 9).
    static let userAgent = "CozyApp/0.1 https://example.com/cozyapp"
    static let refreshInterval: TimeInterval = 30 * 60

    enum Status: Equatable {
        case idle
        case locating
        case denied
        case loading
        case ready(WeatherState)
        case failed(String)
    }

    @Published private(set) var status: Status = .idle
    /// Who the forecast came from, for the panel's credit line.
    @Published private(set) var source = "MET Norway"
    /// The place the forecast is for, when the user typed a city.
    @Published private(set) var place: String?

    var current: WeatherState? {
        if case .ready(let state) = status { return state }
        return nil
    }

    private var manager: CLLocationManager?
    private let geocoder = CLGeocoder()
    private var timer: Timer?
    private var location: CLLocationCoordinate2D?
    private var cityCoordinate: (city: String, coordinate: CLLocationCoordinate2D)?
    private var task: URLSessionDataTask?
    private var locateTimeout: DispatchWorkItem?

    var active = false {
        didSet {
            guard active != oldValue else { return }
            active ? start() : stop()
        }
    }

    /// A city typed by the user. When set, Location Services is not used at all.
    var city = "" {
        didSet {
            guard city != oldValue, active else { return }
            restart()
        }
    }

    /// "Try again" in the panel.
    func retry() {
        guard active else { return }
        restart()
    }

    private func restart() {
        stop()
        start()
    }

    private func start() {
        status = .locating
        let timer = Timer(timeInterval: WeatherService.refreshInterval, repeats: true) { [weak self] _ in
            self?.refresh()
        }
        timer.tolerance = 60
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
        refresh()
    }

    private func stop() {
        timer?.invalidate()
        timer = nil
        task?.cancel()
        geocoder.cancelGeocode()
        locateTimeout?.cancel()
        locateTimeout = nil
        manager?.delegate = nil
        manager = nil
        location = nil
        place = nil
        status = .idle
    }

    private func refresh() {
        let city = self.city.trimmingCharacters(in: .whitespacesAndNewlines)
        if city.isEmpty {
            useLocationServices()
        } else {
            useCity(city)
        }
    }

    // MARK: A typed city (no permission needed)

    private func useCity(_ city: String) {
        if let cached = cityCoordinate, cached.city == city {
            fetch(cached.coordinate)
            return
        }
        if current == nil { status = .loading }
        geocoder.cancelGeocode()
        geocoder.geocodeAddressString(city) { [weak self] placemarks, _ in
            DispatchQueue.main.async {
                guard let self, self.active, self.city.trimmingCharacters(in: .whitespacesAndNewlines) == city else { return }
                guard let mark = placemarks?.first, let coordinate = mark.location?.coordinate else {
                    self.status = .failed("Couldn't find \u{201C}\(city)\u{201D}")
                    return
                }
                self.place = mark.locality ?? mark.name ?? city
                self.cityCoordinate = (city, coordinate)
                self.fetch(coordinate)
            }
        }
    }

    // MARK: Location Services

    private func useLocationServices() {
        let manager = self.manager ?? CLLocationManager()
        if self.manager == nil {
            manager.delegate = self
            manager.desiredAccuracy = kCLLocationAccuracyThreeKilometers
            self.manager = manager
        }
        switch manager.authorizationStatus {
        case .notDetermined: manager.requestWhenInUseAuthorization()
        case .denied, .restricted: status = .denied
        default: manager.requestLocation()
        }
        // Without Wi-Fi a Mac often cannot place itself; say so rather than spin forever.
        locateTimeout?.cancel()
        let timeout = DispatchWorkItem { [weak self] in
            guard let self, self.active, self.status == .locating else { return }
            self.status = .failed("Couldn't find your location")
        }
        locateTimeout = timeout
        DispatchQueue.main.asyncAfter(deadline: .now() + 20, execute: timeout)
    }

    func locationManagerDidChangeAuthorization(_ manager: CLLocationManager) {
        guard manager === self.manager else { return }
        switch manager.authorizationStatus {
        case .denied, .restricted: status = .denied
        case .notDetermined: break
        default: manager.requestLocation()
        }
    }

    func locationManager(_ manager: CLLocationManager, didUpdateLocations locations: [CLLocation]) {
        guard manager === self.manager, let coordinate = locations.last?.coordinate else { return }
        locateTimeout?.cancel()
        location = coordinate
        fetch(coordinate)
    }

    func locationManager(_ manager: CLLocationManager, didFailWithError error: Error) {
        guard manager === self.manager else { return }
        if let location {
            fetch(location)
        } else if (error as? CLError)?.code == .denied {
            status = .denied
        } else if status == .locating {
            status = .failed("Couldn't find your location")
        }
    }

    private func fetch(_ coordinate: CLLocationCoordinate2D) {
        let lat = ForecastReader.roundedCoordinate(coordinate.latitude)
        let lon = ForecastReader.roundedCoordinate(coordinate.longitude)
        guard let url = URL(string: "https://api.met.no/weatherdata/locationforecast/2.0/compact?lat=\(lat)&lon=\(lon)") else { return }
        var request = URLRequest(url: url)
        request.setValue(WeatherService.userAgent, forHTTPHeaderField: "User-Agent")
        if case .ready = status {} else { status = .loading }
        task?.cancel()
        task = URLSession.shared.dataTask(with: request) { [weak self] data, response, error in
            let state = data.flatMap(ForecastReader.current(from:))
            let code = (response as? HTTPURLResponse)?.statusCode ?? 0
            DispatchQueue.main.async {
                guard let self, self.active else { return }
                if let state {
                    self.source = "MET Norway"
                    self.status = .ready(state)
                } else if (error as? URLError)?.code == .cancelled {
                    return
                } else {
                    // MET answers 403 to a client it can't identify (the User-Agent contact is still a
                    // placeholder). Open-Meteo needs no contact, so ask it instead.
                    self.fetchOpenMeteo(lat: lat, lon: lon, metCode: code)
                }
            }
        }
        task?.resume()
    }

    private func fetchOpenMeteo(lat: Double, lon: Double, metCode: Int) {
        let query = "latitude=\(lat)&longitude=\(lon)&current=temperature_2m,weather_code,wind_speed_10m&wind_speed_unit=ms"
        guard let url = URL(string: "https://api.open-meteo.com/v1/forecast?\(query)") else { return }
        var request = URLRequest(url: url)
        request.setValue(WeatherService.userAgent, forHTTPHeaderField: "User-Agent")
        task = URLSession.shared.dataTask(with: request) { [weak self] data, response, error in
            let state = data.flatMap(ForecastReader.openMeteoCurrent(from:))
            let code = (response as? HTTPURLResponse)?.statusCode ?? 0
            DispatchQueue.main.async {
                guard let self, self.active else { return }
                if let state {
                    self.source = "Open-Meteo"
                    self.status = .ready(state)
                } else if (error as? URLError)?.code == .cancelled {
                    return
                } else if self.current == nil {
                    // Keep showing the last forecast if there is one.
                    let failed = metCode == 0 && code == 0
                    self.status = .failed(failed ? "Offline" : "Forecast unavailable (\(metCode), \(code))")
                }
            }
        }
        task?.resume()
    }
}
