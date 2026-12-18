import AppKit
import CozyKit
import SwiftUI
import UniformTypeIdentifiers

/// The Settings window (Cmd-, from the panel). Standard SwiftUI form, system controls only.
struct SettingsView: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        TabView {
            GeneralSettings(settings: settings)
                .tabItem { Label("General", systemImage: "gearshape") }
            DisplaySettings(settings: settings)
                .tabItem { Label("Displays", systemImage: "display.2") }
            AppExclusionSettings(settings: settings)
                .tabItem { Label("Apps", systemImage: "app.badge.checkmark") }
            FolderIconSettings()
                .tabItem { Label("Folders", systemImage: "folder") }
            ToySettings(settings: settings)
                .tabItem { Label("Toys", systemImage: "snowflake") }
            SceneSettings()
                .tabItem { Label("Scenes", systemImage: "photo.on.rectangle") }
            HolidaySettings(settings: settings)
                .tabItem { Label("Holidays", systemImage: "star") }
            LicenceSettings()
                .tabItem { Label("Licence", systemImage: "key") }
        }
        .frame(width: 460)
        .onAppear { NSApp.activate() }
    }
}

struct GeneralSettings: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject private var cost = CostMonitor.shared
    @ObservedObject private var updater = Updater.shared
    @State private var openAtLogin = LoginItem.isEnabled
    @State private var loginError: String?

    var body: some View {
        Form {
            Section {
                Toggle(isOn: $settings.showInDock) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Show SkyDrift in the Dock")
                        Text("Off, SkyDrift lives only in the menu bar. Open its window from the menu bar icon.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                VStack(alignment: .leading, spacing: 2) {
                    Text("What SkyDrift costs right now")
                    Text(cost.line)
                        .font(.caption.monospacedDigit())
                        .foregroundStyle(.secondary)
                        .textSelection(.enabled)
                    Text("CPU is a share of one core, averaged over 10 seconds. Activity Monitor shows the same.")
                        .font(.caption).foregroundStyle(.secondary)
                }
                Toggle("Open at login", isOn: $openAtLogin)
                    .onChange(of: openAtLogin) { _, enabled in
                        loginError = LoginItem.set(enabled)
                        openAtLogin = LoginItem.isEnabled
                    }
                if let loginError {
                    Text(loginError).font(.caption).foregroundStyle(.red)
                } else if LoginItem.needsApproval {
                    Text("Allow it in System Settings > General > Login Items.")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }
            Section {
                Toggle(isOn: $settings.fadeDuringCalls) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Fade out during calls")
                        Text("While a camera or microphone is in use. Only device status is read; no permission is needed.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle(isOn: $settings.keepFrontWindowClear) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Keep the front window clear")
                        Text("No snow settles on the window you're working in.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle(isOn: $settings.snowOnlyWhenAway) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Snow only when I step away")
                        Text("It clears the moment you touch the keyboard or mouse.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                if settings.snowOnlyWhenAway {
                    Picker("Start snowing after", selection: $settings.awayMinutes) {
                        Text("1 minute").tag(1)
                        Text("2 minutes").tag(2)
                        Text("5 minutes").tag(5)
                        Text("10 minutes").tag(10)
                        Text("15 minutes").tag(15)
                    }
                }
                Toggle(isOn: $settings.showInScreenRecordings) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Show in screen recordings")
                        Text("Turn off to keep snow out of screenshots and screen sharing.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
            }
            Section {
                Picker("Plough the bottom", selection: $settings.autoPloughMinutes) {
                    Text("Never").tag(0)
                    Text("Every 15 minutes").tag(15)
                    Text("Every 30 minutes").tag(30)
                    Text("Every hour").tag(60)
                }
                Toggle(isOn: $settings.cursorPlay) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Play with the pointer")
                        Text("Pass through the snow, leaves or petals on a window top or the Dock and they fall off. A quick sweep kicks up the drift and parts the falling snow; resting on the drift melts a dip.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
            }
            Section("Updates") {
                if updater.isAvailable {
                    HStack {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("SkyDrift \(updater.currentVersion)")
                            if let checked = updater.lastChecked {
                                Text("Last checked \(checked.formatted(.relative(presentation: .named))).")
                                    .font(.caption).foregroundStyle(.secondary)
                            }
                        }
                        Spacer()
                        Button("Check for Updates…") { updater.checkForUpdates() }
                            .disabled(!updater.canCheck)
                    }
                    Toggle("Check for updates automatically", isOn: Binding(
                        get: { updater.automaticallyChecks }, set: { updater.automaticallyChecks = $0 }))
                    Toggle(isOn: Binding(get: { updater.automaticallyDownloads },
                                         set: { updater.automaticallyDownloads = $0 })) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("Download and install updates automatically")
                            Text("Installed the next time SkyDrift quits.").font(.caption).foregroundStyle(.secondary)
                        }
                    }
                    .disabled(!updater.automaticallyChecks)
                } else {
                    Text("SkyDrift \(updater.currentVersion). This build does not update itself.")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }
            Section("Sound") {
                Toggle(isOn: $settings.soundEnabled) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Sound")
                        Text("Quiet wind, fire crackle and sleigh bells.").font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle(isOn: $settings.musicEnabled) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Christmas music")
                        Text("Jingle Bells, Deck the Halls, We Wish You a Merry Christmas and Silent Night on a music box. Stops in calls and full-screen video.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Slider(value: $settings.soundVolume, in: 0...1) {
                    Text("Volume")
                } minimumValueLabel: {
                    Image(systemName: "speaker")
                } maximumValueLabel: {
                    Image(systemName: "speaker.wave.3")
                }
                .disabled(!settings.soundEnabled && !settings.musicEnabled)
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 260)
    }
}

struct DisplaySettings: View {
    @ObservedObject var settings: AppSettings
    private struct Screen: Identifiable {
        var id: String
        var name: String
    }

    @State private var screens: [Screen] = []

    var body: some View {
        Form {
            Section("Snow on") {
                ForEach(screens) { screen in
                    Toggle(screen.name, isOn: Binding(
                        get: { !settings.disabledDisplays.contains(screen.id) },
                        set: { on in
                            if on { settings.disabledDisplays.removeAll { $0 == screen.id } }
                            else if !settings.disabledDisplays.contains(screen.id) { settings.disabledDisplays.append(screen.id) }
                        }))
                }
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 260)
        .onAppear(perform: reload)
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didChangeScreenParametersNotification)) { _ in reload() }
    }

    private func reload() {
        screens = NSScreen.screens.map { Screen(id: $0.stableID, name: $0.localizedName) }
    }
}

struct AppExclusionSettings: View {
    @ObservedObject var settings: AppSettings
    @State private var selection: String?

    var body: some View {
        Form {
            Section {
                if settings.excludedApps.isEmpty {
                    Text("No apps. Snow shows over every app.")
                        .foregroundStyle(.secondary)
                }
                ForEach(settings.excludedApps, id: \.self) { bundleID in
                    HStack {
                        AppIcon(bundleID: bundleID)
                        Text(AppIcon.name(for: bundleID))
                        Spacer()
                        Button {
                            settings.excludedApps.removeAll { $0 == bundleID }
                        } label: {
                            Image(systemName: "minus.circle")
                        }
                        .buttonStyle(.borderless)
                        .help("Show snow over this app again")
                    }
                }
            } header: {
                Text("Hide snow while these apps are in front")
            } footer: {
                HStack {
                    Spacer()
                    Button("Add App…", action: addApp)
                }
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 260)
    }

    private func addApp() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.application]
        panel.directoryURL = URL(fileURLWithPath: "/Applications")
        panel.allowsMultipleSelection = true
        guard panel.runModal() == .OK else { return }
        for url in panel.urls {
            guard let id = Bundle(url: url)?.bundleIdentifier, !settings.excludedApps.contains(id) else { continue }
            settings.excludedApps.append(id)
        }
    }
}

private struct AppIcon: View {
    let bundleID: String

    var body: some View {
        if let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) {
            Image(nsImage: NSWorkspace.shared.icon(forFile: url.path))
                .resizable()
                .frame(width: 20, height: 20)
        } else {
            Image(systemName: "app")
                .frame(width: 20, height: 20)
        }
    }

    static func name(for bundleID: String) -> String {
        guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else { return bundleID }
        return FileManager.default.displayName(atPath: url.path).replacingOccurrences(of: ".app", with: "")
    }
}

/// Christmas folder icons: pick a style, choose folders, put the standard icon back any time.
struct FolderIconSettings: View {
    @ObservedObject private var icons = FolderIcons.shared
    @State private var style: FolderStyle = .snowy
    @State private var message: String?

    var body: some View {
        Form {
            Section {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: 3), spacing: 8) {
                    ForEach(FolderStyle.allCases) { option in
                        Button {
                            style = option
                        } label: {
                            VStack(spacing: 4) {
                                if let image = option.image {
                                    Image(nsImage: image)
                                        .resizable()
                                        .aspectRatio(contentMode: .fit)
                                        .frame(height: 64)
                                }
                                Text(option.title).font(.caption)
                            }
                            .frame(maxWidth: .infinity)
                            .padding(6)
                            .background(
                                RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    .fill(style == option ? Color.accentColor.opacity(0.22) : Color.clear)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    .strokeBorder(style == option ? Color.accentColor : Color.primary.opacity(0.1),
                                                  lineWidth: style == option ? 2 : 1)
                            )
                            .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .accessibilityAddTraits(style == option ? .isSelected : [])
                    }
                }
                HStack {
                    Button("Choose Folders…", action: choose)
                    Spacer()
                }
                if let message {
                    Text(message).font(.caption).foregroundStyle(.secondary)
                }
            } footer: {
                Text("Changes the icon Finder shows for the folders you choose. Nothing inside them changes.")
                    .font(.caption).foregroundStyle(.secondary)
            }

            Section {
                HStack {
                    Button("Dress Desktop, Documents and Downloads") {
                        let result = icons.dressHomeFolders(style: style)
                        message = result.failed == 0
                            ? "Done: \(result.done) folders."
                            : "Done: \(result.done) folders. \(result.failed) couldn't be changed."
                    }
                    Spacer()
                }
                Toggle(isOn: $icons.autoDressDesktop) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Dress new Desktop folders")
                        Text("New folders on the Desktop get the \(icons.autoStyle.title.lowercased()) icon.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                if icons.autoDressDesktop {
                    Picker("Style for new folders", selection: $icons.autoStyle) {
                        ForEach(FolderStyle.allCases) { Text($0.title).tag($0) }
                    }
                }
                Toggle("Put icons back after the holidays", isOn: $icons.restoreAfterHolidays)
                if icons.restoreAfterHolidays {
                    DatePicker("On", selection: $icons.restoreDate, displayedComponents: .date)
                }
            } header: {
                Text("Automatic")
            } footer: {
                Text("Only folders directly inside these places. Code projects, apps and hidden folders are left alone. macOS may ask once to let the app see each place.")
                    .font(.caption).foregroundStyle(.secondary)
            }

            if !icons.dressed.isEmpty {
                Section("Dressed folders") {
                    ForEach(icons.dressed.keys.sorted(), id: \.self) { path in
                        HStack {
                            if let image = icons.dressed[path]?.image {
                                Image(nsImage: image).resizable().aspectRatio(contentMode: .fit).frame(width: 22, height: 22)
                            }
                            Text((path as NSString).lastPathComponent)
                                .help(path)
                            Spacer()
                            Button("Restore") { icons.restore(path) }
                        }
                    }
                    Button("Restore All") { icons.restoreAll() }
                }
            }
        }
        .formStyle(.grouped)
    }

    private func choose() {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.allowsMultipleSelection = true
        panel.prompt = "Use \(style.title)"
        panel.message = "Choose folders to give the \(style.title.lowercased()) icon."
        guard panel.runModal() == .OK, !panel.urls.isEmpty else { return }
        let failed = icons.dress(panel.urls, style: style)
        if failed.isEmpty {
            message = panel.urls.count == 1 ? "Done." : "Done: \(panel.urls.count) folders."
        } else {
            message = "Couldn't change \(failed.map(\.lastPathComponent).joined(separator: ", ")). Some system folders can't have their icon changed."
        }
    }
}

/// Winter toys: what the snowman wears, which toys are on, and how to play with them.
struct ToySettings: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        Form {
            Section("Snowman") {
                Picker("Scarf", selection: $settings.snowmanScarf) {
                    ForEach(SnowmanScarf.allCases, id: \.self) { Text($0.title).tag($0) }
                }
                Toggle("Hat", isOn: $settings.snowmanHat)
                Picker("Holding", selection: $settings.snowmanHolding) {
                    ForEach(SnowmanHolding.allCases, id: \.self) { Text($0.title).tag($0) }
                }
                HStack {
                    Button("Build a snowman") { AppActions.shared.perform(.snowman) }
                    Button("Snowball fight") { AppActions.shared.perform(.snowballFight) }
                    Button("Gingerbread man") { AppActions.shared.perform(.gingerbread) }
                }
                HStack {
                    Button("Send the fox") { AppActions.shared.perform(.sendFox) }
                    Button("Call Santa") { AppActions.shared.perform(.callSanta) }
                    Button("Yeti") { AppActions.shared.perform(.yeti) }
                    Button("Tree thief") { AppActions.shared.perform(.treeThief) }
                }
                LabeledContent("Yeti's speed") {
                    Slider(value: $settings.yetiSpeed, in: AppSettings.visitorSpeeds) {
                        EmptyView()
                    } minimumValueLabel: { Image(systemName: "tortoise") } maximumValueLabel: { Image(systemName: "hare") }
                }
                LabeledContent("Raccoon's speed") {
                    Slider(value: $settings.thiefSpeed, in: AppSettings.visitorSpeeds) {
                        EmptyView()
                    } minimumValueLabel: { Image(systemName: "tortoise") } maximumValueLabel: { Image(systemName: "hare") }
                }
                HStack {
                    Button("Decorate the tree") { AppActions.shared.perform(.decorateTree) }
                    Button("Decorations toolbar") { AppActions.shared.perform(.decorations) }
                    Button("Put ornaments away") { AppActions.shared.perform(.clearOrnaments) }
                }
            }
            Section("Toys") {
                captioned("Fox companion", "A little fox lives on your desktop: he walks the bottom of the screen and the tops of windows, rides a window you move, naps while you work and jumps down when his window closes. Click him and he laughs.",
                          isOn: $settings.foxCompanion)
                captioned("The fox", "Comes now and then for a snowman's scarf. Hit it with a snowball to make it drop it.",
                          isOn: $settings.foxEnabled)
                captioned("Icicles while you're away", "They grow along the menu bar and window tops when the Mac is left alone, and snow settles faster. They melt when you're back.",
                          isOn: $settings.iciclesEnabled)
                Button("Grow icicles now") { AppActions.shared.perform(.previewIcicles) }
                    .help("Shows them fully grown for half a minute, then they drip and melt.")
                captioned("Light show", "The window lights run chases and pulses on a beat instead of twinkling.",
                          isOn: $settings.lightShow)
                captioned("Ice rink on Spotify and Music", "The bottom of the player window freezes over, with skaters you can push with the pointer.",
                          isOn: $settings.iceRink)
                captioned("Campfire on the Dock", "With the Dock at the bottom, the campfire sits at its right end instead of on the ground.",
                          isOn: $settings.campfireOnDock)
                captioned("Throw snowballs", "Hold Control and flick the pointer.", isOn: $settings.throwEnabled)
                captioned("Snowblower", "Hold Shift and move the pointer over snow.", isOn: $settings.snowblowerEnabled)
            }
            Section("How to play") {
                shortcut("⌃ Control + flick", "Throw a snowball where you flick.")
                shortcut("⇧ Shift + move", "Run the snowblower over snow on a window top or the ground.")
                shortcut("⌥ Option + sweep", "Roll a snowball out of the drift. Push it; it grows as it rolls.")
                shortcut("Drag a snowball", "Pick it up and drop it on a bigger one. Stack three for a snowman, as big as its balls. Dragged along the drift, it grows.")
                shortcut("Brush the snow", "Move the pointer through the snow, leaves or petals on a window top or the Dock and they fall to the bottom.")
                shortcut("Drive", "In the panel: the plough follows the pointer along the window or ground under it.")
                shortcut("Gingerbread", "Touch him with the pointer three times to catch him.")
            }
            Section {
                Toggle("Keyboard shortcuts", isOn: $settings.shortcutsEnabled)
                ForEach(Shortcut.allCases, id: \.self) { item in
                    ShortcutKeyRow(shortcut: item, settings: settings)
                }
                if !settings.hotKeyLetters.isEmpty {
                    Button("Put the keys back as they were") { settings.hotKeyLetters = [:] }
                }
            } header: {
                Text("Keyboard shortcuts")
            } footer: {
                Text("Control, Option and Command together, from any app. Pick another letter for any of them, or Off. SkyDrift hears only these keys, so no permission is needed. If another app already uses one, that app keeps it.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 420)
    }

    private func captioned(_ title: String, _ caption: String, isOn: Binding<Bool>) -> some View {
        Toggle(isOn: isOn) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title)
                Text(caption).font(.caption).foregroundStyle(.secondary)
            }
        }
    }

    private func shortcut(_ keys: String, _ text: String) -> some View {
        HStack(alignment: .firstTextBaseline) {
            Text(keys)
                .font(.callout.weight(.semibold))
                .frame(width: 130, alignment: .leading)
            Text(text)
                .font(.callout)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
    }
}

/// The painted scenes: on the desktop as wallpaper, and in the screen saver.
struct SceneSettings: View {
    @ObservedObject private var wallpapers = Wallpapers.shared
    @ObservedObject private var saver = ScreenSaverInstaller.shared
    private let columns = [GridItem(.adaptive(minimum: 120), spacing: 10)]

    var body: some View {
        Form {
            Section {
                if wallpapers.available {
                    ForEach(Season.allCases, id: \.self) { season in
                        let scenes = Wallpapers.scenes.filter { $0.season == season }
                        if !scenes.isEmpty {
                            Text(season.rawValue.capitalized)
                                .font(.caption.weight(.semibold))
                                .foregroundStyle(.secondary)
                            LazyVGrid(columns: columns, alignment: .leading, spacing: 10) {
                                ForEach(scenes) { scene in
                                    SceneTile(title: scene.title,
                                              image: wallpapers.thumbnail(for: scene.id, width: 128),
                                              isCurrent: wallpapers.current == scene.id) {
                                        wallpapers.apply(scene.id)
                                    }
                                }
                            }
                        }
                    }
                    HStack {
                        Button("Your own wallpaper") { wallpapers.restore() }
                            .disabled(wallpapers.current == nil)
                        Spacer()
                        Text(wallpapers.current == nil ? "Your own picture is on the desktop." : "Click another scene to change it.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                    if let error = wallpapers.lastError {
                        Text(error).font(.caption).foregroundStyle(.red)
                    }
                } else {
                    Text("The scenes are only in the packaged app.").foregroundStyle(.secondary)
                }
            } header: {
                Text("Wallpaper")
            } footer: {
                Text("Click a scene to put it on the desktop of every display, under the snow. \"Your own wallpaper\" puts back the picture you had.")
                    .font(.caption).foregroundStyle(.secondary)
            }

            Section {
                LabeledContent("Status") {
                    Text(saverStatus)
                }
                HStack {
                    switch saver.state {
                    case .notInstalled:
                        Button("Install Screen Saver") { if saver.install() { saver.openSystemSettings() } }
                    case .outdated:
                        Button("Update Screen Saver") { saver.install() }
                    case .installed:
                        Button("Choose in System Settings…") { saver.openSystemSettings() }
                        Button("Start Now") { saver.startNow() }
                    case .unavailable:
                        EmptyView()
                    }
                    Spacer()
                    if saver.state == .installed || saver.state == .outdated {
                        Button("Remove") { saver.uninstall() }
                    }
                }
                if let message = saver.message {
                    Text(message).font(.caption).foregroundStyle(.red)
                }
            } header: {
                Text("Screen saver")
            } footer: {
                Text("The same scenes, with snow, petals, fireflies or leaves falling, when your Mac is idle. Install puts it in your Screen Savers; then pick SkyDrift in System Settings (macOS only lets you choose the screen saver there). Its Options… button there chooses the scenes and how often they change. Start Now shows whichever screen saver is chosen.")
                    .font(.caption).foregroundStyle(.secondary)
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 520)
        .onAppear { saver.refresh() }
    }

    private var saverStatus: String {
        switch saver.state {
        case .unavailable: return "Only in the packaged app"
        case .notInstalled: return "Not installed"
        case .outdated: return "An older version is installed"
        case .installed: return "Installed"
        }
    }
}

private struct SceneTile: View {
    let title: String
    let image: NSImage?
    let isCurrent: Bool
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            VStack(alignment: .leading, spacing: 4) {
                Group {
                    if let image {
                        Image(nsImage: image).resizable().aspectRatio(16 / 9, contentMode: .fill)
                    } else {
                        Rectangle().fill(.quaternary).aspectRatio(16 / 9, contentMode: .fit)
                    }
                }
                .clipShape(RoundedRectangle(cornerRadius: 6))
                .overlay(
                    RoundedRectangle(cornerRadius: 6)
                        .strokeBorder(isCurrent ? Color.accentColor : Color.primary.opacity(0.12), lineWidth: isCurrent ? 3 : 1)
                )
                Text(title)
                    .font(.caption)
                    .lineLimit(1)
                    .foregroundStyle(isCurrent ? .primary : .secondary)
            }
        }
        .buttonStyle(.plain)
        .help(isCurrent ? "On your desktop now" : "Put \(title) on the desktop")
    }
}

struct HolidaySettings: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        Form {
            Section {
                Toggle(isOn: $settings.holidayExtras) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Holiday extras")
                        Text("Christmas countdown in the panel, Santa all day on Christmas Day, fireworks for the first minutes of New Year.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle(isOn: $settings.showAdvent) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Advent surprise (1 to 24 December)")
                        Text("A new picture every day. A dot on the menu bar icon says it's out, until you open the panel.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle(isOn: $settings.driftUntilChristmas) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Drift until Christmas")
                        Text("From 1 December the drift along the bottom grows a little deeper each day, with a marker counting down to the 25th.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle("Southern hemisphere (for Seasons)", isOn: $settings.southernHemisphere)
            }
            Section("Try it now") {
                HStack {
                    Button("New Year fireworks") { AppActions.shared.perform(.previewNewYear) }
                    Button("Christmas Day Santa") { AppActions.shared.perform(.previewChristmas) }
                    Button("Notch snow puff") { AppActions.shared.perform(.previewNotchPuff) }
                }
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 300)
    }

}

/// One Control-Option-Command shortcut with a menu of letters. Taking a letter another shortcut
/// has turns that one off until it is given another.
struct ShortcutKeyRow: View {
    let shortcut: Shortcut
    @ObservedObject var settings: AppSettings

    private var selection: Binding<String> {
        Binding(
            get: { Shortcut.keys(chosen: settings.hotKeyLetters)[shortcut.name] ?? "" },
            set: { letter in
                var chosen = settings.hotKeyLetters
                if !letter.isEmpty {
                    for (name, key) in chosen where key == letter && name != shortcut.name { chosen[name] = "" }
                }
                chosen[shortcut.name] = letter == shortcut.defaultKey ? nil : letter
                // Its own default letter may still be another shortcut's choice: keep it explicit then.
                if letter == shortcut.defaultKey, chosen.values.contains(letter) { chosen[shortcut.name] = letter }
                settings.hotKeyLetters = chosen
            })
    }

    var body: some View {
        Picker(selection: selection) {
            Text("Off").tag("")
            ForEach(HotKeyLetters.all, id: \.self) { letter in
                Text(Shortcut.modifiersSymbol + letter).tag(letter)
            }
        } label: {
            Text(shortcut.title)
        }
    }
}
