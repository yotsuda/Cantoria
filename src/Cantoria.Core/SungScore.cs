// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>
/// One sung note: where it sounds, how long, at what pitch, and the syllable it carries.
/// Times are seconds from the start of the score; the caller has already resolved tempo,
/// meter and repeats. A gap between notes is a rest.
/// </summary>
/// <param name="Start">Seconds from the score's start.</param>
/// <param name="Duration">Seconds the note sounds; positive.</param>
/// <param name="Pitch">MIDI note number (60 = C4); fractional values are allowed.</param>
/// <param name="Lyric">The syllable as pronounced, in the language's own script; null on a melisma note.</param>
/// <param name="Melisma">True when the note continues the previous syllable's vowel and carries no lyric.</param>
/// <param name="Breath">True when the singer breathes after this note (a phrase ends).</param>
/// <param name="Level">The note's loudness as a factor on the sung audio, 1 for as sung; null is 1.
/// The engines do not sing louder or softer for a marking, so it is applied to what they sang
/// (<see cref="SungLevels"/>); a voice that can also sings it as a pressed or a breathy voice
/// (<see cref="Cantoria.Dynamics"/>).</param>
/// <param name="LevelEnd">The factor at the note's end, for a swell across it; null is <see cref="Level"/>.</param>
/// <param name="Inhale">True when the singer takes an audible breath between this note and the next,
/// which follows closely (a breath mark), where a rest is only silence.</param>
/// <param name="Hyphen">True when the next syllable is of the same word (<c>Twin- kle</c>).</param>
/// <param name="Vibrato">A vibrato written on the note: how far the pitch swings each way, in cents;
/// null for none written (the voice's own, if it has one, is its own). A trial, sung by DiffSinger
/// voices only (<see cref="Cantoria.DiffSinger.Vibrato"/>); the other engines sing the note plain.</param>
/// <param name="Sing">Settings of how the voice sings that begin at this note and hold until the next
/// written for the same name (as a dynamic does): by the names the voice takes, a number, or
/// "default" to give the name back to the score's own value.</param>
/// <param name="SingTo">Settings ARRIVED at with this note: reached at its start, gliding from where
/// the value before was written.</param>
/// <param name="Curve">What <see cref="SingCurves.Resolve"/> made of the two for this note: each
/// name's value at the note's start and at its end. Not a caller's to write.</param>
/// <param name="VibratoRate">Its swings a second; null is <see cref="Cantoria.DiffSinger.Vibrato.DefaultRate"/>.</param>
/// <param name="Phonemes">What the note sings, in the voice's own phoneme symbols parted by spaces
/// (<c>"p a l"</c>), for what the dictionary or the reading rules get wrong; null to read the lyric.
/// The language prefix a voice may use (<c>ko/</c>) may be left out. It stands for this note only:
/// the notes around it are read as before (a Korean final carried into it still leaves the note
/// before). Sung by DiffSinger voices only; the other engines read the lyric.</param>
/// <param name="Bend">A pitch bend written on the note: points of (seconds from the note's start,
/// cents off its pitch), in time order; between them the pitch moves smoothly, before the first
/// and after the last it holds, outside the note it is nothing. <c>[(0, -200), (0.12, 0)]</c>
/// scoops up into the note; <c>[(0.6, 0), (1, -700)]</c> falls off a note of one second. A trial,
/// sung by DiffSinger voices only (<see cref="Cantoria.DiffSinger.Bend"/>).</param>
/// <param name="Expressions">Words of singing written on the note's syllable (<see cref="Cantoria.Expressions.All"/>:
/// <c>breathy</c>, <c>whisper</c>, <c>breathOut</c>, …), on the note with the lyric; they cover its
/// melisma notes too. A trial; an engine that does not sing a word says so (<see cref="ISingExpressions"/>).</param>
public sealed record SungNote(
    double Start,
    double Duration,
    double Pitch,
    string? Lyric = null,
    bool Melisma = false,
    bool Breath = false,
    double? Level = null,
    double? LevelEnd = null,
    bool Inhale = false,
    bool Hyphen = false,
    double? Vibrato = null,
    double? VibratoRate = null,
    IReadOnlyDictionary<string, SingValue>? Sing = null,
    IReadOnlyDictionary<string, SingValue>? SingTo = null,
    IReadOnlyDictionary<string, (double Start, double End)>? Curve = null,
    string? Phonemes = null,
    IReadOnlyList<(double At, double Cents)>? Bend = null,
    IReadOnlyList<string>? Expressions = null)
{
    /// <summary>Seconds at which the note ends.</summary>
    public double End => Start + Duration;
}

/// <summary>
/// What a singer is asked to sing: the notes in time order, the language the lyrics are
/// written in, and the sample rate wanted back.
/// </summary>
/// <param name="Notes">Notes in ascending <see cref="SungNote.Start"/>, non-overlapping.</param>
/// <param name="Language">A BCP-47 language tag, e.g. "ja".</param>
/// <param name="SampleRate">Samples per second of the audio wanted, e.g. 44100.</param>
/// <param name="Sing">How the voice sings the whole score, by the names the voice takes
/// (<see cref="ISingParameters"/>): what its writer set, nothing for what was left to the voice.</param>
public sealed record SungScore(
    IReadOnlyList<SungNote> Notes,
    string Language = "ja",
    int SampleRate = 44100,
    IReadOnlyDictionary<string, SingValue>? Sing = null)
{
    /// <summary>Seconds at which the last note ends; 0 for an empty score.</summary>
    public double End => Notes.Count == 0 ? 0 : Notes[^1].End;

    /// <summary>An overlap shorter than this is a caller's rounding, not music (<see cref="Tidy"/>).</summary>
    public const double RoundingOverlap = 0.001;

    /// <summary>
    /// The score with a caller's rounding taken out: where a note starts less than
    /// <see cref="RoundingOverlap"/> before the note before it ends, that earlier note is cut to
    /// end where this one starts — the notes touched in the caller's music, and its start and
    /// duration were rounded apart (sixteenths at 132 to the quarter are repeating decimals; Lily#
    /// session 1144, owner's report "note 23 at 6.591 s starts before note 22 ends (6.591 s)"). A
    /// longer overlap is left for <see cref="Validate"/> to report. The same score when nothing
    /// needed cutting.
    /// </summary>
    public SungScore Tidy()
    {
        List<SungNote>? notes = null;
        for (int i = 1; i < Notes.Count; i++)
        {
            var prev = (notes ?? Notes)[i - 1];
            double overlap = prev.End - Notes[i].Start;
            if (overlap <= 0 || overlap >= RoundingOverlap)
            {
                continue;
            }
            notes ??= Notes.ToList();
            double duration = Math.Max(RoundingOverlap, Notes[i].Start - prev.Start);
            // A bend point at the note's written end (a fall, a glissando) stays inside it.
            var bend = prev.Bend?.Select(p => (Math.Min(p.At, duration), p.Cents)).ToList();
            notes[i - 1] = prev with { Duration = duration, Bend = bend };
        }
        return notes is null ? this : this with { Notes = notes };
    }

    /// <summary>
    /// The score's problems, in order, as messages a caller can show; empty when it is sound.
    /// Checked: notes in time order and not overlapping, durations positive, pitches in MIDI
    /// range, a lyric on every note that is not a melisma, and no melisma on the first note.
    /// </summary>
    public IReadOnlyList<string> Validate() => Problems().Select(p => p.Message).ToList();

    /// <summary>
    /// The score's problems as <see cref="Validate"/> says them, each as data: a note with no lyric
    /// (<see cref="SaidKind.NoLyric"/>), anything else (<see cref="SaidKind.NotSound"/>), with its note.
    /// </summary>
    public IReadOnlyList<Said> Problems()
    {
        var problems = new List<Said>();
        if (SampleRate < 8000)
        {
            problems.Add(Said.Of(SaidKind.NotSound, $"sampleRate {SampleRate} is below 8000"));
        }
        for (int i = 0; i < Notes.Count; i++)
        {
            var n = Notes[i];
            string at = $"note {i} at {n.Start:0.###} s";
            void Add(string message, string kind = SaidKind.NotSound) => problems.Add(Said.Of(kind, $"{at}: {message}", [i]));
            if (n.Duration <= 0)
            {
                Add($"duration {n.Duration:0.###} is not positive");
            }
            if (n.Pitch < 0 || n.Pitch > 127)
            {
                Add($"pitch {n.Pitch} is outside 0..127");
            }
            if (i > 0 && n.Start < Notes[i - 1].End - 1e-9)
            {
                Add($"starts before note {i - 1} ends ({Notes[i - 1].End:0.###} s)");
            }
            if (n.Bend is { } bend)
            {
                for (int k = 0; k < bend.Count; k++)
                {
                    var (bendAt, cents) = bend[k];
                    if (!double.IsFinite(bendAt) || !double.IsFinite(cents))
                    {
                        Add($"bend point {k} is not a number");
                    }
                    else if (bendAt < 0 || bendAt > n.Duration + 1e-9)
                    {
                        Add($"bend point {k} at {bendAt:0.###} s is outside the note (0 to {n.Duration:0.###} s)");
                    }
                    else if (k > 0 && bendAt < bend[k - 1].At)
                    {
                        Add($"bend point {k} at {bendAt:0.###} s comes before point {k - 1}");
                    }
                }
            }
            if (n.Melisma)
            {
                if (i == 0)
                {
                    Add("the first note cannot be a melisma");
                }
                if (!string.IsNullOrEmpty(n.Lyric))
                {
                    Add($"a melisma note carries no lyric (has \"{n.Lyric}\")");
                }
                if (n.Phonemes is not null)
                {
                    Add($"a melisma note carries no phonemes (has \"{n.Phonemes}\")");
                }
            }
            else if (string.IsNullOrWhiteSpace(n.Lyric))
            {
                Add("no lyric (write one, or mark the note melisma)", SaidKind.NoLyric);
            }
        }
        return problems;
    }

    /// <summary>
    /// Throws, where the score has problems (<see cref="Problems"/>), what a singer says of a score it
    /// cannot sing: "the score is not sound: " and every problem, as the problem of the first one's kind
    /// with all the notes of that kind.
    /// </summary>
    /// <exception cref="SingerException">The score is not sound.</exception>
    public void ThrowIfNotSound()
    {
        var problems = Problems();
        if (problems.Count == 0)
        {
            return;
        }
        string kind = problems[0].Kind;
        throw new SingerException(Said.Of(kind, "the score is not sound: " + string.Join("; ", problems.Select(p => p.Message)),
            problems.Where(p => p.Kind == kind).SelectMany(p => p.Notes)));
    }
}
