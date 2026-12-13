import AppKit
import Combine
import CoreAudio
import CoreMediaIO

/// Notices when a camera or microphone is in use (a call, a recording) so the snow can fade out of
/// the way. Reads device state only: no camera or microphone permission is needed or requested.
/// Polls every two seconds while someone is watching it.
final class CallMonitor: ObservableObject {
    static let shared = CallMonitor()

    @Published private(set) var cameraInUse = false
    @Published private(set) var microphoneInUse = false
    var inCall: Bool { cameraInUse || microphoneInUse }

    private var timer: Timer?

    var watching = false {
        didSet {
            guard watching != oldValue else { return }
            if watching {
                poll()
                let timer = Timer(timeInterval: 2, repeats: true) { [weak self] _ in self?.poll() }
                timer.tolerance = 0.5
                RunLoop.main.add(timer, forMode: .common)
                self.timer = timer
            } else {
                timer?.invalidate()
                timer = nil
                cameraInUse = false
                microphoneInUse = false
            }
        }
    }

    private func poll() {
        let camera = CallMonitor.isCameraRunning()
        let microphone = CallMonitor.isMicrophoneRunning()
        if camera != cameraInUse { cameraInUse = camera }
        if microphone != microphoneInUse { microphoneInUse = microphone }
    }

    /// True if any device with input streams is running for some process. A headset that also plays
    /// audio can read as running while only its speaker is used.
    static func isMicrophoneRunning() -> Bool {
        var address = AudioObjectPropertyAddress(mSelector: kAudioHardwarePropertyDevices,
                                                 mScope: kAudioObjectPropertyScopeGlobal,
                                                 mElement: kAudioObjectPropertyElementMain)
        var size: UInt32 = 0
        let system = AudioObjectID(kAudioObjectSystemObject)
        guard AudioObjectGetPropertyDataSize(system, &address, 0, nil, &size) == noErr, size > 0 else { return false }
        var devices = [AudioDeviceID](repeating: 0, count: Int(size) / MemoryLayout<AudioDeviceID>.size)
        guard AudioObjectGetPropertyData(system, &address, 0, nil, &size, &devices) == noErr else { return false }
        for device in devices {
            var streams = AudioObjectPropertyAddress(mSelector: kAudioDevicePropertyStreams,
                                                     mScope: kAudioDevicePropertyScopeInput,
                                                     mElement: kAudioObjectPropertyElementMain)
            var streamsSize: UInt32 = 0
            guard AudioObjectGetPropertyDataSize(device, &streams, 0, nil, &streamsSize) == noErr, streamsSize > 0 else { continue }
            var running = AudioObjectPropertyAddress(mSelector: kAudioDevicePropertyDeviceIsRunningSomewhere,
                                                     mScope: kAudioObjectPropertyScopeGlobal,
                                                     mElement: kAudioObjectPropertyElementMain)
            var value: UInt32 = 0
            var valueSize = UInt32(MemoryLayout<UInt32>.size)
            if AudioObjectGetPropertyData(device, &running, 0, nil, &valueSize, &value) == noErr, value != 0 {
                return true
            }
        }
        return false
    }

    static func isCameraRunning() -> Bool {
        var address = CMIOObjectPropertyAddress(mSelector: CMIOObjectPropertySelector(kCMIOHardwarePropertyDevices),
                                                mScope: CMIOObjectPropertyScope(kCMIOObjectPropertyScopeGlobal),
                                                mElement: CMIOObjectPropertyElement(kCMIOObjectPropertyElementMain))
        var size: UInt32 = 0
        let system = CMIOObjectID(kCMIOObjectSystemObject)
        guard CMIOObjectGetPropertyDataSize(system, &address, 0, nil, &size) == noErr, size > 0 else { return false }
        var devices = [CMIOObjectID](repeating: 0, count: Int(size) / MemoryLayout<CMIOObjectID>.size)
        var used: UInt32 = 0
        guard CMIOObjectGetPropertyData(system, &address, 0, nil, size, &used, &devices) == noErr else { return false }
        for device in devices {
            var running = CMIOObjectPropertyAddress(mSelector: CMIOObjectPropertySelector(kCMIODevicePropertyDeviceIsRunningSomewhere),
                                                    mScope: CMIOObjectPropertyScope(kCMIOObjectPropertyScopeWildcard),
                                                    mElement: CMIOObjectPropertyElement(kCMIOObjectPropertyElementWildcard))
            var value: UInt32 = 0
            var valueUsed: UInt32 = 0
            if CMIOObjectGetPropertyData(device, &running, 0, nil, UInt32(MemoryLayout<UInt32>.size), &valueUsed, &value) == noErr,
               value != 0 {
                return true
            }
        }
        return false
    }
}

/// The app in front, for per-app exclusions.
final class FrontApp: ObservableObject {
    static let shared = FrontApp()

    @Published private(set) var bundleID: String? = NSWorkspace.shared.frontmostApplication?.bundleIdentifier
    private var observer: NSObjectProtocol?

    init() {
        observer = NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
        ) { [weak self] note in
            let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
            // Activating ourselves (the panel, an effect) never counts as switching apps.
            guard app?.processIdentifier != ProcessInfo.processInfo.processIdentifier else { return }
            self?.bundleID = app?.bundleIdentifier
        }
    }
}
