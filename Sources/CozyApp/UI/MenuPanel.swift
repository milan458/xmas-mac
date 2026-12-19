import CozyKit
import AppKit
import SwiftUI

/// The menu bar panel. System font, system switches and slider, system material (from MenuBarExtra).
struct MenuPanel: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var conditions: SystemConditions
    @ObservedObject var calls = CallMonitor.shared
    @ObservedObject var weather = WeatherService.shared
    @ObservedObject var actions = AppActions.shared
    @ObservedObject var wallpapers = Wallpapers.shared
    @State private var cityDraft = ""

    @ObservedObject var licence = LicenceManager.shared
    @ObservedObject private var scheduler = SnowScheduler.shared
    @ObservedObject private var remote = RemoteControl.shared
    /// In the main window's Home page rather than the menu bar: wider, no footer.
    var embedded = false

    var body: some View {
        if licence.runs {
            panel
        } else {
            VStack(alignment: .leading, spacing: 14) {
                LicenceEntryView(compact: true)
                if !embedded {
                    Divider()
                    HStack {
                        Spacer()
                        Button("Quit") { NSApp.terminate(nil) }
                            .keyboardShortcut("q")
                    }
                }
            }
            .modifier(PanelChrome(embedded: embedded))
        }
    }

    /// The panel's three tabs (mock B, 19 Dec 2026): the weather and the desktop, the decorations
    /// that stay out, and the toys and visitors to play with.
    enum Tab: String, CaseIterable {
        case weather, decorate, play

        var title: String {
            switch self {
            case .weather: return "Weather"
            case .decorate: return "Decorate"
            case .play: return "Play"
            }
        }

        var systemImage: String {
            switch self {
            case .weather: return "cloud.snow"
            case .decorate: return "tree"
            case .play: return "circle.circle"
            }
        }
    }

    @AppStorage("menu.tab") private var tab: Tab = .weather
    private let tileColumns = Array(repeating: GridItem(.flexible(), spacing: 8), count: 4)

    private var panel: some View {
        VStack(alignment: .leading, spacing: 14) {
            if case .trial(let endsAt) = licence.state {
                TrialLine(endsAt: endsAt)
            }
            HStack {
                Label("Snow", systemImage: "snowflake")
                    .font(.headline)
                Spacer()
                Toggle("Snow", isOn: $settings.snowEnabled)
                    .toggleStyle(.switch)
                    .labelsHidden()
            }
            if let countdown = holidayLine {
                Text(countdown)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .padding(.top, -8)
            }

            tabBar

            switch tab {
            case .weather: weatherTab
            case .decorate: decorateTab
            case .play: playTab
            }

            if let note = conditionsNote {
                Label(note, systemImage: "leaf")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }

            if !embedded {
                Divider()
                footer
            }
        }
        .modifier(PanelChrome(embedded: embedded))
        .onAppear { if !embedded { SurpriseWatcher.shared.seen() } }
    }

    private var tabBar: some View {
        HStack(spacing: 4) {
            ForEach(Tab.allCases, id: \.self) { item in
                Button {
                    tab = item
                } label: {
                    Label(item.title, systemImage: item.systemImage)
                        .font(.callout.weight(.medium))
                        .labelStyle(.titleAndIcon)
                        .frame(maxWidth: .infinity, minHeight: 26)
                        .foregroundStyle(tab == item ? Color.accentColor : Color.primary.opacity(0.8))
                        .background(
                            RoundedRectangle(cornerRadius: 8, style: .continuous)
                                .fill(tab == item ? Color(nsColor: .controlBackgroundColor) : Color.clear)
                                .shadow(color: .black.opacity(tab == item ? 0.15 : 0), radius: 1, y: 0.5)
                        )
                        .contentShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                }
                .buttonStyle(.plain)
                .accessibilityAddTraits(tab == item ? .isSelected : [])
            }
        }
        .padding(3)
        .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(Color.primary.opacity(0.07)))
    }

    private var weatherTab: some View {
        VStack(alignment: .leading, spacing: 14) {
            Picker("Weather", selection: $settings.weather) {
                ForEach(AppSettings.Weather.allCases) { weather in
                    Text(weather.title).tag(weather)
                }
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .disabled(!settings.snowEnabled)
            if settings.weather == .live {
                VStack(alignment: .leading, spacing: 6) {
                    Text(liveStatus)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                    HStack(spacing: 6) {
                        TextField("City", text: $cityDraft, prompt: Text("City, or leave empty for your location"))
                            .textFieldStyle(.roundedBorder)
                            .controlSize(.small)
                            .onSubmit { settings.weatherCity = cityDraft }
                        Button("Retry") {
                            if settings.weatherCity != cityDraft {
                                settings.weatherCity = cityDraft
                            } else {
                                weather.retry()
                            }
                        }
                        .controlSize(.small)
                    }
                }
                .onAppear { cityDraft = settings.weatherCity }
            }
            if settings.weather == .seasons {
                VStack(alignment: .leading, spacing: 6) {
                    Picker("Season", selection: $settings.seasonChoice) {
                        ForEach(AppSettings.SeasonChoice.allCases) { Text($0.title).tag($0) }
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .controlSize(.small)
                    Text(seasonStatus)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                    if nonWinterSeason != nil {
                        Toggle("Season pictures", isOn: $settings.showSeasonPictures)
                            .toggleStyle(.switch)
                            .controlSize(.small)
                            .help("A picture on the front window and one on the ground, changing every day.")
                    }
                }
                .disabled(!settings.snowEnabled)
            }

            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text(fallTitle)
                    Spacer()
                    Text(intensityName)
                        .foregroundStyle(.secondary)
                        .monospacedDigit()
                }
                Slider(value: $settings.intensity, in: 0.05...SnowPreset.maxIntensity) {
                    Text(fallTitle)
                } minimumValueLabel: {
                    Image(systemName: fallIcons.few)
                } maximumValueLabel: {
                    Image(systemName: fallIcons.many)
                }
                .labelsHidden()
                HStack(spacing: 12) {
                    Toggle("Fog", isOn: $settings.fogEnabled)
                        .help("Soft banks of fog drift across the bottom of the screen.")
                    Toggle("Thunder", isOn: $settings.thunderEnabled)
                        .help("Lightning now and then, and its thunder if sound is on. Off with Reduce Motion.")
                    Spacer()
                    Menu("Presets") {
                        ForEach(WeatherPreset.all) { preset in
                            Button(preset.title) { settings.apply(preset) }
                        }
                    }
                    .menuStyle(.borderlessButton)
                    .fixedSize()
                    .help("Weather, snowfall, fog, thunder, sound and a desktop scene in one go.")
                }
                .toggleStyle(.checkbox)
                .controlSize(.small)
            }
            .disabled(!settings.snowEnabled)

            Toggle(isOn: Binding(get: { settings.pileOnWindows && !settings.behindWindows },
                                 set: { settings.pileOnWindows = $0 })) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Pile on windows")
                    if settings.behindWindows {
                        Text("Off while snow is behind windows.")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }
                }
            }
            .toggleStyle(.switch)
            .disabled(settings.behindWindows)

            Toggle(isOn: $settings.behindWindows) {
                Text("Snow behind windows")
            }
            .toggleStyle(.switch)

            wallpaperMenu

            Divider()

            FocusRow(settings: settings, scheduler: scheduler)
        }
    }

    private var decorateTab: some View {
        LazyVGrid(columns: tileColumns, spacing: 8) {
            ToyToggle(title: "Tree", systemImage: "tree", isOn: $settings.showTree)
                .help("A Christmas tree on the front window. Pick it up to put it anywhere.")
            ToyToggle(title: "Gift", systemImage: "gift", isOn: $settings.showGift)
            ToyToggle(title: "Lights", systemImage: "lightbulb", isOn: $settings.showLights)
                .help("Lights along the top of the front window. \(Shortcut.lights.label)")
            ToyToggle(title: "Show", systemImage: "music.note", isOn: $settings.lightShow)
                .help("The window lights dance: chases and pulses on a beat.")
            ToyToggle(title: "Campfire", systemImage: "flame", isOn: $settings.showCampfire)
            ToyToggle(title: "Stockings", systemImage: "sparkles", isOn: $settings.showStockings)
                .help("Stockings hang from a snowy notch (or the middle of the menu bar).")
            ToyToggle(title: "Surprise", systemImage: "calendar", isOn: $settings.showAdvent)
                .help("A new little picture every day from 1 to 24 December.")
            ToyToggle(title: "Rink", systemImage: "figure.skating", isOn: $settings.iceRink)
                .help("Spotify and Music freeze over, with skaters to push.")
            ToyToggle(title: "Sleigh", systemImage: "moon.stars", isOn: $settings.showSanta)
                .help("Santa's sleigh flies across now and then and drops a present.")
            ActionButton(title: "Ornaments", systemImage: "star",
                         isOn: actions.running.contains(.decorations)) { performClosingPanel(.decorations) }
                .help("The decorations toolbar: drag ornaments onto the tree or anywhere, hats, scarves and more onto the snowmen, and set the tree's size.")
            ToyToggle(title: "Sound", systemImage: "speaker.wave.2", isOn: $settings.soundEnabled)
                .help("Quiet wind, fire crackle and sleigh bells. Volume is in Settings.")
            ToyToggle(title: "Music", systemImage: "music.quarternote.3", isOn: $settings.musicEnabled)
                .help("Christmas carols on a music box. Volume is in Settings. \(Shortcut.music.label)")
        }
        .disabled(!settings.snowEnabled)
    }

    private var playTab: some View {
        VStack(alignment: .leading, spacing: 10) {
            LazyVGrid(columns: tileColumns, spacing: 8) {
                ActionButton(title: "Snowman", systemImage: "figure.stand") { AppActions.shared.perform(.snowman) }
                    .help("Builds a snowman on the ground. Three snowballs dragged onto each other make one too. \(Shortcut.snowman.label)")
                ActionButton(title: "Snowball", systemImage: "circle") { AppActions.shared.perform(.snowball) }
                    .help("Drops a snowball on the front window. Push it, or drag it: along the drift it grows, and dropped on a bigger ball it stays on top. Three make a snowman.")
                ActionButton(title: "Fight", systemImage: "circle.circle",
                             isOn: actions.running.contains(.snowballFight)) { AppActions.shared.perform(.snowballFight) }
                    .help("Two snowmen have a snowball fight. Join in: hold Control and flick the pointer. \(Shortcut.fight.label)")
                ActionButton(title: "Fox", systemImage: "hare",
                             isOn: actions.running.contains(.sendFox)) { AppActions.shared.perform(.sendFox) }
                    .help("The fox sneaks up for a snowman's scarf. Hit him with a snowball (Control + flick) and he drops it. \(Shortcut.fox.label)")
                ActionButton(title: "Santa", systemImage: "bell",
                             isOn: actions.running.contains(.callSanta)) { AppActions.shared.perform(.callSanta) }
                    .help("Santa climbs down a rope from the menu bar and leaves a present. \(Shortcut.santa.label)")
                ActionButton(title: "Yeti", systemImage: "figure.walk",
                             isOn: actions.running.contains(.yeti)) { AppActions.shared.perform(.yeti) }
                    .help("Breaks the snowmen, chops the tree down and runs off with the ornaments and presents.")
                ActionButton(title: "Raccoon", systemImage: "hand.raised",
                             isOn: actions.running.contains(.treeThief)) { AppActions.shared.perform(.treeThief) }
                    .help("Makes off with the tree until two snowmen see him off.")
                ActionButton(title: "Ginger", systemImage: "figure.run",
                             isOn: actions.running.contains(.gingerbread)) { AppActions.shared.perform(.gingerbread) }
                    .help("A gingerbread man runs along the snow. Touch him with the pointer three times to catch him. \(Shortcut.gingerbread.label)")
                ActionButton(title: nonWinterSeason == .autumn ? "Leaves" : "Plough",
                             systemImage: nonWinterSeason == .autumn ? "wind" : "truck.box",
                             isOn: actions.running.contains(.plough)) { AppActions.shared.perform(.plough) }
                    .help(nonWinterSeason == .autumn
                          ? "A gardener blows the fallen leaves off the bottom of the screen. \(Shortcut.plough.label)"
                          : "Clears the snow along the bottom of the screen. \(Shortcut.plough.label)")
                ActionButton(title: "Drive", systemImage: "steeringwheel",
                             isOn: actions.running.contains(.drivePlough)) { AppActions.shared.perform(.drivePlough) }
                    .help(actions.running.contains(.drivePlough) ? "Park the plough."
                          : "The plough follows the pointer along the window top or ground under it, clearing the snow. \(Shortcut.drive.label)")
                ActionButton(title: "Bury", systemImage: "square.stack.3d.down.forward",
                             isOn: actions.running.contains(.bury)) { performClosingPanel(.bury) }
                    .help(actions.running.contains(.bury) ? "Dig out now." : "Snow buries the screen, then a plough digs you out. Click or press Esc to stop.")
                ActionButton(title: "Frost", systemImage: "snowflake.circle",
                             isOn: actions.running.contains(.frost)) { performClosingPanel(.frost) }
                    .help(actions.running.contains(.frost) ? "Thaw now." : "Frost covers the screen. Drag to scrape it off; it thaws by itself.")
            }
            HStack {
                Button {
                    AppActions.shared.perform(.clearSnowballs)
                } label: {
                    Label("Clear snowballs", systemImage: "xmark.circle")
                }
                .buttonStyle(.link)
                .help("Removes snowballs and snowmen.")
                Spacer()
                Text("Control + flick throws")
                    .foregroundStyle(.secondary)
            }
            .font(.caption)
        }
        .disabled(!settings.snowEnabled)
    }

    private var footer: some View {
        HStack(spacing: 12) {
            SettingsLink {
                Text("Settings…")
            }
            .keyboardShortcut(",")
            Button("Open SkyDrift") { MainWindow.shared.show() }
            Spacer()
            Menu {
                Button("Gift SkyDrift to a friend…") { NSWorkspace.shared.open(LicenceEntryView.giftURL) }
                if Updater.shared.isAvailable {
                    Button("Check for Updates…") { Updater.shared.checkForUpdates() }
                }
                Button("Copy Diagnostics") { Diagnostics.copyToPasteboard() }
                    .help("Copies screen, Dock and window-position details (no window titles or contents) for bug reports.")
            } label: {
                Image(systemName: "ellipsis.circle")
            }
            .menuStyle(.borderlessButton)
            .menuIndicator(.hidden)
            .fixedSize()
            .help("Gift SkyDrift, check for updates, copy diagnostics")
            Button("Quit") { NSApp.terminate(nil) }
                .keyboardShortcut("q")
        }
    }

    /// Bury and frost take over the screen and stop at a click, so the panel gets out of the way
    /// first; otherwise the click that closes the panel would land on the snow and stop it.
    private func performClosingPanel(_ action: AppAction) {
        if embedded {
            AppActions.shared.perform(action)
            return
        }
        let mouse = NSEvent.mouseLocation
        let panel = NSApp.windows.first { $0.isVisible && String(describing: type(of: $0)).contains("MenuBarExtra") }
            ?? NSApp.keyWindow.flatMap { !($0 is OverlayWindow) && $0.frame.contains(mouse) ? $0 : nil }
        panel?.close()
        DispatchQueue.main.async { AppActions.shared.perform(action) }
    }

    private var liveStatus: String {
        switch weather.status {
        case .idle, .locating: return "Finding your approximate location…"
        case .denied: return "Location is off for this app. Type a city, or allow it in System Settings > Privacy & Security > Location Services."
        case .loading: return "Getting the forecast…"
        case .ready(let state):
            let place = weather.place.map { " in \($0)" } ?? ""
            return "Now\(place): \(state.summary). Forecast from \(weather.source)."
        case .failed(let message): return "\(message). Showing snow. Type a city or retry."
        }
    }

    /// "12 sleeps until Christmas · Today: a robin", in December (or always, if it is close).
    private var holidayLine: String? {
        guard settings.holidayExtras else { return nil }
        let calendar = SeasonCalendar()
        let now = Date()
        let days = calendar.daysUntilChristmas(from: now)
        guard days <= 40 else { return nil }
        var line = calendar.countdownText(from: now)
        if settings.showAdvent, let day = calendar.adventDay(now), let item = Advent.item(day: day) {
            line += " · Today: \(item.title)"
        }
        return line
    }

    private var seasonStatus: String {
        let prefix = settings.seasonChoice == .auto ? "By the calendar: " : ""
        switch settings.currentSeason() {
        case .winter: return prefix + "Winter snow."
        case .spring: return prefix + "Spring blossom petals."
        case .summer: return prefix + "Summer fireflies and butterflies."
        case .autumn: return prefix + "Autumn leaves."
        }
    }

    private var fallIcons: (few: String, many: String) {
        switch nonWinterSeason {
        case .spring: return ("camera.macro", "camera.macro")
        case .summer: return ("sparkle", "sparkles")
        case .autumn: return ("leaf", "leaf.fill")
        default: return settings.weather == .rain ? ("cloud.drizzle", "cloud.heavyrain.fill") : ("cloud.snow", "cloud.snow.fill")
        }
    }

    private var wallpaperMenu: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text("Wallpaper")
                Spacer()
                Menu {
                    Toggle("Your own wallpaper", isOn: Binding(get: { wallpapers.current == nil },
                                                               set: { _ in wallpapers.restore() }))
                        .disabled(wallpapers.current == nil)
                    ForEach(Season.allCases, id: \.self) { season in
                        Section(season.rawValue.capitalized) {
                            ForEach(Wallpapers.scenes.filter { $0.season == season }) { scene in
                                Toggle(isOn: Binding(get: { wallpapers.current == scene.id },
                                                     set: { _ in wallpapers.apply(scene.id) })) {
                                    Label {
                                        Text(scene.title)
                                    } icon: {
                                        if let thumbnail = wallpapers.thumbnail(for: scene.id) {
                                            Image(nsImage: thumbnail)
                                        }
                                    }
                                }
                            }
                        }
                    }
                } label: {
                    Text(wallpapers.title(for: wallpapers.current))
                }
                .fixedSize()
                .disabled(!wallpapers.available)
                .help("Puts one of the painted scenes on your desktop. \"Your own wallpaper\" puts yours back.")
            }
            if let error = wallpapers.lastError {
                Text(error)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
        }
    }

    /// The season falling instead of snow, when Seasons is picked and it is not winter.
    private var nonWinterSeason: Season? {
        guard settings.weather == .seasons else { return nil }
        let season = settings.currentSeason()
        return season == .winter ? nil : season
    }

    private var fallTitle: String {
        switch nonWinterSeason {
        case .spring: return "Petals"
        case .summer: return "Fireflies"
        case .autumn: return "Leaves"
        default: return settings.weather == .rain ? "Rainfall" : "Snowfall"
        }
    }

    private var intensityName: String {
        if nonWinterSeason != nil {
            switch settings.intensity {
            case ..<0.25: return "A few"
            case ..<0.55: return "Some"
            case ..<0.85: return "Many"
            case ..<1.05: return "Lots"
            default: return "Loads"
            }
        }
        switch settings.intensity {
        case ..<0.25: return "Light"
        case ..<0.55: return "Steady"
        case ..<0.85: return "Heavy"
        case ..<1.05: return "Blizzard"
        default: return "Whiteout"
        }
    }

    private var conditionsNote: String? {
        var notes: [String] = []
        if settings.fadeDuringCalls && calls.inCall {
            notes.append(calls.cameraInUse ? "Paused: camera in use" : "Paused: microphone in use")
        }
        if conditions.lowPowerMode {
            notes.append("Low Power Mode: lighter snow at 30 fps")
        } else if conditions.onBattery {
            notes.append("On battery: 30 fps")
        }
        if conditions.reduceMotion {
            notes.append("Reduce Motion: gentler snow")
        }
        if remote.focusFilterPaused {
            notes.append("Resting for your Focus")
        }
        if !scheduler.focusRunning, settings.snowOnlyWhenAway, let reason = scheduler.quietReason {
            notes.append(reason)
        }
        return notes.isEmpty ? nil : notes.joined(separator: " · ")
    }
}

/// A square button that is filled with the accent colour while its decoration is out.
struct ToyToggle: View {
    let title: String
    let systemImage: String
    @Binding var isOn: Bool

    var body: some View {
        Tile(title: title, systemImage: systemImage, isOn: isOn) { isOn.toggle() }
            .help(isOn ? "Put away the \(title.lowercased())" : "Put out the \(title.lowercased())")
    }
}

/// A square button for a one-off action, matching `ToyToggle`. Lit while the action is running.
struct ActionButton: View {
    let title: String
    let systemImage: String
    var isOn = false
    let action: () -> Void

    var body: some View {
        Tile(title: title, systemImage: systemImage, isOn: isOn, action: action)
    }
}

/// The square used by both: icon over a caption. On is a solid accent fill with white text, so the
/// state reads at a glance on any wallpaper behind the panel's material.
private struct Tile: View {
    let title: String
    let systemImage: String
    let isOn: Bool
    let action: () -> Void
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        Button(action: action) {
            VStack(spacing: 4) {
                Image(systemName: systemImage)
                    .symbolVariant(isOn ? .fill : .none)
                    .font(.title3)
                Text(title)
                    .font(.caption.weight(isOn ? .semibold : .regular))
            }
            .frame(maxWidth: .infinity, minHeight: 48)
            .foregroundStyle(isOn ? Color.white : Color.primary)
            .background(
                RoundedRectangle(cornerRadius: 11, style: .continuous)
                    .fill(isOn ? Color.accentColor : Color.primary.opacity(0.06))
            )
            .overlay(
                RoundedRectangle(cornerRadius: 11, style: .continuous)
                    .strokeBorder(Color.primary.opacity(isOn ? 0 : 0.12))
            )
            .contentShape(RoundedRectangle(cornerRadius: 11, style: .continuous))
        }
        .buttonStyle(.plain)
        .opacity(isEnabled ? 1 : 0.45)
        .accessibilityAddTraits(isOn ? .isSelected : [])
        .animation(.easeOut(duration: 0.15), value: isOn)
    }
}

/// The menu bar panel's size and shape, or the main window's wider column.
private struct PanelChrome: ViewModifier {
    let embedded: Bool

    func body(content: Content) -> some View {
        if embedded {
            content
                .padding(20)
                .frame(maxWidth: 480)
        } else {
            content
                .padding(16)
                .frame(width: 320)
                .background(PanelShaper(radius: 18))
        }
    }
}

/// Rounds the menu bar panel's window more than MenuBarExtra does by itself, closer to Control Center:
/// masks the window's material to a larger continuous radius and refreshes the shadow to match.
private struct PanelShaper: NSViewRepresentable {
    let radius: CGFloat

    func makeNSView(context: Context) -> ShaperView { ShaperView(radius: radius) }
    func updateNSView(_ view: ShaperView, context: Context) {}

    final class ShaperView: NSView {
        let radius: CGFloat

        init(radius: CGFloat) {
            self.radius = radius
            super.init(frame: .zero)
        }

        required init?(coder: NSCoder) { nil }

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            DispatchQueue.main.async { [weak self] in self?.shape() }
        }

        private func shape() {
            guard let window, let frameView = window.contentView?.superview else { return }
            window.isOpaque = false
            window.backgroundColor = .clear
            let mask = ShaperView.mask(radius: radius)
            for effect in ShaperView.effectViews(in: frameView)
            where effect.bounds.width >= frameView.bounds.width - 2 {
                effect.maskImage = mask
            }
            frameView.wantsLayer = true
            frameView.layer?.cornerRadius = radius
            frameView.layer?.cornerCurve = .continuous
            frameView.layer?.masksToBounds = true
            window.invalidateShadow()
        }

        private static func effectViews(in view: NSView) -> [NSVisualEffectView] {
            var found: [NSVisualEffectView] = []
            if let effect = view as? NSVisualEffectView { found.append(effect) }
            for subview in view.subviews { found += effectViews(in: subview) }
            return found
        }

        /// A stretchable rounded rectangle: the corners stay round at any panel size.
        private static func mask(radius: CGFloat) -> NSImage {
            let edge = radius * 2 + 1
            let image = NSImage(size: NSSize(width: edge, height: edge), flipped: false) { rect in
                NSColor.black.setFill()
                NSBezierPath(roundedRect: rect, xRadius: radius, yRadius: radius).fill()
                return true
            }
            image.capInsets = NSEdgeInsets(top: radius, left: radius, bottom: radius, right: radius)
            image.resizingMode = .stretch
            return image
        }
    }
}

/// The focus timer (25 minutes clear, a 5-minute flurry for the break) and step-away snow.
struct FocusRow: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var scheduler: SnowScheduler

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Button {
                    scheduler.toggleFocus()
                } label: {
                    Label(scheduler.focusRunning ? "Stop focus" : "Focus timer", systemImage: "timer")
                }
                .help("25 minutes with the screen clear, then a 5-minute flurry for your break, over and over. \(Shortcut.focus.label)")
                if let started = scheduler.focusStartedAt {
                    TimelineView(.periodic(from: .now, by: 1)) { context in
                        Text(FocusTimer.text(FocusTimer.phase(startedAt: started, now: context.date)))
                            .font(.callout.monospacedDigit())
                            .foregroundStyle(.secondary)
                    }
                }
                Spacer()
            }
            Toggle(isOn: $settings.snowOnlyWhenAway) {
                Text("Snow only when I step away")
            }
            .toggleStyle(.switch)
            .controlSize(.small)
            .help("Snow starts after \(settings.awayMinutes) minutes without the keyboard or mouse, and clears when you're back. The minutes are in Settings > General.")
        }
    }
}
