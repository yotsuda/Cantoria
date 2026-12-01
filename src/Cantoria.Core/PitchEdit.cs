// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Cantoria.DiffSinger;

namespace Cantoria;

/// <summary>
/// What an engine whose pitch curve Cantoria can rewrite before it is sung makes of a score's vibratos,
/// bends and expressions (VOICEVOX's query, NEUTRINO's .f0 file, Sinsy's lf0; docs/expressions-2026-11-29.md
/// §2): a frame's pitch moved by the vibrato and the bends (a kobushi among them, as
/// <see cref="Expressions.Resolve"/> makes it), and its loudness fading out a <see cref="Expressions.BreathOut"/>.
/// <para>Where the engine sings a frame with no pitch as breath (<c>unvoice</c>: Sinsy, whose hts_engine sings an
/// unvoiced frame on noise), a <see cref="Expressions.Whisper"/> and a breathOut's end are made unvoiced, and a
/// whisper quieter. Not the others (MEASURED 2026-12-01, a held か with its pitch 0): VOICEVOX sang a faint buzz
/// at 1.5 kHz and its overtones, and NEUTRINO went on singing the note (its strongest band the note's own,
/// 330 Hz). There a whisper is not sung, and a breathOut only fades.</para>
/// </summary>
public sealed class PitchEdit
{
    /// <summary>The expressions an engine that sings an unvoiced frame as breath sings through its pitch curve.</summary>
    public static readonly IReadOnlyList<string> Sung = [Expressions.Whisper, Expressions.BreathOut, Expressions.Kobushi];

    /// <summary>Those an engine that does not sings through its pitch curve and loudness (a breathOut fading).</summary>
    public static readonly IReadOnlyList<string> SungVoiced = [Expressions.BreathOut, Expressions.Kobushi];

    /// <summary>A whispered vowel's loudness against the voice's (it has no tone to carry it). Its consonant keeps its
    /// own: on Sinsy, the vowel at 0.6 left the weak k of か under its breath and か was heard as no か (owner's ear,
    /// 2026-12-01). The engine says which frames are a vowel made breath (<see cref="ScaleSamples"/>).</summary>
    public const double WhisperGain = 0.35;

    /// <summary>How far a breathOut's end fades: to this share of the voice at its end.</summary>
    public const double BreathOutFloor = 0.3;

    /// <summary>A breathOut is breath, no tone, from where it has risen this far.</summary>
    public const float BreathOutUnvoiced = 0.6f;

    private readonly float[] _semitones;
    private readonly float[]? _whisper;
    private readonly float[]? _breathOut;

    private PitchEdit(float[] semitones, float[]? whisper, float[]? breathOut)
    {
        _semitones = semitones;
        _whisper = whisper;
        _breathOut = breathOut;
    }

    /// <summary>The frames it covers.</summary>
    public int Frames => _semitones.Length;

    private bool _unvoice;

    /// <summary>
    /// The edit for <paramref name="frames"/> frames (frame i at <paramref name="startMs"/> + i ×
    /// <paramref name="frameMs"/>, on the clock of the notes' starts) of notes that went through
    /// <see cref="Expressions.Resolve"/>; null when they write nothing it changes. <paramref name="unvoice"/>: the
    /// engine sings an unvoiced frame as breath, so a whisper and a breathOut's end are made so.
    /// </summary>
    public static PitchEdit? Of(IReadOnlyList<SungNote> notes, int frames, double frameMs, double startMs, bool unvoice = true)
    {
        var vibratos = Vibrato.Of(notes);
        var bends = Bend.Of(notes);
        var whisper = unvoice ? Expressions.Frames(notes, Expressions.Whisper, frames, frameMs, startMs) : null;
        var breathOut = Expressions.Frames(notes, Expressions.BreathOut, frames, frameMs, startMs);
        if (vibratos.Count == 0 && bends.Count == 0 && whisper is null && breathOut is null)
        {
            return null;
        }
        var semitones = new float[frames];
        Vibrato.Apply(semitones, frameMs, startMs, vibratos);
        Bend.Apply(semitones, frameMs, startMs, bends);
        return new PitchEdit(semitones, whisper, breathOut) { _unvoice = unvoice };
    }

    /// <summary>Whether notes that went through <see cref="Expressions.Resolve"/> write anything an edit changes
    /// (for an engine that must stop before its pitch is sung to have it edited).</summary>
    public static bool Writes(IReadOnlyList<SungNote> notes)
        => notes.Any(n => n.Vibrato is > 0 || n.Bend is { Count: > 0 }
            || n.Expressions?.Contains(Expressions.Whisper) == true || n.Expressions?.Contains(Expressions.BreathOut) == true);

    /// <summary>How far frame <paramref name="i"/>'s pitch moves, in semitones.</summary>
    public float Semitones(int i) => i >= 0 && i < _semitones.Length ? _semitones[i] : 0;

    /// <summary>Whether frame <paramref name="i"/> is sung as breath, with no pitch.</summary>
    public bool Unvoiced(int i)
        => _unvoice && i >= 0 && i < _semitones.Length
            && (_whisper?[i] >= 0.5f || _breathOut?[i] >= BreathOutUnvoiced);

    /// <summary>What frame <paramref name="i"/>'s loudness is multiplied by; <paramref name="vowel"/>: whether it is a
    /// vowel, which a whisper makes quieter (its consonant keeps its loudness).</summary>
    public double Gain(int i, bool vowel = true)
    {
        if (i < 0 || i >= _semitones.Length)
        {
            return 1;
        }
        double w = vowel ? _whisper?[i] ?? 0 : 0, b = _breathOut?[i] ?? 0;
        return (1 - (1 - WhisperGain) * w) * (1 - (1 - BreathOutFloor) * b);
    }

    /// <summary>Frame <paramref name="i"/>'s pitch in Hz as sung: <paramref name="hz"/> (0 or less: unvoiced
    /// already) moved, or 0 where it is breath.</summary>
    public double Hz(int i, double hz) => hz <= 0 || Unvoiced(i) ? 0 : hz * Math.Pow(2, Semitones(i) / 12.0);

    /// <summary>Scales sung samples by the frames' gains (frames of <paramref name="frameMs"/> from
    /// <paramref name="startMs"/>, the first sample at <paramref name="firstSampleSeconds"/>), between one frame's
    /// and the next: for an engine whose loudness is set after it sings. <paramref name="vowel"/>: which frames are a
    /// vowel (a whisper quietens those only); null, all.</summary>
    public void ScaleSamples(float[] samples, int rate, double frameMs, double startMs, double firstSampleSeconds = 0, Func<int, bool>? vowel = null)
    {
        for (int s = 0; s < samples.Length; s++)
        {
            double ms = (firstSampleSeconds + (double)s / rate) * 1000;
            double at = (ms - startMs) / frameMs;
            int i = (int)Math.Floor(at);
            double x = at - i;
            double g = Gain(i, vowel?.Invoke(i) ?? true) * (1 - x) + Gain(i + 1, vowel?.Invoke(i + 1) ?? true) * x;
            if (g != 1)
            {
                samples[s] = (float)(samples[s] * g);
            }
        }
    }

    /// <summary>The starts (seconds) of the syllables written <see cref="Expressions.Crisp"/>, for an engine
    /// whose consonants' lengths Cantoria can set.</summary>
    public static List<double> CrispStarts(IReadOnlyList<SungNote> notes)
        => Expressions.Syllables(notes).Where(s => s.Words.Contains(Expressions.Crisp)).Select(s => s.Start).ToList();

    /// <summary>How much longer a crisp syllable's consonant is sung.</summary>
    public const double CrispStretch = 1.6;

    /// <summary>The shortest lengthening of a crisp consonant, in seconds.</summary>
    public const double CrispAtLeast = 0.03;
}
