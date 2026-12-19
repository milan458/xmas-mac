// Twin of Tests/CozyKitTests/JingleTests.swift
namespace CozyKit.Tests;

public class JingleTests
{
    [Fact]
    public void testPitchNames()
    {
        XCTAssertEqual(Jingle.pitch(of: "C4"), 60);
        XCTAssertEqual(Jingle.pitch(of: "A4"), 69);
        XCTAssertEqual(Jingle.pitch(of: "F#4"), 66);
        XCTAssertEqual(Jingle.pitch(of: "Bb3"), 58);
        XCTAssertNil(Jingle.pitch(of: "H4"));
        XCTAssertEqual(Jingle.chordTones("G"), new[] { 7, 11, 2 });
        XCTAssertEqual(Jingle.chordTones("Em"), new[] { 4, 7, 11 });
        XCTAssertEqual(Jingle.chordTones("D7"), new[] { 2, 6, 9, 0 });
        XCTAssertNil(Jingle.chordTones("Gsus"));
    }

    /// Every bar adds up to a full bar (the pickup excepted), and there is one chord per full bar.
    [Fact]
    public void testEveryTuneIsWellFormed()
    {
        XCTAssertEqual(Jingle.all.Count, 4);
        foreach (var jingle in Jingle.all)
        {
            var bars = Jingle.parseBars(jingle.melody);
            var full = jingle.pickup > 0 ? bars.Skip(1).ToList() : bars;
            if (jingle.pickup > 0)
            {
                XCTAssertEqual(bars[0].Sum(w => w.beats), jingle.pickup, jingle.title);
            }
            for (var index = 0; index < full.Count; index++)
            {
                XCTAssertEqual(full[index].Sum(w => w.beats), (double)jingle.beatsPerBar, $"{jingle.title} bar {index + 1}");
            }
            var chords = jingle.chords.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            XCTAssertEqual(chords.Length, full.Count, jingle.title);
            foreach (var chord in chords)
            {
                foreach (var part in chord.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    XCTAssertNotNil(Jingle.chordTones(part), $"{jingle.title}: {part}");
                }
            }
            var notes = jingle.notes;
            XCTAssertFalse(notes.Where(n => n.voice == Jingle.Voice.melody).Count() == 0);
            XCTAssertFalse(notes.Where(n => n.voice == Jingle.Voice.bass).Count() == 0);
            foreach (var note in notes)
            {
                XCTAssertTrue(R.closed(40, 84).contains(note.pitch), $"{jingle.title}: {note.pitch}");
                XCTAssertLessThan(note.beat, jingle.lengthBeats, jingle.title);
            }
            XCTAssertTrue(R.closed(20.0, 70.0).contains(jingle.seconds), $"{jingle.title}: {jingle.seconds} s");
        }
    }

    [Fact]
    public void testMusicBoxIsAudibleAndNeverClips()
    {
        var audio = MusicBox.render(Jingle.deckTheHalls, sampleRate: 22_050);
        XCTAssertEqual(audio.left.Length, audio.right.Length);
        XCTAssertGreaterThan(audio.seconds, Jingle.deckTheHalls.seconds);
        var peak = audio.left.Length > 0 ? audio.left.Max(MathF.Abs) : 0;
        XCTAssertGreaterThan(peak, 0.1f);
        XCTAssertLessThanOrEqual(peak, 0.8001f);
        XCTAssertFalse(audio.left.Any(v => !float.IsFinite(v)));
        // Rendering is deterministic for a given seed.
        XCTAssertEqual(MusicBox.render(Jingle.deckTheHalls, sampleRate: 22_050).left.Take(5000),
                       audio.left.Take(5000));
    }
}
