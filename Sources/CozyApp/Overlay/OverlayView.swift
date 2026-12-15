import AppKit
import MetalKit

/// The overlay's Metal view. Passes mouse drags and Esc to the effects while the window is
/// interactive, and a press on a snowball to the toys while it catches the pointer (it ignores
/// mouse events the rest of the time).
final class OverlayView: MTKView {
    var onDrag: ((_ from: CGPoint, _ to: CGPoint) -> Void)?
    var onClick: (() -> Void)?
    var onDoubleClick: (() -> Void)?
    var onEscape: (() -> Void)?
    /// A press outside an effect, at a global point. True if it picked up a snowball.
    var onPress: ((_ global: CGPoint) -> Bool)?
    /// The button came up after `onPress` picked something up.
    var onRelease: (() -> Void)?
    private var last: CGPoint?
    private var moved = false
    private var carrying = false

    override var acceptsFirstResponder: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    private var inEffect: Bool { (window as? OverlayWindow)?.interactive ?? false }

    override func mouseDown(with event: NSEvent) {
        if !inEffect {
            // Only here because the pointer is over a snowball. Where it goes is read each frame.
            if let window, onPress?(window.convertPoint(toScreen: event.locationInWindow)) == true { carrying = true }
            return
        }
        let point = convert(event.locationInWindow, from: nil)
        last = point
        moved = false
        onDrag?(point, point)
    }

    override func mouseDragged(with event: NSEvent) {
        guard !carrying, inEffect else { return }
        let point = convert(event.locationInWindow, from: nil)
        if let last { onDrag?(last, point) }
        if let last, hypot(point.x - last.x, point.y - last.y) > 2 { moved = true }
        last = point
    }

    override func mouseUp(with event: NSEvent) {
        if carrying {
            carrying = false
            onRelease?()
            return
        }
        guard inEffect else { return }
        if !moved { event.clickCount >= 2 ? onDoubleClick?() : onClick?() }
        last = nil
    }

    override func keyDown(with event: NSEvent) {
        if event.keyCode == 53 { onEscape?() } else { super.keyDown(with: event) }
    }

    override func cancelOperation(_ sender: Any?) {
        onEscape?()
    }
}
