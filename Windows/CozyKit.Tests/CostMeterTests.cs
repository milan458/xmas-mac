// Twin of Tests/CozyKitTests/CostMeterTests.swift
namespace CozyKit.Tests;

public class CostMeterTests
{
    [Fact]
    public void testCPUAveragesOverTenSeconds()
    {
        var meter = new CPUMeter();
        meter.add(0, 0);
        XCTAssertNil(meter.percent, "one sample says nothing");
        // 2% of a core for 20 seconds, in 2-second samples.
        for (int step = 1; step <= 10; step++) meter.add(step * 2.0, step * 2.0 * 0.02);
        XCTAssertEqual(meter.percent!.Value, 2, 0.001);
        // Then a busy spell: 10% for 10 seconds. The old 2% has left the window.
        for (int step = 11; step <= 15; step++) meter.add(step * 2.0, 0.4 + (step - 10) * 2.0 * 0.1);
        XCTAssertEqual(meter.percent!.Value, 10, 0.001);
    }

    [Fact]
    public void testFramesPerSecond()
    {
        var meter = new FrameMeter();
        for (int i = 0; i < 180; i++) meter.frame(i / 60.0);
        XCTAssertEqual(meter.fps(3), 60, 1);
        XCTAssertEqual(meter.fps(10), 0.0, "nothing drawn lately");
    }

    [Fact]
    public void testCostLine()
    {
        XCTAssertEqual(CostText.line(2.14, 88_080_384, 59.6, 1240),
                       "CPU 2.1% · 84 MB · 60 fps · 1,240 flakes");
        XCTAssertTrue(CostText.line(null, 0, 0, 0).StartsWith("CPU measuring…", StringComparison.Ordinal));
    }
}
