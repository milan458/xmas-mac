import AppKit
import MetalKit

/// The overlay's Metal view. Passes mouse drags and Esc to the effects while the window is
/// interactive (it ignores mouse events the rest of the time).
final class OverlayView: MTKView {
    var onDrag: ((_ from: CGPoint, _ to: CGPoint) -> Void)?
    var onClick: (() -> Void)?
    var onDoubleClick: (() -> Void)?
    var onEscape: (() -> Void)?
    private var last: CGPoint?
    private var moved = false

    override var acceptsFirstResponder: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func mouseDown(with event: NSEvent) {
        let point = convert(event.locationInWindow, from: nil)
        last = point
        moved = false
        onDrag?(point, point)
    }

    override func mouseDragged(with event: NSEvent) {
        let point = convert(event.locationInWindow, from: nil)
        if let last { onDrag?(last, point) }
        if let last, hypot(point.x - last.x, point.y - last.y) > 2 { moved = true }
        last = point
    }

    override func mouseUp(with event: NSEvent) {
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
