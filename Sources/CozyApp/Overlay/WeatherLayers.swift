import AppKit
import CozyKit
import QuartzCore

/// Fog and lightning, drawn by Core Animation over the snow (docs/CHANGE_PLAN.md, 2.9). The fog
/// banks are soft gradients that drift on animations the window server runs, so they cost the app
/// nothing per frame; the flash is one layer's opacity, animated for 0.6 seconds.
final class WeatherLayers {
    private let host: CALayer
    private var fogLayers: [CAGradientLayer] = []
    private let flashLayer = CALayer()
    private var fogOn = false
    private var marker: CATextLayer?
    private var drifting = false

    init(host: CALayer) {
        self.host = host
        flashLayer.backgroundColor = NSColor.white.cgColor
        flashLayer.opacity = 0
        flashLayer.frame = host.bounds
        flashLayer.autoresizingMask = [.layerWidthSizable, .layerHeightSizable]
        host.addSublayer(flashLayer)
    }

    /// Fog on or off (it fades over a few seconds); `drift` false under Reduce Motion.
    func setFog(_ on: Bool, drift: Bool) {
        if on, fogLayers.isEmpty || drift != drifting { buildFog(drift: drift) }
        guard on != fogOn else { return }
        fogOn = on
        for (layer, bank) in zip(fogLayers, FogBank.banks) {
            let target = on ? Float(bank.opacity) : 0
            let fade = CABasicAnimation(keyPath: "opacity")
            fade.fromValue = layer.presentation()?.opacity ?? layer.opacity
            fade.toValue = target
            fade.duration = 4
            layer.opacity = target
            layer.add(fade, forKey: "fade")
        }
    }

    /// One lightning flash. Never under Reduce Motion (the caller checks).
    func flash() {
        let animation = CAKeyframeAnimation(keyPath: "opacity")
        animation.values = Thunder.flashOpacity
        animation.keyTimes = Thunder.flashKeyTimes.map { NSNumber(value: $0) }
        animation.duration = Thunder.flashDuration
        flashLayer.add(animation, forKey: "flash")
    }

    /// "8 days to Christmas", at the height the drift may reach today, near the left of the screen
    /// (docs/CHANGE_PLAN.md, 2.10). nil takes it away.
    func setDriftMarker(_ text: String?, height: CGFloat, scale: CGFloat) {
        guard let text else {
            marker?.removeFromSuperlayer()
            marker = nil
            return
        }
        let label = marker ?? {
            let layer = CATextLayer()
            layer.font = NSFont.systemFont(ofSize: 11, weight: .semibold)
            layer.fontSize = 11
            layer.foregroundColor = NSColor.white.cgColor
            layer.backgroundColor = NSColor(white: 0, alpha: 0.28).cgColor
            layer.cornerRadius = 8
            layer.alignmentMode = .center
            layer.shadowOpacity = 0
            host.insertSublayer(layer, below: flashLayer)
            marker = layer
            return layer
        }()
        label.contentsScale = scale
        let string = "❄︎ " + text
        if label.string as? String != string { label.string = string }
        let width = (string as NSString).size(withAttributes: [.font: NSFont.systemFont(ofSize: 11, weight: .semibold)]).width + 18
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        label.bounds = CGRect(x: 0, y: 0, width: ceil(width), height: 16)
        // Text layers draw from the top: 1.5 points of padding centres 11-point text in 16.
        label.position = CGPoint(x: 28 + label.bounds.width / 2, y: height + 12)
        CATransaction.commit()
    }

    private func buildFog(drift: Bool) {
        fogLayers.forEach { $0.removeFromSuperlayer() }
        fogLayers = []
        drifting = drift
        let bounds = host.bounds
        for (index, bank) in FogBank.banks.enumerated() {
            let layer = CAGradientLayer()
            layer.type = .radial
            // A soft white ellipse, fading to nothing at its edges.
            layer.colors = [NSColor(white: 1, alpha: 1).cgColor, NSColor(white: 1, alpha: 0.45).cgColor,
                            NSColor(white: 1, alpha: 0).cgColor]
            layer.locations = [0, 0.45, 1]
            layer.startPoint = CGPoint(x: 0.5, y: 0.5)
            layer.endPoint = CGPoint(x: 1, y: 1)
            let width = bounds.width * (1.6 + 0.2 * CGFloat(index))
            let height = bounds.height * bank.thickness
            layer.bounds = CGRect(x: 0, y: 0, width: width, height: height)
            // The host is flipped or not depending on the view; the snow view is not flipped, so
            // y grows upwards, as FogBank.height does.
            layer.position = CGPoint(x: bounds.midX, y: bounds.height * bank.height)
            layer.opacity = fogOn ? Float(bank.opacity) : 0
            if drift {
                let move = CABasicAnimation(keyPath: "position.x")
                let reach = bounds.width * bank.drift / 2
                // Banks start at different points of their swing.
                move.fromValue = bounds.midX - reach * (index.isMultiple(of: 2) ? 1 : -1)
                move.toValue = bounds.midX + reach * (index.isMultiple(of: 2) ? 1 : -1)
                move.duration = bank.period / 2
                move.autoreverses = true
                move.repeatCount = .infinity
                move.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
                layer.add(move, forKey: "drift")
            }
            host.insertSublayer(layer, below: flashLayer)
            fogLayers.append(layer)
        }
    }
}
