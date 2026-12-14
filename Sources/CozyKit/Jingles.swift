import Foundation

/// Christmas tunes for the music box. Every tune here is a traditional carol in the public domain
/// (the oldest from the 1500s, the newest from 1857); the arrangement is our own and the sound is
/// made in code, so there is no recording and nothing to license.
public struct Jingle: Sendable {
    public enum Voice: Sendable { case melody, bass, chord }

    public struct Note: Equatable, Sendable {
        /// MIDI note number (60 is middle C).
        public var pitch: Int
        /// Start, in beats from the beginning of the tune.
        public var beat: Double
        /// Length in beats.
        public var beats: Double
        public var voice: Voice
    }

    public let title: String
    public let bpm: Double
    public let beatsPerBar: Int
    /// Beats before the first full bar (the pickup).
    public let pickup: Double
    /// Sleigh bells on the beat.
    public let bells: Bool
    /// The melody as written, bars split by "|": each note a name, octave and length (`D5q.`), or
    /// a rest (`rh`). Lengths: w h q e s, a dot adds half.
    public let melody: String
    /// One chord per bar, matching the melody's full bars; "C/D7" splits a bar in two.
    public let chords: String

    public var notes: [Note] { Jingle.arrange(self) }

    /// The tune's length in beats.
    public var lengthBeats: Double {
        (try? Jingle.parseMelody(melody).reduce(0) { $0 + $1.beats }) ?? 0
    }

    public var seconds: Double { lengthBeats * 60 / bpm }

    public init(title: String, bpm: Double, beatsPerBar: Int, pickup: Double = 0, bells: Bool = false,
                melody: String, chords: String) {
        self.title = title
        self.bpm = bpm
        self.beatsPerBar = beatsPerBar
        self.pickup = pickup
        self.bells = bells
        self.melody = melody
        self.chords = chords
    }

    // MARK: Parsing

    public struct ParseError: Error, Equatable {
        public let token: String
    }

    /// One melody note or rest. A rest has no pitch.
    public struct Written: Equatable {
        public var pitch: Int?
        public var beats: Double
    }

    /// The bars of a melody, each a list of notes.
    public static func parseBars(_ melody: String) throws -> [[Written]] {
        try melody.split(separator: "|").map { bar in
            try bar.split(separator: " ").map { try parseToken(String($0)) }
        }
    }

    public static func parseMelody(_ melody: String) throws -> [Written] {
        try parseBars(melody).flatMap { $0 }
    }

    static func parseToken(_ token: String) throws -> Written {
        var chars = Array(token)
        var dotted = false
        if chars.last == "." {
            dotted = true
            chars.removeLast()
        }
        let lengths: [Character: Double] = ["w": 4, "h": 2, "q": 1, "e": 0.5, "s": 0.25]
        guard let lengthChar = chars.popLast(), let length = lengths[lengthChar] else { throw ParseError(token: token) }
        let beats = dotted ? length * 1.5 : length
        let name = String(chars)
        if name == "r" { return Written(pitch: nil, beats: beats) }
        guard let pitch = pitch(of: name) else { throw ParseError(token: token) }
        return Written(pitch: pitch, beats: beats)
    }

    /// "C4" is 60, "F#4" 66, "Bb3" 58.
    public static func pitch(of name: String) -> Int? {
        var chars = Array(name)
        guard let octaveChar = chars.popLast(), let octave = Int(String(octaveChar)), let letter = chars.first,
              let base = ["C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11][String(letter)] else { return nil }
        var semitone = base
        for accidental in chars.dropFirst() {
            switch accidental {
            case "#": semitone += 1
            case "b": semitone -= 1
            default: return nil
            }
        }
        return 12 * (octave + 1) + semitone
    }

    /// The notes of a chord symbol (G, Em, D7, A7, Bm, F#m7…) as pitch classes, root first.
    public static func chordTones(_ symbol: String) -> [Int]? {
        var rest = Substring(symbol)
        guard let letter = rest.first, let base = ["C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11][String(letter)]
        else { return nil }
        rest = rest.dropFirst()
        var root = base
        if rest.first == "#" { root += 1; rest = rest.dropFirst() } else if rest.first == "b" { root -= 1; rest = rest.dropFirst() }
        let intervals: [Int]
        switch rest {
        case "": intervals = [0, 4, 7]
        case "m": intervals = [0, 3, 7]
        case "7": intervals = [0, 4, 7, 10]
        case "m7": intervals = [0, 3, 7, 10]
        case "maj7": intervals = [0, 4, 7, 11]
        default: return nil
        }
        return intervals.map { (root + $0 + 12) % 12 }
    }

    // MARK: Arranging

    /// The melody, plus a bass on the strong beats and soft chord notes between, music-box style.
    static func arrange(_ jingle: Jingle) -> [Note] {
        guard let written = try? parseMelody(jingle.melody) else { return [] }
        var notes: [Note] = []
        var beat = 0.0
        for w in written {
            if let pitch = w.pitch { notes.append(Note(pitch: pitch, beat: beat, beats: w.beats, voice: .melody)) }
            beat += w.beats
        }
        let total = beat
        let perBar = jingle.beatsPerBar
        for (index, bar) in jingle.chords.split(separator: " ").enumerated() {
            let barStart = jingle.pickup + Double(index * perBar)
            let parts = bar.split(separator: "/").compactMap { chordTones(String($0)) }
            guard !parts.isEmpty else { continue }
            // A split bar changes chord halfway (on beat 3 of four, beat 3 of three).
            let change = parts.count > 1 ? 2 : perBar
            for b in 0..<perBar {
                let at = barStart + Double(b)
                guard at < total else { break }
                let tones = b < change ? parts[0] : parts[parts.count - 1]
                if b == 0 || b == change {
                    notes.append(Note(pitch: bassPitch(tones[0]), beat: at, beats: 1.6, voice: .bass))
                } else if perBar == 4 && b == 2 {
                    // The fifth on beat 3.
                    notes.append(Note(pitch: bassPitch(tones[2]), beat: at, beats: 1.6, voice: .bass))
                } else {
                    // The rest of the chord, between the bass and the tune.
                    for tone in tones.dropFirst() {
                        notes.append(Note(pitch: 55 + (tone + 5) % 12, beat: at, beats: 0.8, voice: .chord))
                    }
                }
            }
        }
        return notes.sorted { $0.beat < $1.beat }
    }

    /// A pitch class as a bass note between G2 and F#3 (low enough to be a bass, high enough for
    /// laptop speakers).
    static func bassPitch(_ tone: Int) -> Int { 48 + (tone >= 7 ? tone - 12 : tone) }

    // MARK: The tunes

    public static let all: [Jingle] = [jingleBells, deckTheHalls, weWishYou, silentNight]

    /// James Lord Pierpont, 1857.
    public static let jingleBells = Jingle(
        title: "Jingle Bells", bpm: 152, beatsPerBar: 4, bells: true,
        melody: """
        D4q B4q A4q G4q | D4h. D4e D4e | D4q B4q A4q G4q | E4w | \
        E4q C5q B4q A4q | F#4w | D5q D5q C5q A4q | B4w | \
        D4q B4q A4q G4q | D4w | D4q B4q A4q G4q | E4h. E4q | \
        E4q C5q B4q A4q | D5q D5q D5q D5q | E5q D5q C5q A4q | G4h D5h | \
        B4q B4q B4h | B4q B4q B4h | B4q D5q G4q. A4e | B4w | \
        C5q C5q C5q. C5e | C5q B4q B4q B4e B4e | B4q A4q A4q B4q | A4h D5h | \
        B4q B4q B4h | B4q B4q B4h | B4q D5q G4q. A4e | B4w | \
        C5q C5q C5q. C5e | C5q B4q B4q B4e B4e | D5q D5q C5q A4q | G4w
        """,
        chords: """
        G G G C C D D7 G \
        G G G C Am D7 D7 G \
        G G G G C G A7 D7 \
        G G G G C G D7 G
        """)

    /// Welsh, 1500s; English words 1862.
    public static let deckTheHalls = Jingle(
        title: "Deck the Halls", bpm: 132, beatsPerBar: 4,
        melody: """
        D5q. C5e B4q A4q | G4q A4q B4q G4q | A4e B4e C5e A4e B4q. A4e | G4q F#4q G4h | \
        D5q. C5e B4q A4q | G4q A4q B4q G4q | A4e B4e C5e A4e B4q. A4e | G4q F#4q G4h | \
        A4q. B4e C5q A4q | B4q. C5e D5q A4q | B4e C#5e D5q E5e F#5e G5q | F#5q E5q D5h | \
        D5q. C5e B4q A4q | G4q A4q B4q G4q | E5e E5e E5e E5e D5q. C5e | B4q A4q G4h
        """,
        chords: """
        G G D7/G D7/G G G D7/G D7/G \
        D G/D D/A7 D G G C/D7 G
        """)

    /// English West Country, 1500s.
    public static let weWishYou = Jingle(
        title: "We Wish You a Merry Christmas", bpm: 168, beatsPerBar: 3, pickup: 1,
        melody: """
        D4q | G4q G4e A4e G4e F#4e | E4q E4q E4q | A4q A4e B4e A4e G4e | F#4q D4q D4q | \
        B4q B4e C5e B4e A4e | G4q E4q D4e D4e | E4q A4q F#4q | G4h D4q | \
        G4q G4e A4e G4e F#4e | E4q E4q E4q | A4q A4e B4e A4e G4e | F#4q D4q D4q | \
        B4q B4e C5e B4e A4e | G4q E4q D4e D4e | E4q A4q F#4q | G4h D4q | \
        G4q G4q G4q | F#4h F#4q | G4q F#4q E4q | D4h A4q | \
        B4q A4q G4q | D5q D4q D4e D4e | E4q A4q F#4q | G4h.
        """,
        chords: """
        G C A7 D B7 Em C/D7 G \
        G C A7 D B7 Em C/D7 G \
        G D Em/A7 D G Em C/D7 G
        """)

    /// Franz Xaver Gruber, 1818.
    public static let silentNight = Jingle(
        title: "Silent Night", bpm: 84, beatsPerBar: 3,
        melody: """
        G4q. A4e G4q | E4h. | G4q. A4e G4q | E4h. | D5h D5q | B4h. | C5h C5q | G4h. | \
        A4h A4q | C5q. B4e A4q | G4q. A4e G4q | E4h. | A4h A4q | C5q. B4e A4q | G4q. A4e G4q | E4h. | \
        D5h D5q | F5q. D5e B4q | C5h. | E5h. | C5q. G4e E4q | G4q. F4e D4q | C4h. | rh.
        """,
        chords: """
        C C C C G7 G7 C C \
        F F C C F F C C \
        G7 G7 C C C G7 C C
        """)
}
