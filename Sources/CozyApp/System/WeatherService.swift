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

    var current: WeatherState? {
        if case .ready(let state) = status { return state }
        return nil
    }

    private var manager: CLLocationManager?
    private var timer: Timer?
    private var location: CLLocationCoordinate2D?
    private var task: URLSessionDataTask?

    var active = false {
        didSet {
            guard active != oldValue else { return }
            active ? start() : stop()
        }
    }

    private func start() {
        let manager = CLLocationManager()
        manager.delegate = self
        manager.desiredAccuracy = kCLLocationAccuracyThreeKilometers
        self.manager = manager
        status = .locating
        switch manager.authorizationStatus {
        case .notDetermined: manager.requestWhenInUseAuthorization()
        case .denied, .restricted: status = .denied
        default: manager.requestLocation()
        }
        let timer = Timer(timeInterval: WeatherService.refreshInterval, repeats: true) { [weak self] _ in
            self?.manager?.requestLocation()
        }
        timer.tolerance = 60
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
    }

    private func stop() {
        timer?.invalidate()
        timer = nil
        task?.cancel()
        manager?.delegate = nil
        manager = nil
        status = .idle
    }

    func locationManagerDidChangeAuthorization(_ manager: CLLocationManager) {
        switch manager.authorizationStatus {
        case .denied, .restricted: status = .denied
        case .notDetermined: break
        default: manager.requestLocation()
        }
    }

    func locationManager(_ manager: CLLocationManager, didUpdateLocations locations: [CLLocation]) {
        guard let coordinate = locations.last?.coordinate else { return }
        location = coordinate
        fetch(coordinate)
    }

    func locationManager(_ manager: CLLocationManager, didFailWithError error: Error) {
        if let location { fetch(location) } else if status == .locating { status = .failed("Location unavailable") }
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
                    self.status = .ready(state)
                } else if error != nil || code != 200 {
                    // Keep showing the last forecast if there is one.
                    if self.current == nil { self.status = .failed(code == 0 ? "Offline" : "Forecast unavailable (\(code))") }
                }
            }
        }
        task?.resume()
    }
}
