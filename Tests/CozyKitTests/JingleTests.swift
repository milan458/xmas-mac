import XCTest
@testable import CozyKit

final class JingleTests: XCTestCase {
    func testPitchNames() {
        XCTAssertEqual(Jingle.pitch(of: "C4"), 60)
        XCTAssertEqual(Jingle.pitch(of: "A4"), 69)
        XCTAssertEqual(Jingle.pitch(of: "F#4"), 66)
        XCTAssertEqual(Jingle.pitch(of: "Bb3"), 58)
        XCTAssertNil(Jingle.pitch(of: "H4"))
        XCTAssertEqual(Jingle.chordTones("G"), [7, 11, 2])
        XCTAssertEqual(Jingle.chordTones("Em"), [4, 7, 11])
        XCTAssertEqual(Jingle.chordTones("D7"), [2, 6, 9, 0])
        XCTAssertNil(Jingle.chordTones("Gsus"))
    }

    /// Every bar adds up to a full bar (the pickup excepted), and there is one chord per full bar.
    func testEveryTuneIsWellFormed() throws {
        XCTAssertEqual(Jingle.all.count, 4)
        for jingle in Jingle.all {
            let bars = try Jingle.parseBars(jingle.melody)
            let full = jingle.pickup > 0 ? Array(bars.dropFirst()) : bars
            if jingle.pickup > 0 {
                XCTAssertEqual(bars[0].reduce(0) { $0 + $1.beats }, jingle.pickup, jingle.title)
            }
            for (index, bar) in full.enumerated() {
                XCTAssertEqual(bar.reduce(0) { $0 + $1.beats }, Double(jingle.beatsPerBar), "\(jingle.title) bar \(index + 1)")
            }
            let chords = jingle.chords.split(separator: " ")
            XCTAssertEqual(chords.count, full.count, jingle.title)
            for chord in chords {
                for part in chord.split(separator: "/") {
                    XCTAssertNotNil(Jingle.chordTones(String(part)), "\(jingle.title): \(part)")
                }
            }
            let notes = jingle.notes
            XCTAssertFalse(notes.filter { $0.voice == .melody }.isEmpty)
            XCTAssertFalse(notes.filter { $0.voice == .bass }.isEmpty)
            for note in notes {
                XCTAssertTrue((40...84).contains(note.pitch), "\(jingle.title): \(note.pitch)")
                XCTAssertLessThan(note.beat, jingle.lengthBeats, jingle.title)
            }
            XCTAssertTrue((20...70).contains(jingle.seconds), "\(jingle.title): \(jingle.seconds) s")
        }
    }

    func testMusicBoxIsAudibleAndNeverClips() {
        let audio = MusicBox.render(Jingle.deckTheHalls, sampleRate: 22_050)
        XCTAssertEqual(audio.left.count, audio.right.count)
        XCTAssertGreaterThan(audio.seconds, Jingle.deckTheHalls.seconds)
        let peak = audio.left.map(abs).max() ?? 0
        XCTAssertGreaterThan(peak, 0.1)
        XCTAssertLessThanOrEqual(peak, 0.8001)
        XCTAssertFalse(audio.left.contains { !$0.isFinite })
        // Rendering is deterministic for a given seed.
        XCTAssertEqual(MusicBox.render(Jingle.deckTheHalls, sampleRate: 22_050).left.prefix(5000),
                       audio.left.prefix(5000))
    }
}
