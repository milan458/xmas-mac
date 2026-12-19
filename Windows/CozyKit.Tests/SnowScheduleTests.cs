// Twin of Tests/CozyKitTests/SnowScheduleTests.swift
namespace CozyKit.Tests;

public class SnowScheduleTests
{
    [Fact]
    public void testSnowStartsAfterStepAwayAndClearsOnReturn()
    {
        XCTAssertFalse(SnowSchedule.awaySnows(60, 300, false));
        XCTAssertTrue(SnowSchedule.awaySnows(300, 300, false));
        // Still away: keeps snowing even if the idle count dips (a mouse nudge 10 s ago is not a return).
        XCTAssertTrue(SnowSchedule.awaySnows(10, 300, true));
        // Back: input just now clears it.
        XCTAssertFalse(SnowSchedule.awaySnows(0.5, 300, true));
    }

    [Fact]
    public void testFocusThenFlurryRepeating()
    {
        var start = DateTime.UnixEpoch;
        XCTAssertEqual(FocusTimer.phase(start, start), FocusTimer.Phase.focus(1500, 1));
        XCTAssertEqual(FocusTimer.phase(start, start.AddSeconds(1499)), FocusTimer.Phase.focus(1, 1));
        XCTAssertEqual(FocusTimer.phase(start, start.AddSeconds(1500)), FocusTimer.Phase.flurry(300, 1));
        XCTAssertEqual(FocusTimer.phase(start, start.AddSeconds(1800)), FocusTimer.Phase.focus(1500, 2));
        XCTAssertTrue(FocusTimer.phase(start, start.AddSeconds(1700)).isFlurry);
    }

    [Fact]
    public void testFocusText()
    {
        XCTAssertEqual(FocusTimer.text(FocusTimer.Phase.focus(1083.2, 1)), "Focus 18:04");
        XCTAssertEqual(FocusTimer.text(FocusTimer.Phase.flurry(190, 2)), "Break 3:10");
    }
}
