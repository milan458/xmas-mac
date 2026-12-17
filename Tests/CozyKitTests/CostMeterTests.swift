import XCTest
@testable import CozyKit

final class CostMeterTests: XCTestCase {
    func testCPUAveragesOverTenSeconds() {
        var meter = CPUMeter()
        meter.add(wall: 0, cpu: 0)
        XCTAssertNil(meter.percent, "one sample says nothing")
        // 2% of a core for 20 seconds, in 2-second samples.
        for step in 1...10 { meter.add(wall: Double(step) * 2, cpu: Double(step) * 2 * 0.02) }
        XCTAssertEqual(meter.percent!, 2, accuracy: 0.001)
        // Then a busy spell: 10% for 10 seconds. The old 2% has left the window.
        for step in 11...15 { meter.add(wall: Double(step) * 2, cpu: 0.4 + Double(step - 10) * 2 * 0.1) }
        XCTAssertEqual(meter.percent!, 10, accuracy: 0.001)
    }

    func testFramesPerSecond() {
        var meter = FrameMeter()
        for i in 0..<180 { meter.frame(at: Double(i) / 60) }
        XCTAssertEqual(meter.fps(now: 3), 60, accuracy: 1)
        XCTAssertEqual(meter.fps(now: 10), 0, "nothing drawn lately")
    }

    func testCostLine() {
        XCTAssertEqual(CostText.line(cpu: 2.14, memoryBytes: 88_080_384, fps: 59.6, flakes: 1240),
                       "CPU 2.1% · 84 MB · 60 fps · 1,240 flakes")
        XCTAssertTrue(CostText.line(cpu: nil, memoryBytes: 0, fps: 0, flakes: 0).hasPrefix("CPU measuring…"))
    }
}
