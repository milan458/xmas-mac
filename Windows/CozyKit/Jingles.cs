// Twin of Sources/CozyKit/Jingles.swift
namespace CozyKit;

/// Christmas tunes for the music box. Every tune here is a traditional carol in the public domain
/// (the oldest from the 1500s, the newest from 1857); the arrangement is our own and the sound is
/// made in code, so there is no recording and nothing to license.
public readonly struct Jingle
{
    public enum Voice { melody, bass, chord }

    public record struct Note(int pitch, double beat, double beats, Voice voice)
    {
        /// MIDI note number (60 is middle C).
        public int pitch { get; set; } = pitch;
        /// Start, in beats from the beginning of the tune.
        public double beat { get; set; } = beat;
        /// Length in beats.
        public double beats { get; set; } = beats;
        public Voice voice { get; set; } = voice;
    }

    public string title { get; }
    public double bpm { get; }
    public int beatsPerBar { get; }
    /// Beats before the first full bar (the pickup).
    public double pickup { get; }
    /// Sleigh bells on the beat.
    public bool bells { get; }
    /// The melody as written, bars split by "|": each note a name, octave and length (`D5q.`), or
    /// a rest (`rh`). Lengths: w h q e s, a dot adds half.
    public string melody { get; }
    /// One chord per bar, matching the melody's full bars; "C/D7" splits a bar in two.
    public string chords { get; }

    public List<Note> notes => arrange(this);

    /// The tune's length in beats.
    public double lengthBeats
    {
        get
        {
            try { return parseMelody(melody).Sum(w => w.beats); }
            catch (ParseError) { return 0; }
        }
    }

    public double seconds => lengthBeats * 60 / bpm;

    // Swift puts `pickup` and `bells` before `melody`; C# needs defaults last, so call it with names.
    public Jingle(string title, double bpm, int beatsPerBar, string melody, string chords, double pickup = 0,
                  bool bells = false)
    {
        this.title = title;
        this.bpm = bpm;
        this.beatsPerBar = beatsPerBar;
        this.pickup = pickup;
        this.bells = bells;
        this.melody = melody;
        this.chords = chords;
    }

    // MARK: Parsing

    public sealed class ParseError(string token) : Exception($"Can't read \"{token}\"")
    {
        public string token { get; } = token;
    }

    /// One melody note or rest. A rest has no pitch.
    public record struct Written(int? pitch, double beats)
    {
        public int? pitch { get; set; } = pitch;
        public double beats { get; set; } = beats;
    }

    /// The bars of a melody, each a list of notes.
    public static List<List<Written>> parseBars(string melody) =>
        melody.Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(bar => bar.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(parseToken).ToList())
            .ToList();

    public static List<Written> parseMelody(string melody) => parseBars(melody).SelectMany(b => b).ToList();

    internal static Written parseToken(string token)
    {
        var chars = token.ToList();
        var dotted = false;
        if (chars.Count > 0 && chars[^1] == '.')
        {
            dotted = true;
            chars.RemoveAt(chars.Count - 1);
        }
        var lengths = new Dictionary<char, double> { ['w'] = 4, ['h'] = 2, ['q'] = 1, ['e'] = 0.5, ['s'] = 0.25 };
        if (chars.Count == 0) throw new ParseError(token);
        var lengthChar = chars[^1];
        chars.RemoveAt(chars.Count - 1);
        if (!lengths.TryGetValue(lengthChar, out var length)) throw new ParseError(token);
        var beats = dotted ? length * 1.5 : length;
        var name = new string(chars.ToArray());
        if (name == "r") return new Written(null, beats);
        if (pitch(name) is not { } p) throw new ParseError(token);
        return new Written(p, beats);
    }

    static readonly Dictionary<char, int> letters = new()
    {
        ['C'] = 0, ['D'] = 2, ['E'] = 4, ['F'] = 5, ['G'] = 7, ['A'] = 9, ['B'] = 11,
    };

    /// "C4" is 60, "F#4" 66, "Bb3" 58.
    public static int? pitch(string of)
    {
        var name = of;
        if (name.Length < 2) return null;
        var octaveChar = name[^1];
        if (!char.IsAsciiDigit(octaveChar)) return null;
        var octave = octaveChar - '0';
        if (!letters.TryGetValue(name[0], out var semitone)) return null;
        foreach (var accidental in name[1..^1])
        {
            switch (accidental)
            {
                case '#': semitone += 1; break;
                case 'b': semitone -= 1; break;
                default: return null;
            }
        }
        return 12 * (octave + 1) + semitone;
    }

    /// The notes of a chord symbol (G, Em, D7, A7, Bm, F#m7…) as pitch classes, root first.
    public static List<int>? chordTones(string symbol)
    {
        if (symbol.Length == 0 || !letters.TryGetValue(symbol[0], out var root)) return null;
        var rest = symbol[1..];
        if (rest.StartsWith('#')) { root += 1; rest = rest[1..]; }
        else if (rest.StartsWith('b')) { root -= 1; rest = rest[1..]; }
        int[] intervals;
        switch (rest)
        {
            case "": intervals = [0, 4, 7]; break;
            case "m": intervals = [0, 3, 7]; break;
            case "7": intervals = [0, 4, 7, 10]; break;
            case "m7": intervals = [0, 3, 7, 10]; break;
            case "maj7": intervals = [0, 4, 7, 11]; break;
            default: return null;
        }
        return intervals.Select(i => (root + i + 12) % 12).ToList();
    }

    // MARK: Arranging

    /// The melody, plus a bass on the strong beats and soft chord notes between, music-box style.
    internal static List<Note> arrange(Jingle jingle)
    {
        List<Written> written;
        try { written = parseMelody(jingle.melody); }
        catch (ParseError) { return []; }
        var notes = new List<Note>();
        var beat = 0.0;
        foreach (var w in written)
        {
            if (w.pitch is { } pitch) notes.Add(new Note(pitch, beat, w.beats, Voice.melody));
            beat += w.beats;
        }
        var total = beat;
        var perBar = jingle.beatsPerBar;
        var bars = jingle.chords.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < bars.Length; index++)
        {
            var barStart = jingle.pickup + index * perBar;
            var parts = bars[index].Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(chordTones).Where(t => t is not null).Select(t => t!).ToList();
            if (parts.Count == 0) continue;
            // A split bar changes chord halfway (on beat 3 of four, beat 3 of three).
            var change = parts.Count > 1 ? 2 : perBar;
            for (var b = 0; b < perBar; b++)
            {
                var at = barStart + b;
                if (!(at < total)) break;
                var tones = b < change ? parts[0] : parts[^1];
                if (b == 0 || b == change)
                {
                    notes.Add(new Note(bassPitch(tones[0]), at, 1.6, Voice.bass));
                }
                else if (perBar == 4 && b == 2)
                {
                    // The fifth on beat 3.
                    notes.Add(new Note(bassPitch(tones[2]), at, 1.6, Voice.bass));
                }
                else
                {
                    // The rest of the chord, between the bass and the tune.
                    foreach (var tone in tones.Skip(1))
                        notes.Add(new Note(55 + (tone + 5) % 12, at, 0.8, Voice.chord));
                }
            }
        }
        // Stable, like Swift's sort.
        return notes.OrderBy(n => n.beat).ToList();
    }

    /// A pitch class as a bass note between G2 and F#3 (low enough to be a bass, high enough for
    /// laptop speakers).
    internal static int bassPitch(int tone) => 48 + (tone >= 7 ? tone - 12 : tone);

    // Swift's multi-line strings end lines with `\` to join them; this does the same.
    static string continued(string s) => s.Replace("\\\r\n", "").Replace("\\\n", "");

    // MARK: The tunes

    /// James Lord Pierpont, 1857.
    public static readonly Jingle jingleBells = new(
        title: "Jingle Bells", bpm: 152, beatsPerBar: 4, bells: true,
        melody: continued("""
        D4q B4q A4q G4q | D4h. D4e D4e | D4q B4q A4q G4q | E4w | \
        E4q C5q B4q A4q | F#4w | D5q D5q C5q A4q | B4w | \
        D4q B4q A4q G4q | D4w | D4q B4q A4q G4q | E4h. E4q | \
        E4q C5q B4q A4q | D5q D5q D5q D5q | E5q D5q C5q A4q | G4h D5h | \
        B4q B4q B4h | B4q B4q B4h | B4q D5q G4q. A4e | B4w | \
        C5q C5q C5q. C5e | C5q B4q B4q B4e B4e | B4q A4q A4q B4q | A4h D5h | \
        B4q B4q B4h | B4q B4q B4h | B4q D5q G4q. A4e | B4w | \
        C5q C5q C5q. C5e | C5q B4q B4q B4e B4e | D5q D5q C5q A4q | G4w
        """),
        chords: continued("""
        G G G C C D D7 G \
        G G G C Am D7 D7 G \
        G G G G C G A7 D7 \
        G G G G C G D7 G
        """));

    /// Welsh, 1500s; English words 1862.
    public static readonly Jingle deckTheHalls = new(
        title: "Deck the Halls", bpm: 132, beatsPerBar: 4,
        melody: continued("""
        D5q. C5e B4q A4q | G4q A4q B4q G4q | A4e B4e C5e A4e B4q. A4e | G4q F#4q G4h | \
        D5q. C5e B4q A4q | G4q A4q B4q G4q | A4e B4e C5e A4e B4q. A4e | G4q F#4q G4h | \
        A4q. B4e C5q A4q | B4q. C5e D5q A4q | B4e C#5e D5q E5e F#5e G5q | F#5q E5q D5h | \
        D5q. C5e B4q A4q | G4q A4q B4q G4q | E5e E5e E5e E5e D5q. C5e | B4q A4q G4h
        """),
        chords: continued("""
        G G D7/G D7/G G G D7/G D7/G \
        D G/D D/A7 D G G C/D7 G
        """));

    /// English West Country, 1500s.
    public static readonly Jingle weWishYou = new(
        title: "We Wish You a Merry Christmas", bpm: 168, beatsPerBar: 3, pickup: 1,
        melody: continued("""
        D4q | G4q G4e A4e G4e F#4e | E4q E4q E4q | A4q A4e B4e A4e G4e | F#4q D4q D4q | \
        B4q B4e C5e B4e A4e | G4q E4q D4e D4e | E4q A4q F#4q | G4h D4q | \
        G4q G4e A4e G4e F#4e | E4q E4q E4q | A4q A4e B4e A4e G4e | F#4q D4q D4q | \
        B4q B4e C5e B4e A4e | G4q E4q D4e D4e | E4q A4q F#4q | G4h D4q | \
        G4q G4q G4q | F#4h F#4q | G4q F#4q E4q | D4h A4q | \
        B4q A4q G4q | D5q D4q D4e D4e | E4q A4q F#4q | G4h.
        """),
        chords: continued("""
        G C A7 D B7 Em C/D7 G \
        G C A7 D B7 Em C/D7 G \
        G D Em/A7 D G Em C/D7 G
        """));

    /// Franz Xaver Gruber, 1818.
    public static readonly Jingle silentNight = new(
        title: "Silent Night", bpm: 84, beatsPerBar: 3,
        melody: continued("""
        G4q. A4e G4q | E4h. | G4q. A4e G4q | E4h. | D5h D5q | B4h. | C5h C5q | G4h. | \
        A4h A4q | C5q. B4e A4q | G4q. A4e G4q | E4h. | A4h A4q | C5q. B4e A4q | G4q. A4e G4q | E4h. | \
        D5h D5q | F5q. D5e B4q | C5h. | E5h. | C5q. G4e E4q | G4q. F4e D4q | C4h. | rh.
        """),
        chords: continued("""
        C C C C G7 G7 C C \
        F F C C F F C C \
        G7 G7 C C C G7 C C
        """));

    // Declared after the tunes: C# runs static initialisers in order (Swift's are lazy).
    public static readonly IReadOnlyList<Jingle> all = [jingleBells, deckTheHalls, weWishYou, silentNight];
}
