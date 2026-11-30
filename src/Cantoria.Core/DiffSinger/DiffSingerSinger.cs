// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.
//
// The pipeline — words to phonemes, the duration model's timing aligned to the notes, the pitch
// and variance predictors, the acoustic model, the vocoder — follows OpenUtau's
// OpenUtau.Core/DiffSinger (DiffSingerBasePhonemizer.cs, DiffSingerPitch.cs, DiffSingerVariance.cs,
// DiffSingerRenderer.cs; MIT License, Copyright (c) 2019 Stakira); see THIRD-PARTY-NOTICES.md.

using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using static Cantoria.DiffSinger.DsMath;

namespace Cantoria.DiffSinger;

/// <summary>
/// Sings through a DiffSinger voice in the OpenUtau format, in this process over ONNX Runtime.
/// The models stay loaded for this object's life (the first render pays for loading them).
/// </summary>
public sealed class DiffSingerSinger : ISinger, ISingParameters, ISingExpressions, ISingDynamics, IDisposable
{
    private const int HeadFrames = 8;
    private const int TailFrames = 8;
    private const double LeadPaddingMs = 500;   // room before a phrase's first note for its consonants

    /// <summary>A rest at least this long (seconds) ends a phrase: shorter, the next consonant reaches into it.</summary>
    private const double RestBetweenPhrases = 0.3;

    /// <summary>The longest one run of the models (seconds). DirectML sang 90 s and failed at 140 s,
    /// on the pitch model's stack first and on the acoustic model's GRU (80070057) after that.</summary>
    private const double LongestPhrase = 60;

    private const double BreathMinMs = 150;     // a shorter gap takes no breath
    private const double BreathMaxMs = 400;
    private const double BreathClearMs = 20;    // kept clear between a breath and what follows it
    private const double ConsonantRoomMs = 150; // of the rest after a phrase, left to the next phrase's consonants

    /// <summary>What the phrases cost: 4 bytes a sample, 256 MiB a voice, about 24 minutes of singing.</summary>
    private const int PhrasesKept = 64 * 1024 * 1024;

    private readonly DiffSingerVoice _voice;
    private readonly PhraseCache _phrases;      // used under _oneAtATime
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private bool _disposed;

    /// <exception cref="ArgumentException">The options name no usable voice (the message lists the problems).</exception>
    public DiffSingerSinger(DiffSingerOptions options)
    {
        _voice = new DiffSingerVoice(options);
        _phrases = new PhraseCache(PhrasesKept, options.PhraseFolder is { } folder ? new PhraseDisk(folder, $"diffsinger/{options.Name}@{options.Steps}") : null);
    }

    public string Name => $"diffsinger/{_voice.Options.Name}";

    /// <summary>
    /// The settings this voice takes: what its acoustic model was trained to be told. Each is the
    /// model's own input, by the model's own name. The four the variance model predicts (energy,
    /// breathiness, voicing, tension) are written as an OFFSET on what it predicts - the voice's
    /// own expression stays under the setting, which moves it and does not flatten it; gender
    /// and velocity are the inputs themselves, where the voice was trained with them.
    /// </summary>
    public IReadOnlyList<SingParameter> Parameters
    {
        get
        {
            var acoustic = _voice.Acoustic;
            var list = new List<SingParameter>();
            if (acoustic.UseBreathinessEmbed) { list.Add(new("breathiness", SingScope.Curve, "How much breath is in the voice: added to what the voice does by itself", -12, 12, 0, "dB")); }
            if (acoustic.UseTensionEmbed) { list.Add(new("tension", SingScope.Curve, "How pressed the voice is, from soft to strained: added to what the voice does by itself", -10, 10, 0)); }
            if (acoustic.UseEnergyEmbed) { list.Add(new("energy", SingScope.Curve, "How loud the voice sings (not how loud it is played): added to what the voice does by itself", -12, 12, 0, "dB")); }
            if (acoustic.UseVoicingEmbed) { list.Add(new("voicing", SingScope.Curve, "How much of the voice is tone and not breath: added to what the voice does by itself", -12, 12, 0, "dB")); }
            if (acoustic.UseKeyShiftEmbed) { list.Add(new("gender", SingScope.Curve, "The size of the voice: the model's own input, as it was trained", -1, 1, 0)); }
            if (acoustic.UseSpeedEmbed) { list.Add(new("velocity", SingScope.Curve, "How fast the consonants are spoken: 1 as trained", 0.5, 2, 1)); }
            return list;
        }
    }

    /// <summary>
    /// The expressions this voice sings (Expressions.cs), by what its acoustic model was trained
    /// to be told: breath by its breathiness (else its voicing), a whisper and a breath out by its
    /// voicing, tension by its tension, colour by its gender (key shift), a crisp consonant by its
    /// velocity; a kobushi is a bend, which every voice sings.
    /// </summary>
    public IReadOnlyList<string> SungExpressions
    {
        get
        {
            var a = _voice.Acoustic;
            return Expressions.All.Where(w => w switch
            {
                Expressions.Breathy => a.UseBreathinessEmbed || a.UseVoicingEmbed,
                Expressions.Whisper or Expressions.BreathOut => a.UseVoicingEmbed,
                Expressions.Tense or Expressions.Relaxed => a.UseTensionEmbed,
                Expressions.Dark or Expressions.Bright => a.UseKeyShiftEmbed,
                Expressions.Crisp => a.UseSpeedEmbed,
                _ => true,
            }).ToList();
        }
    }

    // How much each expression moves what the voice is told, at its fullest (a trial, 2026-11-29:
    // to be set by ear). The variance curves are dB offsets on the voice's own; gender and
    // velocity the model's own inputs.
    private const float BreathyDb = 12, BreathyByVoicingDb = -8, WhisperVoicingDb = -40, WhisperBreathDb = 20,
        BreathOutVoicingDb = -30, BreathOutBreathDb = 10, TensionStep = 5, ColourStep = 0.35f, CrispVelocity = 0.65f;

    // How much the dynamics move it, at ff (loud) and at pp (soft) (a trial, 2026-11-30: to be set by
    // ear with the expressions above). Only the inputs a voice was trained on are moved: Nishiren
    // all but energy, Chiaki tension and breath, Qixuan breath and voicing, TIGER none.
    private const float LoudTension = 4, SoftTension = -3, LoudBreathDb = -4, SoftBreathDb = 8,
        LoudVoicingDb = 2, SoftVoicingDb = -3, LoudEnergyDb = 4, SoftEnergyDb = -4, TensionMost = 6;

    /// <summary>What the expressions the notes write add to a curve the acoustic model is told, a frame
    /// (gender, the variance curves) — or, for velocity, the factor on it; null when none touches it.</summary>
    private float[]? ExpressionRow(string name, IReadOnlyList<SungNote> notes, int frames, double frameMs, double startMs)
    {
        float[]? Of(string word) => Expressions.Frames(notes, word, frames, frameMs, startMs);
        var parts = new List<(float[] Amount, float By)>();
        void Add(string word, float by)
        {
            if (Of(word) is { } amount)
            {
                parts.Add((amount, by));
            }
        }
        var a = _voice.Acoustic;
        switch (name)
        {
            case "breathiness":
                Add(Expressions.Breathy, BreathyDb);
                Add(Expressions.Whisper, WhisperBreathDb);
                Add(Expressions.BreathOut, BreathOutBreathDb);
                break;
            case "voicing":
                // Breath is more breath and a little less tone (more breath alone was hardly heard on
                // Nishiren, 2026-11-29); a voice with no breathiness has only the voicing to move.
                Add(Expressions.Breathy, a.UseBreathinessEmbed ? BreathyByVoicingDb / 2 : BreathyByVoicingDb);
                Add(Expressions.Whisper, WhisperVoicingDb);
                Add(Expressions.BreathOut, BreathOutVoicingDb);
                break;
            case "tension":
                Add(Expressions.Tense, TensionStep);
                Add(Expressions.Relaxed, -TensionStep);
                break;
            case "gender":
                Add(Expressions.Bright, ColourStep);
                Add(Expressions.Dark, -ColourStep);
                break;
            case "velocity":
                if (Of(Expressions.Crisp) is { } crisp)
                {
                    return crisp.Select(c => 1 - (1 - CrispVelocity) * c).ToArray();
                }
                return null;
        }
        // The dynamics move the voice too (Dynamics.cs): forte presses it and takes breath out, piano
        // loosens it and lets breath in.
        var (loudBy, softBy) = name switch
        {
            "tension" => (LoudTension, SoftTension),
            "breathiness" => (LoudBreathDb, SoftBreathDb),
            "voicing" => (LoudVoicingDb, SoftVoicingDb),
            "energy" => (LoudEnergyDb, SoftEnergyDb),
            _ => (0f, 0f),
        };
        if ((loudBy != 0 || softBy != 0) && Dynamics.Frames(notes, frames, frameMs, startMs) is { } dynamic)
        {
            parts.Add((dynamic.Select(Dynamics.Loud).ToArray(), loudBy));
            parts.Add((dynamic.Select(Dynamics.Soft).ToArray(), softBy));
        }
        if (parts.Count == 0)
        {
            return null;
        }
        var row = new float[frames];
        foreach (var (amount, by) in parts)
        {
            for (int i = 0; i < frames; i++)
            {
                row[i] += amount[i] * by;
            }
        }
        if (name == "tension")
        {
            // Chiaki sang tension +5 (tense) well and broke down at +9 (tense at ff), some 10 dB
            // quieter and rasping (2026-11-30): the two together go no further than this.
            for (int i = 0; i < frames; i++)
            {
                row[i] = Math.Clamp(row[i], -TensionMost, TensionMost);
            }
        }
        return row;
    }

    /// <summary>The voice this singer sings with.</summary>
    public DiffSingerVoice Voice => _voice;

    /// <summary>What the last render said: the provider, the syllables with no entry, the stages' seconds.</summary>
    public string LastLog { get; private set; } = "";

    /// <summary>Where the models run — <c>DirectML</c> or <c>CPU</c> once the first model is open
    /// (<see cref="DiffSingerVoice.Provider"/>).</summary>
    public string Provider => _voice.Provider;

    public Task<SungAudio> SingAsync(SungScore score, CancellationToken ct = default) => SingAsync(score, _voice.Options.Speaker, ct);

    /// <summary>Sings the score as one of the voice's speakers.</summary>
    public async Task<SungAudio> SingAsync(SungScore score, string? speaker, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        score.ThrowIfNotSound();
        await _oneAtATime.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => { _voice.UseSpeaker(speaker); return Render(score, speaker, ct); }, ct).ConfigureAwait(false);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    private sealed class Word
    {
        public Word(SungNote first, List<string> phonemes, int index = -1) { Notes = [first]; Phonemes = phonemes; Index = index; }
        /// <summary>Where its first note is among the score's notes, from 0 (as SungScore.Validate counts them).</summary>
        public int Index { get; }
        public List<SungNote> Notes { get; }
        public List<string> Phonemes { get; }
        public double StartMs => Notes[0].Start * 1000;
        public double EndMs => Notes[^1].End * 1000;
        public int Tone => (int)Math.Round(Notes[0].Pitch);
    }

    private sealed record Phone(string Symbol, double StartMs, double EndMs);

    private SungAudio Render(SungScore score, string? speaker, CancellationToken ct)
    {
        var log = new System.Text.StringBuilder();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var voice = _voice;
        // The settings written inside the music, each note given what its frames are to be told
        // (SingCurves): done on the whole score, before it is cut - a value held from one phrase
        // into the next is the next one's too.
        score = SingCurves.Resolve(score, Parameters, Name);
        // The expressions written on lyrics (Expressions.cs): what this voice cannot sing said, the
        // rest laid on each syllable's notes, a kobushi made a bend.
        Expressions.TellUnsung(score.Notes, SungExpressions, Name);
        score = Expressions.Resolve(score, Name);
        string language = score.Language.Split('-')[0];
        if (language is not ("ja" or "en" or "zh" or "ko"))
        {
            throw new SingerException(Said.Of(SaidKind.Language, $"{Name} cannot sing {score.Language} yet (it reads Japanese, English, Chinese and Korean)",
                null, ("language", score.Language), ("sung", new[] { "ja", "en", "zh", "ko" })));
        }
        voice.UseLanguage(language);
        var dur = voice.Dur;
        var notes = score.Notes;
        var english = language == "en"
            ? EnglishPhonemizer.Syllables(notes.Where(n => !n.Melisma).Select(n => (n.Lyric!, n.Hyphen)).ToList(), dur.Dictionary, dur.Symbol)
            : null;
        // Chinese: each character read by the word it stands in, across the notes. Korean: a final
        // consonant carried on to the next note sung on from it. A note's hyphen may stand on its
        // last melisma note, and the word ends there.
        var sungNotes = notes.Select((n, i) =>
        {
            int last = i;
            while (last + 1 < notes.Count && notes[last + 1].Melisma)
            {
                last++;
            }
            bool sungOn = notes.Skip(i).Take(last - i + 1).Any(m => m.Hyphen)
                || (language == "ko" && last + 1 < notes.Count && KoreanPhonemizer.SungOn(notes[last], notes[last + 1]));
            return (Note: n, SungOn: sungOn);
        }).Where(s => !s.Note.Melisma).ToList();
        var chinese = language == "zh" ? ChinesePhonemizer.Read(sungNotes.Select(s => s.Note.Lyric).ToList()) : null;
        var korean = language == "ko"
            ? KoreanPhonemizer.Carry(sungNotes.Select(s => (s.Note.Lyric!, s.SungOn)).ToList(), g => dur.Dictionary.Spell(g, dur.Symbol) is not null)
            : null;
        int syllable = 0;

        // ---- words: a note with words, and the melisma notes that carry its vowel on ----
        var words = new List<Word>();
        var unknown = new List<string>();
        var notSung = new List<(int Note, double Start, string Lyric)>();
        var guessed = new List<string>();
        var writtenWords = new List<(int Note, double Start, string Lyric, string Written, IReadOnlyList<string> Phonemes)>();
        for (int i = 0; i < notes.Count; i++)
        {
            var n = notes[i];
            if (n.Melisma)
            {
                words[^1].Notes.Add(n);
                continue;
            }
            List<string> phonemes;
            if (n.Phonemes is { } written)
            {
                // Written on the note: sung as written, the symbols as the duration model spells them.
                syllable++;
                phonemes = [.. written.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => dur.Symbol(p) ?? p)];
                writtenWords.Add((i, n.Start, n.Lyric ?? "", written, phonemes));
            }
            else if (english is not null)
            {
                var sung = english[syllable++];
                if (sung.Phonemes.Count == 0 && !sung.Missing && words.Count > 0)
                {
                    words[^1].Notes.Add(n);     // a word with fewer vowels than notes: this one holds the last
                    continue;
                }
                phonemes = sung.Phonemes;
                if (sung.Guessed)
                {
                    guessed.Add(n.Lyric!);
                }
                if (sung.Missing)
                {
                    unknown.Add(n.Lyric!);
                    notSung.Add((i, n.Start, n.Lyric!));
                }
            }
            else
            {
                var missing = new List<string>();
                phonemes = language switch
                {
                    "zh" => ChinesePhonemizer.Phonemes(n.Lyric!, dur.Dictionary, dur.Symbol, missing, chinese![syllable]),
                    "ko" => KoreanPhonemizer.Phonemes(korean![syllable], dur.Dictionary, dur.Symbol, missing),
                    _ => KanaPhonemizer.Phonemes(n.Lyric!, dur.Dictionary, dur.Symbol, missing),
                };
                syllable++;
                if (missing.Count > 0)
                {
                    unknown.Add($"{n.Lyric} ({string.Join(" ", missing)})");
                    notSung.Add((i, n.Start, n.Lyric!));
                }
            }
            if (phonemes.Count == 0)
            {
                phonemes.Add("SP");
            }
            words.Add(new Word(n, phonemes, i));
        }
        if (guessed.Count > 0)
        {
            log.AppendLine($"not in {dur.DictionaryFile}, read as the CMU dictionary lists them or from their spelling: {string.Join(", ", guessed.Distinct())}");
        }
        if (unknown.Count > 0)
        {
            if (unknown.Count == words.Count)
            {
                throw new SingerException(Said.Of(SaidKind.NotInDictionary,
                    $"no syllable of the score is in the voice's {dur.DictionaryFile}: {string.Join(", ", unknown.Take(5))}{(unknown.Count > 5 ? ", …" : "")}",
                    notSung.Select(s => s.Note)));
            }
            log.AppendLine($"not in {dur.DictionaryFile}, sung as silence: {string.Join(", ", unknown)}");
            // Said to whoever wrote the score, not only logged (owner's report 2026-11-19, Lily#'s
            // Moon-on-the-River.lys: TIGER's Chinese dictionary has no "an", 岸 was a silent note,
            // and nothing anywhere said so).
            SingReport.Say(NotInDictionary(Name, dur.DictionaryFile, notSung));
        }
        // A syllable the dictionary spells in a phoneme one of the voice's models was not taught
        // (owner's report 2026-11-19: TIGER's dictionary gives 思 as "s iz", and its pitch model's
        // list has no "iz" - the song failed two minutes in on `the phoneme "iz" is not in …`,
        // which named no word): found here, before a phrase is sung, and said by its syllable.
        var acousticModel = voice.Acoustic;
        var models = new List<(string Model, string File, Func<string, bool> Knows)>();
        if (voice.Pitch is { } pitchModel)
        {
            models.Add(("pitch", Path.GetFullPath(Path.Combine(pitchModel.Dir, pitchModel.Config.Phonemes)), s => pitchModel.Symbol(s) is not null));
        }
        if (voice.Variance is { } varianceModel
            && (acousticModel.UseEnergyEmbed || acousticModel.UseBreathinessEmbed || acousticModel.UseVoicingEmbed || acousticModel.UseTensionEmbed))
        {
            models.Add(("variance", Path.GetFullPath(Path.Combine(varianceModel.Dir, varianceModel.Config.Phonemes)), s => varianceModel.Symbol(s) is not null));
        }
        models.Add(("acoustic", acousticModel.Phonemes, s => voice.AcousticSymbol(s) is not null));
        if (NotAPhoneme(Name, writtenWords,
                [("duration", Path.GetFullPath(Path.Combine(dur.Dir, dur.Config.Phonemes)), s => dur.Symbol(s) is not null), .. models]) is { } notAPhoneme)
        {
            throw new SingerException(notAPhoneme);
        }
        if (NoSoundFor(Name, words.Select(w => (w.Index, w.Notes[0].Start, w.Notes[0].Lyric ?? "", (IReadOnlyList<string>)w.Phonemes)).ToList(), models) is { } noSound)
        {
            throw new SingerException(noSound);
        }

        // ---- the phrases: each sung from its own time 0, once, and laid at its place in the score ----
        var cuts = PhraseCut.Split(words.Select(w => (w.StartMs / 1000, w.EndMs / 1000)).ToList(), RestBetweenPhrases, LongestPhrase);
        int rate = voice.Vocoder.SampleRate;
        // How the score asks to be sung, among what this voice takes (SingSettings): what it does
        // not take is said to the caller and left out. In every phrase's key, so a phrase sung
        // with a setting is not the one kept without.
        var sing = SingSettings.Numbers(score.Sing, Parameters, Name);
        string[] singKey = SingSettings.KeyOf(sing) is { Length: > 0 } settings ? [settings] : [];
        if (sing.Count > 0)
        {
            log.AppendLine("settings: " + string.Join(", ", sing.Select(p => $"{p.Key} {p.Value:0.###}")));
        }
        // Every phrase is looked up first, so that what there is to sing ANEW is known before the
        // first is sung (SingReport): the phrases kept from before are held here meanwhile.
        // A phrase the score has twice is sung once: its second place waits for the first (Again).
        var asked = new List<(double Start, double Seconds, List<Word> Words, double? BreathRoom, PhraseKey Key, SungPhrase? Kept, bool Again)>();
        var freshKeys = new List<PhraseKey>();
        foreach (var (first, count) in cuts)
        {
            double startSeconds = words[first].Notes[0].Start;
            var phrase = words.GetRange(first, count).Select(w => Shifted(w, startSeconds)).ToList();
            double? breathRoom = first + count < words.Count ? EndBreathRoom(words[first + count - 1], words[first + count]) : null;
            var key = new PhraseKey(speaker, language,
                [.. phrase.Select(w => $"{string.Join(' ', w.Phonemes)}|{w.Notes.Count}{Vibrato.KeyOf(w.Notes)}{Bend.KeyOf(w.Notes)}{SingCurves.KeyOf(w.Notes)}{Expressions.KeyOf(w.Notes)}{Dynamics.KeyOf(w.Notes)}"), .. singKey],
                phrase.SelectMany(w => w.Notes).Select(n => new PhraseNote(n.Start, n.Duration, n.Pitch, n.Breath)).ToList(),
                breathRoom);
            var kept = _phrases.TryGet(key, out var found) ? found : null;
            bool again = kept is null && freshKeys.Any(k => k.SameAs(key));
            if (kept is null && !again)
            {
                freshKeys.Add(key);
            }
            asked.Add((startSeconds, words[first + count - 1].EndMs / 1000 - startSeconds, phrase, breathRoom, key, kept, again));
        }
        double toSing = asked.Where(a => a.Kept is null && !a.Again).Sum(a => a.Seconds), done = 0;
        SingReport.Tell(toSing, 0);

        var placed = new List<(double Seconds, SungPhrase Phrase)>();
        int fresh = 0;
        foreach (var (startSeconds, seconds, phrase, breathRoom, key, kept, again) in asked)
        {
            ct.ThrowIfCancellationRequested();
            var sung = kept ?? (again && _phrases.TryGet(key, out var first) ? first : null);
            if (sung is null)
            {
                sung = SingPhrase(phrase, breathRoom, log, sing);
                _phrases.Add(key, sung);
                fresh++;
                done = Math.Min(toSing, done + seconds);
                SingReport.Tell(toSing, done);
            }
            placed.Add((startSeconds, sung));
        }
        log.AppendLine($"phrases: {cuts.Count}, {fresh} sung, {cuts.Count - fresh} kept from before");
        log.AppendLine($"provider: {voice.Provider}" + (voice.ProviderNote is { } note ? $" ({note})" : ""));
        LastLog = log.ToString();
        return new SungAudio(SungPhrase.Lay(placed, rate), rate);
    }

    /// <summary>
    /// What is said of the syllables the voice's dictionary has no entry for, which it leaves
    /// silent while it sings the rest: each with its note (counted from 0, as
    /// <see cref="SungScore.Validate"/> counts) and time, the first twelve in the sentence, all of
    /// them in its notes. ⚠️ Lily# reads `does not sing` and every `"…" (note N at` out of the
    /// sentence to warn on those notes (its singerCore.ts and Audio.SingerFailure) until it reads
    /// the kind (request 3): keep those words till then.
    /// </summary>
    public static Said NotInDictionary(string voice, string dictionaryFile, IReadOnlyList<(int Note, double Start, string Lyric)> syllables)
    {
        string listed = string.Join(", ", syllables.Take(12).Select(s =>
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"\"{s.Lyric}\" (note {s.Note} at {s.Start:0.###} s)")));
        return Said.Of(SaidKind.NotInDictionary, $"{voice} does not sing {listed}{(syllables.Count > 12 ? ", …" : "")}: "
            + (syllables.Count == 1 ? "the syllable is" : "these syllables are")
            + $" not in its dictionary ({Path.GetFileName(dictionaryFile)}), and "
            + (syllables.Count == 1 ? "its note is" : "their notes are")
            + " silent. Write other words there, or take another voice", syllables.Select(s => s.Note));
    }

    /// <summary>
    /// The first note whose written phonemes (<see cref="SungNote.Phonemes"/>) hold a symbol one of
    /// the voice's models does not know, said as <see cref="NoSoundFor"/> says it (Lily# reads the
    /// same words to point at the note), with what was written (<c>written</c>); null when all are known.
    /// </summary>
    public static Said? NotAPhoneme(string voice, IReadOnlyList<(int Note, double Start, string Lyric, string Written, IReadOnlyList<string> Phonemes)> words,
        IReadOnlyList<(string Model, string File, Func<string, bool> Knows)> models)
    {
        foreach (var w in words)
        {
            foreach (var (model, file, knows) in models)
            {
                if (w.Phonemes.FirstOrDefault(p => !knows(p)) is { } phoneme)
                {
                    return Said.Of(SaidKind.NoSound, string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"{voice} has no sound for \"{w.Lyric}\" (note {w.Note} at {w.Start:0.###} s): its phonemes are written \"{w.Written}\", and its {model} model has no phoneme \"{phoneme}\" ({file})"),
                        [w.Note], ("phoneme", phoneme), ("written", w.Written));
                }
            }
        }
        return null;
    }

    /// <summary>
    /// The syllables the voice has no sound for: a phoneme of theirs is in none of a model's list
    /// (<paramref name="models"/>: the model's name, its phoneme file, whether it knows a symbol).
    /// Null when every syllable can be sung. The sentence names the first such syllable, its note
    /// (counted from 0, as <see cref="SungScore.Validate"/> counts) and time, the model and the
    /// phoneme, then the others; its notes are all of them, its <c>phoneme</c> the first's. ⚠️ Lily#
    /// reads `has no sound for "…" (note N` out of the sentence to point at the note (its
    /// singerCore.ts and Audio.SingerFailure) until it reads the kind (request 3): keep those words till then.
    /// </summary>
    public static Said? NoSoundFor(string voice, IReadOnlyList<(int Note, double Start, string Lyric, IReadOnlyList<string> Phonemes)> words,
        IReadOnlyList<(string Model, string File, Func<string, bool> Knows)> models)
    {
        var found = new List<(int Note, double Start, string Lyric, string Phoneme, string Model, string File)>();
        foreach (var w in words)
        {
            foreach (var (model, file, knows) in models)
            {
                if (w.Phonemes.FirstOrDefault(p => !knows(p)) is { } phoneme)
                {
                    found.Add((w.Note, w.Start, w.Lyric, phoneme, model, file));
                    break;
                }
            }
        }
        if (found.Count == 0)
        {
            return null;
        }
        var first = found[0];
        string spelled = string.Join(" ", words.First(w => w.Note == first.Note).Phonemes);
        var said = new System.Text.StringBuilder(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{voice} has no sound for \"{first.Lyric}\" (note {first.Note} at {first.Start:0.###} s): its dictionary spells it \"{spelled}\", and its {first.Model} model has no phoneme \"{first.Phoneme}\" ({first.File})"));
        // The same syllable again is the same trouble: each said once, the first five.
        var others = found.Skip(1).Where(f => f.Lyric != first.Lyric).DistinctBy(f => f.Lyric).ToList();
        if (others.Count > 0)
        {
            said.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"; nor for {string.Join(", ", others.Take(5).Select(f => $"\"{f.Lyric}\" (note {f.Note})"))}{(others.Count > 5 ? ", …" : "")}");
        }
        return Said.Of(SaidKind.NoSound, said.Append(". Write other words there, or take another voice").ToString(), found.Select(f => f.Note), ("phoneme", first.Phoneme));
    }

    /// <summary>The word with its notes' times counted from <paramref name="seconds"/>.</summary>
    private static Word Shifted(Word w, double seconds)
    {
        var moved = new Word(w.Notes[0] with { Start = w.Notes[0].Start - seconds }, w.Phonemes);
        moved.Notes.AddRange(w.Notes.Skip(1).Select(n => n with { Start = n.Start - seconds }));
        return moved;
    }

    /// <summary>The time a breath at a phrase's end has before the next phrase's consonants, in ms;
    /// null where no breath is taken. Past what a breath can use it no longer matters, so a longer
    /// rest after the phrase does not make it a different phrase.</summary>
    private static double? EndBreathRoom(Word last, Word next)
    {
        double room = next.StartMs - last.EndMs - ConsonantRoomMs;
        return last.Notes[^1].Breath && room >= BreathMinMs ? Math.Min(room, BreathMaxMs + BreathClearMs) : null;
    }

    /// <summary>One phrase, its first note at time 0, through every model. A phrase begun is finished: asked to stop, a render stops at the next phrase.</summary>
    private SungPhrase SingPhrase(List<Word> words, double? breathRoom, System.Text.StringBuilder log, IReadOnlyDictionary<string, double> sing)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var voice = _voice;
        var dur = voice.Dur;
        var notes = words.SelectMany(w => w.Notes).ToList();

        // ---- timing: the duration model, one run of notes that touch at a time ----
        var phrases = new List<List<Word>>();
        foreach (var w in words)
        {
            if (phrases.Count > 0 && Math.Abs(phrases[^1][^1].EndMs - w.StartMs) < 1)
            {
                phrases[^1].Add(w);
            }
            else
            {
                phrases.Add([w]);
            }
        }
        var phones = new List<Phone>();
        foreach (var phrase in phrases)
        {
            phones.AddRange(Time(phrase, dur));
        }
        // A breath: the voice's AP in the gap after the note, where there is a gap and the voice has AP.
        if (voice.AcousticSymbol("AP") is { } ap)
        {
            var withBreaths = new List<Phone>();
            for (int i = 0; i < phones.Count; i++)
            {
                withBreaths.Add(phones[i]);
                double? room = i + 1 < phones.Count ? phones[i + 1].StartMs - phones[i].EndMs : breathRoom;
                if (room >= BreathMinMs && notes.Any(n => n.Breath && Math.Abs(n.End * 1000 - phones[i].EndMs) < 1))
                {
                    double breathMs = Math.Min(room.Value - BreathClearMs, BreathMaxMs);
                    withBreaths.Add(new Phone(ap, phones[i].EndMs, phones[i].EndMs + breathMs));
                }
            }
            phones = withBreaths;
        }
        log.AppendLine($"timing: {phones.Count} phonemes in {clock.Elapsed.TotalSeconds:0.00} s");

        // ---- the padded segments the acoustic, pitch and variance models share ----
        double frameMs = voice.FrameMs;
        var segments = new List<(string Symbol, double Ms, int PhoneIndex)> { ("SP", HeadFrames * frameMs, -1) };
        for (int i = 0; i < phones.Count; i++)
        {
            if (i > 0)
            {
                double gap = phones[i].StartMs - phones[i - 1].EndMs;
                if (gap > 0)
                {
                    segments.Add(("SP", gap, -1));
                }
            }
            segments.Add((phones[i].Symbol, phones[i].EndMs - phones[i].StartMs, i));
        }
        segments.Add(("SP", TailFrames * frameMs, -1));
        var phDur = Frames(segments.Select(s => s.Ms), frameMs);
        int totalFrames = phDur.Sum();
        double renderStartMs = phones[0].StartMs - HeadFrames * frameMs;
        // The sung vowels (a breath AP counts), not the head, tail or gap silences: the word division's anchors.
        var isVowel = segments.Select(s => s.PhoneIndex >= 0 && voice.Dictionary.IsVowel(s.Symbol)).ToList();

        // ---- pitch ----
        float[] f0Midi = voice.Pitch is { } pitch
            ? PredictPitch(pitch, segments, phDur, totalFrames, notes, phones, renderStartMs, isVowel, log)
            : FlatPitch(segments, phDur, totalFrames, notes, phones);
        // A vibrato written on a note (a trial; Vibrato.cs): the curve's own wavering is evened out
        // under it first - added to it, 25 cents written came out 46 one way and 32 the other on
        // Nishiren/2P, and sounded put on. Before the variance model, which reads the pitch: the
        // breath and the energy follow the curve that is sung.
        if (Vibrato.Of(notes) is { Count: > 0 } written)
        {
            Vibrato.Apply(f0Midi, frameMs, renderStartMs, written, steady: true);
            log.AppendLine($"vibrato: written on {written.Count} note{(written.Count == 1 ? "" : "s")}");
        }
        // A bend written on a note (a trial; Bend.cs): on top of the vibrato, before the variance model too.
        if (Bend.Of(notes) is { Count: > 0 } bends)
        {
            Bend.Apply(f0Midi, frameMs, renderStartMs, bends);
            log.AppendLine($"bend: written on {bends.Count} note{(bends.Count == 1 ? "" : "s")}");
        }

        // ---- variance ----
        var acoustic = voice.Acoustic;
        bool wantsVariance = acoustic.UseEnergyEmbed || acoustic.UseBreathinessEmbed || acoustic.UseVoicingEmbed || acoustic.UseTensionEmbed;
        var variance = wantsVariance ? PredictVariance(voice.Variance, segments, phDur, totalFrames, f0Midi, isVowel, log) : new Dictionary<string, float[]>();

        // ---- acoustic ----
        var f0Hz = f0Midi.Select(ToHz).ToArray();
        var inputs = new List<NamedOnnxValue>
        {
            Row("tokens", segments.Select(s => AcousticToken(s.Symbol)).ToArray()),
            Row("durations", phDur.Select(x => (long)x).ToArray()),
            Row("f0", f0Hz),
        };
        int steps = voice.Options.Steps;
        double depth = acoustic.UseVariableDepth ? acoustic.MaxDepth : 1.0;
        if (acoustic.UseContinuousAcceleration)
        {
            if (acoustic.UseVariableDepth)
            {
                inputs.Add(Scalar("depth", (float)depth));
            }
            inputs.Add(Scalar("steps", (long)steps));
        }
        else if (acoustic.UseVariableDepth)
        {
            long d = (long)Math.Round(depth * 1000);
            long speedup = Math.Max(1, d / steps);
            d = d / speedup * speedup;
            inputs.Add(Scalar("depth", d));
            inputs.Add(Scalar("speedup", speedup));
        }
        else
        {
            inputs.Add(Scalar("speedup", Speedup(steps)));
        }
        if (acoustic.UseLangId)
        {
            inputs.Add(Row("languages", segments.Select(s => (long)voice.AcousticLanguages.GetValueOrDefault(LanguageOf(s.Symbol), 0)).ToArray()));
        }
        if (voice.AcousticSpeaker is { } embed)
        {
            inputs.Add(DiffSingerVoice.SpeakerRows(embed, totalFrames));
        }
        if (acoustic.UseKeyShiftEmbed)
        {
            var gender = SingCurves.Frames(notes, "gender", totalFrames, frameMs, renderStartMs)
                ?? Enumerable.Repeat((float)sing.GetValueOrDefault("gender", 0), totalFrames).ToArray();
            // An expression's colour (dark, bright) moves it, within what the model was trained on.
            if (ExpressionRow("gender", notes, totalFrames, frameMs, renderStartMs) is { } colour)
            {
                gender = gender.Select((v, i) => Math.Clamp(v + colour[i], -1f, 1f)).ToArray();
            }
            inputs.Add(Row("gender", gender));
        }
        if (acoustic.UseSpeedEmbed)
        {
            var velocity = SingCurves.Frames(notes, "velocity", totalFrames, frameMs, renderStartMs)
                ?? Enumerable.Repeat((float)sing.GetValueOrDefault("velocity", 1), totalFrames).ToArray();
            // A crisp consonant is a slower one.
            if (ExpressionRow("velocity", notes, totalFrames, frameMs, renderStartMs) is { } factor)
            {
                velocity = velocity.Select((v, i) => Math.Clamp(v * factor[i], 0.5f, 2f)).ToArray();
            }
            inputs.Add(Row("velocity", velocity));
        }
        foreach (var (name, wanted) in new[] { ("energy", acoustic.UseEnergyEmbed), ("breathiness", acoustic.UseBreathinessEmbed), ("voicing", acoustic.UseVoicingEmbed), ("tension", acoustic.UseTensionEmbed) })
        {
            if (!wanted)
            {
                continue;
            }
            if (!variance.TryGetValue(name, out var curve))
            {
                throw new SingerException($"the acoustic model wants {name} but the voice's variance model does not predict it");
            }
            var row = curve.Length == totalFrames ? curve : Resample(curve, totalFrames);
            // A setting written for it moves what the voice predicted, and keeps its shape: a
            // value a frame where the music changes it (SingCurves), else the score's one value.
            if (SingCurves.Frames(notes, name, totalFrames, frameMs, renderStartMs) is { } offsets)
            {
                row = row.Select((v, i) => v + offsets[i]).ToArray();
            }
            else if (sing.TryGetValue(name, out double offset) && offset != 0)
            {
                row = row.Select(v => v + (float)offset).ToArray();
            }
            // The expressions written on lyrics move it further, on top of any setting.
            if (ExpressionRow(name, notes, totalFrames, frameMs, renderStartMs) is { } moved)
            {
                row = row.Select((v, i) => v + moved[i]).ToArray();
            }
            inputs.Add(Row(name, row));
        }
        var acousticOut = Run(voice.AcousticSession, inputs, "acoustic");
        var mel = acousticOut.First().AsTensor<float>().Clone();
        log.AppendLine($"acoustic: {totalFrames} frames at {steps} steps in {clock.Elapsed.TotalSeconds:0.00} s");
        if (voice.Vocoder.MelBase != acoustic.MelBase)
        {
            float k = voice.Vocoder.MelBase == "e" ? 2.30259f : 0.434294f;
            for (int t = 0; t < mel.Dimensions[1]; t++)
            {
                for (int c = 0; c < mel.Dimensions[2]; c++)
                {
                    mel[0, t, c] *= k;
                }
            }
        }

        // ---- vocoder ----
        var waveform = Run(voice.VocoderSession, [NamedOnnxValue.CreateFromTensor("mel", mel), Row("f0", f0Hz)], "vocoder");
        var samples = waveform.First().AsTensor<float>().ToArray();
        int rate = voice.Vocoder.SampleRate;
        log.AppendLine($"vocoder {voice.Vocoder.Name}: {samples.Length / (double)rate:0.00} s at {rate} Hz in {clock.Elapsed.TotalSeconds:0.00} s");
        return new SungPhrase(samples, renderStartMs, rate);
    }

    private long AcousticToken(string symbol)
    {
        var known = _voice.AcousticSymbol(symbol) ?? throw new SingerException($"the phoneme \"{symbol}\" is not in the acoustic model's {_voice.Acoustic.Phonemes}");
        return _voice.AcousticPhonemes[known];
    }

    private static string LanguageOf(string symbol) => symbol.Contains('/') ? symbol[..symbol.IndexOf('/')] : "";

    /// <summary>
    /// One phrase through the duration model: the vowel of each syllable starts its note, the
    /// consonants before it are placed by the model and may begin before the note; the first
    /// consonants keep the model's length, every later group is stretched to end where its note ends.
    /// </summary>
    private static List<Phone> Time(List<Word> phrase, DiffSingerVoice.Module dur)
    {
        var dict = dur.Dictionary;
        // Entries: (position ms, tone, phonemes); the first holds SP and the consonants before the first note.
        var entries = new List<(double Pos, int Tone, List<string> Phs)> { (phrase[0].StartMs - LeadPaddingMs, phrase[0].Tone, ["SP"]) };
        foreach (var w in phrase)
        {
            var syms = w.Phonemes;
            var start = new bool[syms.Count];
            if (!syms.Any(dict.IsVowel))
            {
                start[0] = true;
            }
            for (int k = 0; k < syms.Count; k++)
            {
                if (!dict.IsVowel(syms[k]))
                {
                    continue;
                }
                // In consonant-glide-vowel the glide is the first phoneme in the note.
                if (k >= 2 && dict.IsGlide(syms[k - 1]) && !dict.IsVowel(syms[k - 2]))
                {
                    start[k - 1] = true;
                }
                else
                {
                    start[k] = true;
                }
            }
            int noteIndex = 0;
            var perNote = new List<(double Pos, int Tone, List<string> Phs)> { (-1, w.Tone, []) };
            for (int k = 0; k < syms.Count; k++)
            {
                if (start[k] && noteIndex < w.Notes.Count)
                {
                    var nn = w.Notes[noteIndex++];
                    perNote.Add((nn.Start * 1000, (int)Math.Round(nn.Pitch), []));
                }
                perNote[^1].Phs.Add(syms[k]);
            }
            entries[^1].Phs.AddRange(perNote[0].Phs);
            entries.AddRange(perNote.Skip(1));
        }
        entries.Add((phrase[^1].EndMs, phrase[^1].Tone, []));
        entries[0] = (entries[1].Pos - LeadPaddingMs, entries[0].Tone, entries[0].Phs);

        var all = entries.SelectMany(e => e.Phs).ToList();
        var tokens = all.Select(dur.Token).ToArray();
        var wordDiv = entries.Take(entries.Count - 1).Select(e => (long)e.Phs.Count).ToArray();
        var wordDur = Frames(entries.Zip(entries.Skip(1), (a, b) => b.Pos - a.Pos), dur.FrameMs).Select(x => (long)x).ToArray();
        var linguisticIn = new List<NamedOnnxValue> { Row("tokens", tokens), Row("word_div", wordDiv), Row("word_dur", wordDur) };
        if (dur.Config.UseLangId)
        {
            linguisticIn.Add(Row("languages", all.Select(dur.LanguageId).ToArray()));
        }
        var linguisticOut = Run(dur.Linguistic, linguisticIn, "duration linguistic");
        var encoderOut = linguisticOut.First(o => o.Name == "encoder_out").AsTensor<float>();
        var xMasks = linguisticOut.First(o => o.Name == "x_masks").AsTensor<bool>();
        var durIn = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("encoder_out", encoderOut),
            NamedOnnxValue.CreateFromTensor("x_masks", xMasks),
            Row("ph_midi", entries.SelectMany(e => Enumerable.Repeat((long)e.Tone, e.Phs.Count)).ToArray()),
            Row("word_div", wordDiv),
            Row("word_dur", wordDur),
        };
        if (dur.Speaker is { } embed)
        {
            durIn.Add(DiffSingerVoice.SpeakerRows(embed, tokens.Length));
        }
        var frames = Run(dur.Main, durIn, "duration").First().AsTensor<float>().Select(x => (double)x).ToList();

        // Alignment: align point k = (index of the first phoneme of entry k+1, its ms).
        var alignPoints = new List<(int Index, double Ms)>();
        int acc = 0;
        for (int k = 0; k < entries.Count - 1; k++)
        {
            acc += entries[k].Phs.Count;
            alignPoints.Add((acc, entries[k + 1].Pos));
        }
        var positions = new List<double>();
        positions.AddRange(Stretch(frames.GetRange(1, alignPoints[0].Index - 1), dur.FrameMs, alignPoints[0].Ms));
        for (int k = 0; k + 1 < alignPoints.Count; k++)
        {
            var group = frames.GetRange(alignPoints[k].Index, alignPoints[k + 1].Index - alignPoints[k].Index);
            double sum = group.Sum();
            double ratio = sum > 0 ? (alignPoints[k + 1].Ms - alignPoints[k].Ms) / sum : 0;
            positions.AddRange(Stretch(group, ratio, alignPoints[k + 1].Ms));
        }
        var phones = new List<Phone>();
        double endMs = entries[^1].Pos;
        for (int j = 1; j < all.Count; j++)   // all[0] is the SP; positions[j-1] is where all[j] begins
        {
            double from = positions[j - 1];
            double to = j < all.Count - 1 ? positions[j] : endMs;
            if (to > from)
            {
                phones.Add(new Phone(all[j], from, to));
            }
        }
        return phones;
    }

    private static float[] PredictPitch(DiffSingerVoice.Module pitch, List<(string Symbol, double Ms, int PhoneIndex)> segments, int[] phDur, int totalFrames,
        IReadOnlyList<SungNote> notes, List<Phone> phones, double renderStartMs, List<bool> isVowel, System.Text.StringBuilder log)
    {
        if (Math.Abs(pitch.FrameMs - segments[0].Ms / HeadFrames) > 1e-6)
        {
            throw new SingerException($"the pitch model's frame ({pitch.FrameMs:0.###} ms) differs from the acoustic model's ({segments[0].Ms / HeadFrames:0.###} ms); not handled yet");
        }
        var tokens = segments.Select(s => pitch.Token(pitch.Symbol(s.Symbol) ?? s.Symbol)).ToArray();
        var linguisticIn = new List<NamedOnnxValue> { Row("tokens", tokens) };
        if (pitch.Config.PredictDur)
        {
            var (div, durs) = WordDivAndDur(isVowel, phDur);
            linguisticIn.Add(Row("word_div", div));
            linguisticIn.Add(Row("word_dur", durs));
        }
        else
        {
            linguisticIn.Add(Row("ph_dur", phDur.Select(x => (long)x).ToArray()));
        }
        if (pitch.Config.UseLangId)
        {
            linguisticIn.Add(Row("languages", segments.Select(s => pitch.LanguageId(s.Symbol)).ToArray()));
        }
        var encoderOut = Run(pitch.Linguistic, linguisticIn, "pitch linguistic").First(o => o.Name == "encoder_out").AsTensor<float>();

        // The notes with rests in the gaps, a head and a tail; a rest takes the tone of the nearest sung note.
        var noteDurMs = new List<double>();
        var noteMidi = new List<float>();
        var noteRest = new List<bool>();
        noteDurMs.Add(Math.Max(0, notes[0].Start * 1000 - renderStartMs));
        noteMidi.Add((float)notes[0].Pitch);
        noteRest.Add(true);
        double prevEnd = notes[0].Start * 1000;
        foreach (var n in notes)
        {
            double gap = n.Start * 1000 - prevEnd;
            if (gap > 0)
            {
                noteDurMs.Add(gap);
                noteMidi.Add((float)n.Pitch);
                noteRest.Add(true);
            }
            noteDurMs.Add(n.Duration * 1000);
            noteMidi.Add((float)n.Pitch);
            if (n.Melisma)
            {
                noteRest.Add(noteRest[^1]);
            }
            else
            {
                var inNote = phones.Where(p => p.EndMs > n.Start * 1000 + 1 && p.StartMs < n.End * 1000 - 1).ToList();
                noteRest.Add(inNote.Count == 0 || inNote.All(p => p.Symbol is "AP" or "SP" || !pitch.Dictionary.IsVowel(p.Symbol)));
            }
            prevEnd = n.End * 1000;
        }
        noteDurMs.Add(TailFrames * pitch.FrameMs);
        noteMidi.Add((float)notes[^1].Pitch);
        noteRest.Add(true);
        var midi = noteMidi.ToArray();
        for (int i = 0; i < noteRest.Count; i++)
        {
            if (!noteRest[i])
            {
                continue;
            }
            int j = i;
            while (j < noteRest.Count && noteRest[j])
            {
                j++;
            }
            if (i == 0)
            {
                if (j < midi.Length)
                {
                    Array.Fill(midi, midi[j], 0, j);
                }
            }
            else if (j == noteRest.Count)
            {
                Array.Fill(midi, midi[i - 1], i, j - i);
            }
            else
            {
                int mid = (i + j + 1) / 2;
                Array.Fill(midi, midi[i - 1], i, mid - i);
                Array.Fill(midi, midi[j], mid, j - mid);
            }
            i = j;
        }
        var noteDur = FitSum(Frames(noteDurMs, pitch.FrameMs), totalFrames);
        var pitchIn = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("encoder_out", encoderOut),
            Row("note_midi", midi),
            Row("note_dur", noteDur.Select(x => (long)x).ToArray()),
            Row("ph_dur", phDur.Select(x => (long)x).ToArray()),
            Row("pitch", Enumerable.Repeat(60f, totalFrames).ToArray()),
            Row("retake", Enumerable.Repeat(true, totalFrames).ToArray()),
        };
        int steps = 10;
        if (pitch.Config.UseContinuousAcceleration)
        {
            pitchIn.Add(Scalar("steps", (long)steps));
        }
        else
        {
            pitchIn.Add(Scalar("speedup", Speedup(steps)));
        }
        if (pitch.Config.UseExpr)
        {
            pitchIn.Add(Row("expr", Enumerable.Repeat(1f, totalFrames).ToArray()));
        }
        if (pitch.Speaker is { } embed)
        {
            pitchIn.Add(DiffSingerVoice.SpeakerRows(embed, totalFrames));
        }
        if (pitch.Config.UseNoteRest)
        {
            pitchIn.Add(Row("note_rest", noteRest.ToArray()));
        }
        var f0 = Run(pitch.Main, pitchIn, "pitch").First().AsTensor<float>().ToArray();
        log.AppendLine($"pitch: {f0.Length} frames, {f0.Min():0.0}..{f0.Max():0.0} semitones");
        return f0;
    }

    /// <summary>Without a pitch model: each frame at its note's pitch.</summary>
    private static float[] FlatPitch(List<(string Symbol, double Ms, int PhoneIndex)> segments, int[] phDur, int totalFrames, IReadOnlyList<SungNote> notes, List<Phone> phones)
    {
        var f0 = new float[totalFrames];
        int f = 0;
        for (int s = 0; s < segments.Count; s++)
        {
            double at = segments[s].PhoneIndex >= 0 ? phones[segments[s].PhoneIndex].StartMs : -1;
            var note = notes.LastOrDefault(n => n.Start * 1000 <= at + 1) ?? notes[0];
            for (int k = 0; k < phDur[s] && f < totalFrames; k++)
            {
                f0[f++] = (float)note.Pitch;
            }
        }
        return f0;
    }

    private static Dictionary<string, float[]> PredictVariance(DiffSingerVoice.Module? variance, List<(string Symbol, double Ms, int PhoneIndex)> segments, int[] phDur, int totalFrames,
        float[] f0Midi, List<bool> isVowel, System.Text.StringBuilder log)
    {
        if (variance is null)
        {
            throw new SingerException("the acoustic model wants variance curves (energy, breathiness, …) but the voice has no dsvariance model");
        }
        if (Math.Abs(variance.FrameMs - segments[0].Ms / HeadFrames) > 1e-6)
        {
            throw new SingerException($"the variance model's frame ({variance.FrameMs:0.###} ms) differs from the acoustic model's ({segments[0].Ms / HeadFrames:0.###} ms); not handled yet");
        }
        var tokens = segments.Select(s => variance.Token(variance.Symbol(s.Symbol) ?? s.Symbol)).ToArray();
        var linguisticIn = new List<NamedOnnxValue> { Row("tokens", tokens) };
        if (variance.Config.PredictDur)
        {
            var (div, durs) = WordDivAndDur(isVowel, phDur);
            linguisticIn.Add(Row("word_div", div));
            linguisticIn.Add(Row("word_dur", durs));
        }
        else
        {
            linguisticIn.Add(Row("ph_dur", phDur.Select(x => (long)x).ToArray()));
        }
        if (variance.Config.UseLangId)
        {
            linguisticIn.Add(Row("languages", segments.Select(s => variance.LanguageId(s.Symbol)).ToArray()));
        }
        var encoderOut = Run(variance.Linguistic, linguisticIn, "variance linguistic").First(o => o.Name == "encoder_out").AsTensor<float>();
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("encoder_out", encoderOut),
            Row("ph_dur", phDur.Select(x => (long)x).ToArray()),
            Row("pitch", f0Midi),
        };
        var predicted = new List<string>();
        foreach (var (name, wanted) in new[] { ("energy", variance.Config.PredictEnergy), ("breathiness", variance.Config.PredictBreathiness), ("voicing", variance.Config.PredictVoicing), ("tension", variance.Config.PredictTension) })
        {
            if (wanted)
            {
                inputs.Add(Row(name, new float[totalFrames]));
                predicted.Add(name);
            }
        }
        inputs.Add(NamedOnnxValue.CreateFromTensor("retake", new DenseTensor<bool>(Enumerable.Repeat(true, totalFrames * predicted.Count).ToArray(), [1, totalFrames, predicted.Count])));
        int steps = 20;
        if (variance.Config.UseContinuousAcceleration)
        {
            inputs.Add(Scalar("steps", (long)steps));
        }
        else
        {
            inputs.Add(Scalar("speedup", Speedup(steps)));
        }
        if (variance.Speaker is { } embed)
        {
            inputs.Add(DiffSingerVoice.SpeakerRows(embed, totalFrames));
        }
        var outputs = Run(variance.Main, inputs, "variance");
        var result = new Dictionary<string, float[]>();
        foreach (var name in predicted)
        {
            var o = outputs.FirstOrDefault(o => o.Name == name + "_pred");
            if (o is not null)
            {
                result[name] = o.AsTensor<float>().ToArray();
            }
        }
        log.AppendLine($"variance: {string.Join(", ", result.Keys)}");
        return result;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _voice.Dispose();
        _oneAtATime.Dispose();
    }
}
