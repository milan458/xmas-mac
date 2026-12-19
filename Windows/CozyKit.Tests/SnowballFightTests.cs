// Twin of Tests/CozyKitTests/SnowballFightTests.swift
namespace CozyKit.Tests;

public class SnowballFightTests
{
    [Fact]
    public void testTheyThrowByTurnsAndEitherMayGoFirst()
    {
        var firsts = new HashSet<int>();
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var rng = new SplitMix64(seed);
            var fight = new SnowballFight(0, ref rng);
            var t = 0.0;
            while (fight.thrown.Count < 6 && t < 30)
            {
                _ = fight.thrower([3, 8], t, ref rng);
                t += 1.0 / 30;
            }
            XCTAssertEqual(fight.thrown.Count, 6);
            firsts.Add(fight.thrown[0]);
            // Never the same snowman twice running.
            foreach (var (a, b) in fight.thrown.Zip(fight.thrown.Skip(1))) XCTAssertNotEqual(a, b);
        }
        XCTAssertEqual(firsts, new HashSet<int> { 3, 8 }, "who thrown first is random");
    }

    [Fact]
    public void testNobodyThrowsTooSoonOrAlone()
    {
        var rng = new SplitMix64(4);
        var fight = new SnowballFight(10, ref rng);
        XCTAssertNil(fight.thrower([1, 2], 10.2, ref rng));
        XCTAssertNil(fight.thrower([1], 20, ref rng));
        XCTAssertNotNil(fight.thrower([1, 2], 20, ref rng));
        XCTAssertNil(fight.thrower([1, 2], 20.1, ref rng), "the answer comes a moment later");
    }

    [Fact]
    public void testTheThirdHitBreaksASnowmanAndEndsTheFight()
    {
        var rng = new SplitMix64(5);
        var fight = new SnowballFight(0, ref rng);
        XCTAssertFalse(fight.hit(2, [1, 2]));
        XCTAssertFalse(fight.hit(1, [1, 2]));
        XCTAssertFalse(fight.hit(2, [1, 2]));
        XCTAssertTrue(fight.hit(2, [1, 2]));
        XCTAssertEqual(fight.broken, 2);
        XCTAssertEqual(fight.winner, 1);
        XCTAssertTrue(fight.isOver);
        XCTAssertNil(fight.thrower([1, 2], 100, ref rng));
        XCTAssertFalse(fight.hit(1, [1, 2]));
    }
}
