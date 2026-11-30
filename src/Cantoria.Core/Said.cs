// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

namespace Cantoria;

/// <summary>
/// One thing a singer says of the score it was given, as data and as a sentence (Lily#'s request 3,
/// docs/repro/lilysharp-requests-2026-11-30-said-as-data.md): what <see cref="Kind"/> of thing,
/// the <see cref="Notes"/> it is about, the fields its kind has (<see cref="Fields"/>), and the
/// <see cref="Message"/> a person reads. Sung, a score's are the answer's <c>said</c>; not sung, the
/// first reason is its <c>problem</c> (<see cref="SingerException.Problem"/>).
/// </summary>
/// <param name="Kind">One of <see cref="SaidKind"/>: a name that, once given out, does not change.</param>
/// <param name="Message">The sentence, as the answer's <c>notes</c> and <c>error</c> have it.</param>
/// <param name="Notes">The notes it is about, by their place in the score's notes from 0 (the whole
/// score's, also where an engine sings it in phrases); all of them, never cut short. Empty where it is
/// about none.</param>
/// <param name="Fields">Its kind's fields in order (<c>word</c>, <c>name</c>, <c>value</c>, …): strings,
/// numbers or lists of strings. Empty where its kind has none.</param>
public sealed record Said(string Kind, string Message, IReadOnlyList<int> Notes, IReadOnlyList<(string Name, object Value)> Fields)
{
    /// <summary>A thing said of these notes, with these fields.</summary>
    public static Said Of(string kind, string message, IEnumerable<int>? notes = null, params (string Name, object? Value)[] fields)
        => new(kind, message, notes?.Distinct().Order().ToList() ?? [], fields.Where(f => f.Value is not null).Select(f => (f.Name, f.Value!)).ToList());

    /// <summary>The same said of a part of the score that starts at its note <paramref name="by"/>: its notes counted on.</summary>
    public Said Shifted(int by) => by == 0 || Notes.Count == 0 ? this : this with { Notes = Notes.Select(n => n + by).ToList() };

    /// <summary>A failure that is none of the kinds a caller tells apart: the sentence alone.</summary>
    public static Said Failed(string message) => Of(SaidKind.Failed, message);

    /// <summary>What tells two things said apart: the same thing said twice in one sing is said once.</summary>
    public string Key => $"{Kind}|{string.Join(',', Notes)}|{string.Join('|', Fields.Select(f => $"{f.Name}={Text(f.Value)}"))}|{Message}";

    private static string Text(object value) => value is IEnumerable<string> list ? string.Join(',', list) : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";

    /// <summary>As the answer writes it: <c>kind</c>, <c>notes</c> (where there are any), its fields, <c>message</c>.</summary>
    public Dictionary<string, object> ToJson()
    {
        var json = new Dictionary<string, object> { ["kind"] = Kind };
        if (Notes.Count > 0)
        {
            json["notes"] = Notes;
        }
        foreach (var (name, value) in Fields)
        {
            json[name] = value;
        }
        json["message"] = Message;
        return json;
    }
}

/// <summary>
/// The kinds of <see cref="Said"/>: names a caller tells things apart by, which once given out do not
/// change (a new one is added, and written here and in docs/design.md). A caller shows the message of a
/// kind it does not know.
/// </summary>
public static class SaidKind
{
    // ---- not sung: an answer's problem ----

    /// <summary>A note with neither a lyric nor a melisma. Fields: none.</summary>
    public const string NoLyric = "no-lyric";

    /// <summary>The score is not one that can be sung, otherwise (notes out of order or overlapping, a duration
    /// not positive, a pitch out of range, a bend point outside its note, a melisma first). Fields: none.</summary>
    public const string NotSound = "not-sound";

    /// <summary>The voice has no sound for a syllable: its dictionary's or its reading's phonemes, its written
    /// phonemes, or its voicebank's aliases. Fields: <c>phoneme</c> (the symbol the voice has not), <c>written</c>
    /// (the phonemes as written on the note, where they were written), <c>aliases</c> (an UTAU voicebank's tried).</summary>
    public const string NoSound = "no-sound";

    /// <summary>Lyrics the engine cannot read (NEUTRINO, Sinsy, VOICEVOX: kana only). Fields: none.</summary>
    public const string NotReadable = "not-readable";

    /// <summary>The voice does not sing the score's language. Fields: <c>language</c>, <c>sung</c> (the ones it sings).</summary>
    public const string Language = "language";

    /// <summary>The engine could not make a phrase (NEUTRINO's "Failed to load phrase data"). Fields: <c>engine</c>.</summary>
    public const string PhraseFailed = "phrase-failed";

    /// <summary>The engine's program did not start, or did not become ready. Fields: <c>engine</c>.</summary>
    public const string EngineNotStarted = "engine-not-started";

    /// <summary>The engine did not finish in the time given and was stopped. Fields: <c>engine</c>, <c>seconds</c>.</summary>
    public const string EngineTimeout = "engine-timeout";

    /// <summary><c>plan</c>: no voice is installed at all (the message says why each engine has none). Fields: none.</summary>
    public const string NoVoice = "no-voice";

    /// <summary><c>plan</c>: the voice it comes to is not installed. Fields: <c>voice</c>.</summary>
    public const string NotInstalled = "not-installed";

    /// <summary>A DiffSinger voice with no vocoder to sing with: it bundles none, and the one it names (or the
    /// vocoder folder set) is not found. Fields: <c>named</c> (the vocoder the voice names, where it names one).</summary>
    public const string NoVocoder = "no-vocoder";

    /// <summary>Any other failure: the voice's files, a model, the request. Fields: none; the message says.</summary>
    public const string Failed = "failed";

    // ---- sung: an answer's said ----

    /// <summary>Syllables not in the voice's dictionary, left silent while the rest is sung. Fields: none.</summary>
    public const string NotInDictionary = "not-in-dictionary";

    /// <summary>A setting the voice does not take; sung without it. Fields: <c>name</c>.</summary>
    public const string UnknownSetting = "unknown-setting";

    /// <summary>A setting's value out of its range (sung as <c>sungAs</c>), or of the wrong type (sung without it).
    /// Fields: <c>name</c>, <c>value</c>, <c>sungAs</c>.</summary>
    public const string SettingValue = "setting-value";

    /// <summary>A setting that is one value a phrase or a voice, written to change inside the music. Fields: <c>name</c>.</summary>
    public const string SettingPlace = "setting-place";

    /// <summary>An expression word Cantoria does not know; left out. Fields: <c>word</c>.</summary>
    public const string UnknownExpression = "unknown-expression";

    /// <summary>An expression word the voice does not sing; sung without it. Fields: <c>word</c>, <c>sung</c>.</summary>
    public const string UnsungExpression = "unsung-expression";

    /// <summary>Two words of one kind on a syllable; the last written is sung. Fields: <c>words</c>.</summary>
    public const string ExpressionConflict = "expression-conflict";

    /// <summary>A kobushi not sung. Fields: <c>reason</c>: <c>bend</c> (a bend is written) or <c>short</c> (the note is too short).</summary>
    public const string KobushiLeftOut = "kobushi-left-out";
}
