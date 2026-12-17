import AppKit
import Combine
import CozyKit
import SwiftUI

/// The SkyDrift mark for the menu bar: logo C, "Sky and drift" (a ring of sky with a drift lying in it and
/// three flakes). Drawn in code as a template image, so macOS tints it for light and dark menu bars and the
/// app needs no image resource. The geometry is the mark's 24-unit grid from design/logo/brand.py; the
/// flakes are a little larger than in the logo so they survive at menu bar size.
enum MenuBarIcon {
    @MainActor static let image: NSImage = make(dot: false)
    /// With a dot at the top right: today's advent surprise is waiting (docs/CHANGE_PLAN.md, 2.10).
    @MainActor static let imageWithDot: NSImage = make(dot: true)

    @MainActor private static func make(dot: Bool) -> NSImage {
        let side: CGFloat = 18
        let image = NSImage(size: NSSize(width: side, height: side), flipped: true) { _ in
            guard let context = NSGraphicsContext.current?.cgContext else { return false }
            context.scaleBy(x: side / 24, y: side / 24)
            NSColor.black.set()

            let ring = NSBezierPath(ovalIn: NSRect(x: 2.4, y: 2.4, width: 19.2, height: 19.2))
            ring.lineWidth = 1.8
            ring.stroke()

            NSGraphicsContext.saveGraphicsState()
            NSBezierPath(ovalIn: NSRect(x: 2.9, y: 2.9, width: 18.2, height: 18.2)).addClip()
            let drift = NSBezierPath()
            drift.move(to: NSPoint(x: 1, y: 11.4))
            drift.curve(to: NSPoint(x: 10.4, y: 13.4), controlPoint1: NSPoint(x: 4.6, y: 10.6), controlPoint2: NSPoint(x: 7.6, y: 11.6))
            drift.curve(to: NSPoint(x: 23, y: 15.4), controlPoint1: NSPoint(x: 13.2, y: 15.2), controlPoint2: NSPoint(x: 16.6, y: 15.8))
            drift.line(to: NSPoint(x: 23, y: 24))
            drift.line(to: NSPoint(x: 1, y: 24))
            drift.close()
            drift.fill()
            NSGraphicsContext.restoreGraphicsState()

            let flakes: [(x: CGFloat, y: CGFloat, r: CGFloat)] = [(13.6, 6.0, 1.15), (17.4, 8.6, 1.0), (11.9, 9.6, 0.9)]
            for flake in flakes {
                NSBezierPath(ovalIn: NSRect(x: flake.x - flake.r, y: flake.y - flake.r, width: 2 * flake.r, height: 2 * flake.r)).fill()
            }
            if dot {
                // A gap around the dot so it reads apart from the ring.
                context.setBlendMode(.clear)
                NSBezierPath(ovalIn: NSRect(x: 15.2, y: -0.8, width: 9.6, height: 9.6)).fill()
                context.setBlendMode(.normal)
                NSBezierPath(ovalIn: NSRect(x: 16.8, y: 0.8, width: 6.4, height: 6.4)).fill()
            }
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = dot ? "SkyDrift, today's surprise is out" : "SkyDrift"
        return image
    }
}

/// Whether the menu bar icon shows its dot. Checked once a minute (the day can change) and whenever
/// the settings do.
final class SurpriseWatcher: ObservableObject {
    static let shared = SurpriseWatcher()
    @Published private(set) var showsDot = false
    private var timer: Timer?
    private var watch: AnyCancellable?

    private init() {
        refresh()
        timer = Timer.scheduledTimer(withTimeInterval: 60, repeats: true) { [weak self] _ in self?.refresh() }
        watch = AppSettings.shared.objectWillChange
            .receive(on: RunLoop.main)
            .sink { [weak self] in self?.refresh() }
    }

    func refresh() {
        let settings = AppSettings.shared
        let dot = LicenceManager.shared.runs
            && SurpriseDot.shows(on: Date(), adventOn: settings.showAdvent && settings.snowEnabled,
                                 seenDay: settings.surpriseSeenDay)
        if dot != showsDot { showsDot = dot }
    }

    /// The panel was opened: today's surprise has been noticed.
    func seen() {
        let today = SurpriseDot.dayKey(Date())
        if AppSettings.shared.surpriseSeenDay != today { AppSettings.shared.surpriseSeenDay = today }
    }
}

struct MenuBarLabel: View {
    @ObservedObject var watcher = SurpriseWatcher.shared

    var body: some View {
        Image(nsImage: watcher.showsDot ? MenuBarIcon.imageWithDot : MenuBarIcon.image)
            .accessibilityLabel(watcher.showsDot ? "SkyDrift, today's surprise is out" : "SkyDrift")
    }
}
