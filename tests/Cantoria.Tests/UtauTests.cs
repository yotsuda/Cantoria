// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using System.Text;
using Cantoria.Audio;
using Cantoria.Utau;
using Xunit;
using Xunit.Abstractions;

namespace Cantoria.Tests;

/// <summary>
/// The UTAU engine: reading a voicebank, choosing each mora's recording, and singing. The singing
/// facts use a voicebank the test makes (a buzz with vowel-like resonances, and a noise burst for a
/// consonant), so they run wherever the engine is built (cantoria_world beside the tests, by
/// tools/build-native.ps1; elsewhere they pass without doing anything). A real voicebank is sung too
/// where CANTORIA_UTAU_VOICE names its folder.
/// </summary>
public sealed class UtauTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cantoria-utau-" + Guid.NewGuid().ToString("N"));

    private readonly ITestOutputHelper _output;

    public UtauTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
        }
    }

    private static Encoding ShiftJis()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(932);
    }

    /// <summary>A voicebank folder with these oto.ini lines (written in Shift_JIS, as UTAU writes them), in <paramref name="sub"/> if given.</summary>
    private string Bank(string name, string oto, string? sub = null, string? prefixMap = null, string? character = null)
    {
        var folder = Path.Combine(_dir, name);
        var otoFolder = sub is null ? folder : Path.Combine(folder, sub);
        Directory.CreateDirectory(otoFolder);
        File.WriteAllBytes(Path.Combine(otoFolder, "oto.ini"), ShiftJis().GetBytes(oto.Replace("\n", "\r\n")));
        if (prefixMap is not null)
        {
            File.WriteAllBytes(Path.Combine(folder, "prefix.map"), ShiftJis().GetBytes(prefixMap));
        }
        if (character is not null)
        {
            File.WriteAllBytes(Path.Combine(folder, "character.txt"), ShiftJis().GetBytes(character));
        }
        return folder;
    }

    [Fact]
    public void OtoLines_AreRead_WithTheirFileBesideThem()
    {
        var entries = UtauVoicebank.ParseOto("_か.wav=か,10.5,120,-650,70,20\r\nあ.wav=,20\r\nnot a line\r\n", "B").ToList();
        Assert.Equal(2, entries.Count);
        Assert.Equal(new Oto(Path.Combine("B", "_か.wav"), "か", 10.5, 120, -650, 70, 20), entries[0]);
        Assert.Equal("あ", entries[1].Alias);   // an empty alias is the file's name
        Assert.Equal(20, entries[1].Offset);
        Assert.Equal(0, entries[1].Preutter);
    }

    [Fact]
    public void NoteNames_AreUtausMidi()
    {
        Assert.Equal(60, UtauVoicebank.Midi("C4"));
        Assert.Equal(58, UtauVoicebank.Midi("A#3"));
        Assert.Equal(61, UtauVoicebank.Midi("C#4"));
        Assert.Null(UtauVoicebank.Midi("H4"));
    }

    [Fact]
    public void AVoicebank_IsRead_FromShiftJis_ItsSubfolders_AndItsPrefixMap()
    {
        var folder = Bank("テト", "_か.wav=か,10,120,-650,70,20\n_か↑.wav=か↑,10,120,-650,70,20\n", sub: "単独音",
            prefixMap: "C4\t\t\nC5\t\t↑\n", character: "name=重音テト\r\nimage=teto.bmp\r\n");
        Assert.True(UtauOptions.IsVoicebank(folder));
        Assert.Equal(["テト"], UtauOptions.Voices(_dir));
        Assert.Equal(folder, UtauOptions.Find(_dir, "テト"));
        Assert.Null(UtauOptions.Find(_dir, "../テト"));
        var bank = UtauVoicebank.Load(folder);
        Assert.Equal("重音テト", bank.Label);
        Assert.Equal(Path.Combine(folder, "単独音", "_か.wav"), bank.Find("か", 60)!.File);
        Assert.Equal("か↑", bank.Find("か", 72)!.Alias);    // C5's suffix
        Assert.Equal("か", bank.Find("か", 65)!.Alias);     // no line for F4: as written
        Assert.Equal("重音テト", VoiceEntries.Utau(_dir).Single().Label);
    }

    private UtauVoicebank Vcv() => UtauVoicebank.Load(Bank("vcv", "a.wav=- か,0,100,-500,60,20\na.wav=a か,0,100,-500,60,20\na.wav=a こ,0,100,-500,60,20\na.wav=- こ,0,100,-500,60,20\na.wav=o ん,0,100,-500,60,20\na.wav=- あ,0,100,-500,60,20\na.wav=n あ,0,100,-500,60,20\na.wav=a -,0,100,-500,60,20\n"));

    private static IEnumerable<string> Aliases(List<UtauSegment> segments) => segments.Select(s => s.Oto.Alias);

    [Fact]
    public void AVcvBank_SingsFromTheVowelBefore_AndFromSilenceAfterARest()
    {
        var score = new SungScore([
            new SungNote(0, 1, 60, "か"),
            new SungNote(1, 1, 62, "か"),
            new SungNote(3, 1, 64, "か"),
            new SungNote(4, 1, 64, "カ", Breath: true),
            new SungNote(5, 1, 64, "か"),
        ]);
        var segments = UtauPhonemizer.Segments(score, Vcv(), "utau/vcv");
        // A phrase that has a rest after it ends on "a -"; one cut by a breath has no time for it.
        Assert.Equal(["- か", "a か", "a -", "- か", "a か", "- か", "a -"], Aliases(segments));
        Assert.Equal((1.0, 2.0), (segments[1].Start, segments[1].End));
        Assert.Equal((2.0, 2.0 + UtauPhonemizer.EndingSeconds), (segments[2].Start, segments[2].End));
    }

    [Fact]
    public void ACvBank_SingsEachKanaAsItIs()
    {
        // あ's line names no alias: it is its file's name.
        var bank = UtauVoicebank.Load(Bank("cv", "_か.wav=か,0,100,-500,60,20\nあ.wav=,0,100,-500,60,20\n"));
        var score = new SungScore([new SungNote(0, 1, 60, "か"), new SungNote(1, 1, 60, "あ"), new SungNote(2, 1, 60, "か")]);
        Assert.Equal(["か", "あ", "か"], Aliases(UtauPhonemizer.Segments(score, bank, "utau/cv")));
    }

    [Fact]
    public void ACvvcBank_BridgesFromTheVowelBefore_IntoTheConsonant()
    {
        var bank = UtauVoicebank.Load(Bank("cvvc", "a.wav=- か,0,100,-500,60,20\na.wav=か,0,100,-500,60,20\na.wav=あ,0,100,-500,60,20\na.wav=し,0,100,-500,60,20\na.wav=a k,0,100,-500,250,80\na.wav=a s,0,100,-500,250,80\n"));
        var score = new SungScore([
            new SungNote(0, 1, 60, "か"),
            new SungNote(1, 1, 62, "か"),
            new SungNote(2, 1, 62, "あ"),   // a vowel: no consonant to bridge into
            new SungNote(3, 1, 62, "し"),   // "a sh" is not there, "a s" is
        ]);
        var segments = UtauPhonemizer.Segments(score, bank, "utau/cvvc");
        Assert.Equal(["- か", "a k", "か", "あ", "a s", "し"], Aliases(segments));
        // The bridge takes the end of the note before, as long as か's preutterance (60 ms).
        Assert.Equal(0.94, segments[0].End, 9);
        Assert.Equal((0.94, 1.0), (Math.Round(segments[1].Start, 9), segments[1].End));
        Assert.Equal(["sh", "s"], UtauPhonemizer.Consonants("し"));
        Assert.Equal(["ky"], UtauPhonemizer.Consonants("きゃ"));
        Assert.Empty(UtauPhonemizer.Consonants("あ"));
    }

    [Fact]
    public void ASyllableOfTwoMorae_GivesTheSecondATail_AndAMelismaHoldsTheSoundOn()
    {
        var score = new SungScore([
            new SungNote(0, 1, 60, "こん"),
            new SungNote(1, 0.5, 62, "あ"),
            new SungNote(1.5, 0.5, 64, null, Melisma: true),
        ]);
        var segments = UtauPhonemizer.Segments(score, Vcv(), "utau/vcv");
        Assert.Equal(["- こ", "o ん", "n あ", "a -"], Aliases(segments));
        Assert.Equal(1 - UtauPhonemizer.TailSeconds, segments[1].Start, 9);
        Assert.Equal(1.0, segments[1].End, 9);
        Assert.Equal(2.0, segments[2].End, 9);   // the melisma holds あ on
    }

    [Fact]
    public void AKanaTheBankHasNot_IsNamed_InTheWordsLilySharpReads()
    {
        var score = new SungScore([new SungNote(0, 1, 60, "か"), new SungNote(1.5, 1, 60, "ぴ")]);
        var e = Assert.Throws<SingerException>(() => UtauPhonemizer.Segments(score, Vcv(), "utau/vcv"));
        Assert.Contains("utau/vcv has no sound for \"ぴ\" (note 1 at 1.5 s)", e.Message);
        Assert.Contains("\"- ぴ\"", e.Message);
    }

    /// <summary>An English CVVC bank in X-SAMPA, as Kasane Teto English is laid out.</summary>
    private UtauVoicebank English() => UtauVoicebank.Load(Bank("english", string.Concat(
        new[] { "- tw", "wI", "I N", "k@", "@ l", "st", "tA", "A r-", "A -", "- @", "@ -", "- kju", "u t-", "- ju", "u A" }
            .Select(a => $"a.wav={a},0,100,-500,60,20\n"))));

    [Fact]
    public void AnEnglishBank_SingsAWord_FromItsClusters_IntoItsLastConsonant()
    {
        // "Twin- kle star" is t w I N | k @ l | s t A r (the CMU dictionary's, a vowel a note); "a" is @.
        var score = new SungScore([
            new SungNote(0, 0.5, 60, "Twin", Hyphen: true),
            new SungNote(0.5, 0.5, 60, "kle"),
            new SungNote(1, 1, 67, "star"),
            new SungNote(3, 1, 67, "a"),
        ], Language: "en");
        var segments = UtauPhonemizer.Segments(score, English(), "utau/english");
        // No "twI" nor "- wI": the cluster from silence, then the vowel's own consonant; "st" before "tA" the same.
        Assert.Equal(["- tw", "wI", "I N", "k@", "@ l", "st", "tA", "A r-", "- @", "@ -"], Aliases(segments));
        // The cluster leads into the beat by the next recording's preutterance (60 ms).
        Assert.Equal((-0.06, 0.0), (Math.Round(segments[0].Start, 9), segments[0].End));
        Assert.Equal(0.0, segments[1].Start);
        // "I N" before "k@": the N sounds as long as its recording has after its preutterance (0.44 s, at most
        // 0.2), then k@'s preutterance less its overlap (0.04 s), before kle's beat. Laid only as long as k@'s
        // preutterance, the N was cut off by the k (owner's report 2026-11-28: "twin" heard as "we").
        Assert.Equal((0.26, 0.5), (Math.Round(segments[2].Start, 9), segments[2].End));
        Assert.Equal(0.26, segments[1].End, 9);
        // The l of "kle" is short at its end, as any last consonant (owner's report 2026-11-28: held over most of the
        // syllable it was too strong; "twinku" was the natural English).
        Assert.Equal(0.7, segments[4].Start, 9);
        // Where the bank has "U l", the schwa before it is U (the schwa as Teto sings it was heard as "win-kEtz").
        var withU = UtauVoicebank.Load(Bank("english-u", string.Concat(
            new[] { "- tw", "tw", "wI", "I N", "kU", "U l", "U l-", "k@", "@ l" }.Select(a => $"a.wav={a},0,100,-500,60,20\n"))));
        var twinkleTwin = UtauPhonemizer.Segments(new SungScore([
            new SungNote(0, 0.5, 60, "Twin", Hyphen: true), new SungNote(0.5, 0.5, 60, "kle"), new SungNote(1, 0.5, 60, "twin"),
        ], Language: "en"), withU, "utau/english");
        Assert.Equal(["- tw", "wI", "I N", "kU", "U l", "tw", "wI"], Aliases(twinkleTwin));   // ("twin" ends on n: "I n" is not in this bank)
        // Before n the schwa is short and the n holds on, on the word-final recording without its release.
        var button = UtauPhonemizer.Segments(new SungScore([
            new SungNote(0, 0.5, 60, "but", Hyphen: true), new SungNote(0.5, 0.5, 60, "ton"), new SungNote(1, 0.5, 60, "twin"),
        ], Language: "en"), UtauVoicebank.Load(Bank("english-n", string.Concat(
            new[] { "- bV", "V t", "t@", "@ n", "@ n-", "tw", "wI" }.Select(a => $"a.wav={a},0,100,-500,60,20\n")))), "utau/english");
        Assert.Equal(["- bV", "V t", "t@", "@ n-", "tw", "wI"], Aliases(button));
        Assert.True(button[3].Held);
        Assert.Equal(0.6, button[3].Start, 9);   // 0.1 s into "ton"
        // The last consonant ends a little into the rest after the note.
        Assert.True(segments[7].Start < 2.0 && segments[7].End > 2.0, $"{segments[7].Start}..{segments[7].End}");
        Assert.Equal(["en"], English().Languages);
        Assert.Equal(["en"], VoiceEntries.Utau(_dir).Single(v => v.Name == "english").Languages);
    }

    [Fact]
    public void AnEnglishBank_JoinsAVowelToTheVowelBefore_AndAWordsLastConsonantToTheNext()
    {
        // "cute" k j u t: two consonants into the vowel, as the bank has it ("kju"). "you are": j u, A r.
        var score = new SungScore([
            new SungNote(0, 1, 60, "cute"),
            new SungNote(2, 1, 60, "you"),
            new SungNote(3, 1, 60, "are"),
        ], Language: "en");
        var segments = UtauPhonemizer.Segments(score, English(), "utau/english");
        Assert.Equal(["- kju", "u t-", "- ju", "u A", "A r-"], Aliases(segments));
    }

    [Fact]
    public async Task WordsABankDoesNotSing_AreRefused()
    {
        Assert.Equal(["ja"], Vcv().Languages);
        Assert.Equal(["ja", "en"], UtauVoicebank.LanguagesOf(["か", "- @"]));
        Assert.Contains("these words are la", UtauSinger.LanguageProblem(new SungScore([new SungNote(0, 1, 60, "ave")], Language: "la"))!.Message);
        Assert.Null(UtauSinger.LanguageProblem(new SungScore([new SungNote(0, 1, 60, "好")], Language: "zh")));
        Assert.Null(UtauSinger.LanguageProblem(new SungScore([new SungNote(0, 1, 60, "star")], Language: "en")));
        if (!UtauOptions.Built)
        {
            return;
        }
        using var singer = new UtauSinger(new UtauOptions(Bank("ja", "a.wav=か,0,100,-500,60,20\n")));
        var e = await Assert.ThrowsAsync<SingerException>(() => singer.SingAsync(new SungScore([new SungNote(0, 1, 60, "star")], Language: "en")));
        Assert.Contains("sings ja, and these words are en", e.Message);
    }

    [Fact]
    public void ThePitchCurve_HoldsThroughRests_AndGlidesBetweenNotesThatTouch()
    {
        var score = new SungScore([new SungNote(0, 1, 60, "あ"), new SungNote(1, 1, 64, "か"), new SungNote(3, 1, 67, "あ")]);
        var curve = UtauSinger.PitchCurve(score, 1, 5000);
        float At(double seconds) => curve[(int)Math.Round((seconds + 1) * 1000 / UtauSinger.FrameMs)];
        Assert.Equal(60f, At(-0.5));             // the first note's before it
        Assert.Equal(60f, At(0.9));
        Assert.Equal(62f, At(1.0), 1);           // halfway through the glide
        Assert.Equal(64f, At(1.2));
        Assert.Equal(64f, At(2.5));              // held through the rest
        Assert.Equal(67f, At(3.0));              // no glide out of a rest
    }

    // ---- singing ----

    /// <summary>A buzz at 220 Hz with resonances near 700 and 1200 Hz (an "a"), after <paramref name="noiseMs"/> of noise.</summary>
    private static float[] Sound(double seconds, double noiseMs, int rate = 44100)
    {
        var x = new float[(int)(seconds * rate)];
        var random = new Random(7);
        double phase = 0;
        int noise = (int)(noiseMs / 1000 * rate);
        for (int i = 0; i < x.Length; i++)
        {
            if (i < noise)
            {
                x[i] = (float)((random.NextDouble() * 2 - 1) * 0.2);
                continue;
            }
            // A singer's pitch is never quite still (a buzz held exactly at 220 Hz was analysed into
            // an envelope that sang E4 an octave low): a slow wobble of a couple of percent.
            double t = (double)i / rate, f0 = 220 * (1 + 0.015 * Math.Sin(2 * Math.PI * 5.3 * t) + 0.006 * Math.Sin(2 * Math.PI * 1.7 * t)), v = 0;
            phase += 2 * Math.PI * f0 / rate;
            for (int k = 1; k * f0 < 5000; k++)
            {
                double f = k * f0;
                double gain = 1.0 / k * (1 + 3 * Math.Exp(-Math.Pow((f - 700) / 150, 2)) + 2 * Math.Exp(-Math.Pow((f - 1200) / 200, 2)));
                v += gain * Math.Sin(k * phase);
            }
            x[i] = (float)(v * 0.08);
        }
        return x;
    }

    private string SungBank()
    {
        var folder = Bank("buzz", "_あ.wav=あ,20,100,-700,10,5\n_か.wav=か,20,140,-700,80,20\n");
        File.WriteAllBytes(Path.Combine(folder, "_あ.wav"), Wav.Write(new SungAudio(Sound(1, 0), 44100)));
        File.WriteAllBytes(Path.Combine(folder, "_か.wav"), Wav.Write(new SungAudio(Sound(1, 70), 44100)));
        return folder;
    }

    [Fact]
    public async Task AVoicebank_IsSung_InTune_WhereWritten()
    {
        if (!UtauOptions.Built)
        {
            return;
        }
        using var singer = new UtauSinger(new UtauOptions(SungBank()));
        var score = new SungScore([
            new SungNote(0, 1, 60, "あ"),
            new SungNote(1, 1, 64, "か"),
            new SungNote(2.6, 1.4, 67, "あ", Vibrato: 30),
        ]);
        var audio = await singer.SingAsync(score);
        Assert.Equal("utau/buzz", singer.Name);
        Assert.Equal(44100, audio.SampleRate);
        Assert.True(audio.Duration >= score.End, $"{audio.Duration:0.00} s covers the score's {score.End:0.00} s");
        Assert.True(audio.Duration <= score.End + UtauSinger.TailSeconds + 0.01);
        foreach (var r in PitchCheck.Of(audio, score))
        {
            Assert.True(r.Voiced >= 0.7, $"note {r.Index} is voiced {r.Voiced:0%}");
            Assert.NotNull(r.Sung);
            Assert.InRange(r.Sung!.Value, r.Written - 0.5, r.Written + 0.5);
        }
        double Loudest(double from, double to) => audio.Samples[(int)(from * audio.SampleRate)..(int)(to * audio.SampleRate)].Max(Math.Abs);
        Assert.True(Loudest(2.1, 2.5) < 0.01, "silence in the rest");
        Assert.True(Loudest(0.2, 0.8) > 0.05, "the first note is heard");
        // The consonant sounds before the beat: the noise of か starts some 80 ms before 1 s.
        var again = await singer.SingAsync(score);
        Assert.Equal(audio.Samples, again.Samples);   // no chance in it: the phrase cache can trust it
    }

    [Fact]
    public async Task TheDynamics_ChangeTheVoiceItself_AndMfLeavesItAsItIs()
    {
        if (!UtauOptions.Built)
        {
            return;
        }
        using var singer = new UtauSinger(new UtauOptions(SungBank()));
        async Task<float[]> Sung(double? level) => (await singer.SingAsync(new SungScore([
            new SungNote(0, 1, 60, "あ", Level: level),
            new SungNote(1, 1, 64, "か", Level: level),
        ]))).Samples;
        // Zero crossings a second over the held vowel: the higher the partials, the more.
        static double Crossings(float[] x) => Enumerable.Range(4410, 30000).Count(i => x[i] * x[i + 1] < 0) / (30000 / 44100.0);
        var plain = await Sung(null);
        Assert.Equal(plain, await Sung(Math.Pow(86 / 90.0, 2)));     // mf
        var ff = await Sung(Math.Pow(102 / 90.0, 2));
        var pp = await Sung(Math.Pow(62 / 90.0, 2));
        _output.WriteLine($"zero crossings: pp {Crossings(pp):0}, mf {Crossings(plain):0}, ff {Crossings(ff):0}");
        Assert.True(Crossings(ff) > Crossings(plain) * 1.05, "ff is brighter");
        Assert.NotEqual(plain, pp);
    }

    [Fact]
    public async Task ARecordingTheOtoNamesNotThere_IsSaidSo()
    {
        if (!UtauOptions.Built)
        {
            return;
        }
        using var singer = new UtauSinger(new UtauOptions(Bank("empty", "_あ.wav=あ,20,100,-700,10,5\n")));
        var e = await Assert.ThrowsAsync<SingerException>(() => singer.SingAsync(new SungScore([new SungNote(0, 1, 60, "あ")])));
        Assert.Contains("_あ.wav that its oto.ini names does not exist", e.Message);
    }

    [Fact]
    public async Task ARealVoicebank_SingsTheExample_InTune()
    {
        var voice = Environment.GetEnvironmentVariable("CANTORIA_UTAU_VOICE");
        if (voice is null || !UtauOptions.Built)
        {
            return;
        }
        using var singer = new UtauSinger(new UtauOptions(voice));
        var score = ScoreJson.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "yukiyakonko.json")));
        var audio = await singer.SingAsync(score);
        var held = PitchCheck.Of(audio, score).Where(r => !score.Notes[r.Index].Melisma && score.Notes[r.Index].Duration >= 0.4).ToList();
        Assert.True(held.Count >= 6, "the example has at least six long syllables");
        foreach (var r in held)
        {
            Assert.True(r.Voiced >= 0.7, $"note {r.Index} is voiced {r.Voiced:0%}");
            Assert.InRange(r.Sung!.Value, r.Written - 0.5, r.Written + 0.5);
        }
    }

    /// <summary>"Twinkle, twinkle, little star, how I wonder what you are", a note a half second, from 0.5 s: the
    /// sung audio starts at 0, and the t before the first note's beat would be cut off.</summary>
    private static SungScore Twinkle()
    {
        (string Lyric, int Pitch, int Beats, bool Hyphen)[] words =
        [
            ("Twin", 60, 1, true), ("kle", 60, 1, false), ("twin", 67, 1, true), ("kle", 67, 1, false), ("lit", 69, 1, true),
            ("tle", 69, 1, false), ("star", 67, 2, false), ("how", 65, 1, false), ("I", 65, 1, false), ("won", 64, 1, true),
            ("der", 64, 1, false), ("what", 62, 1, false), ("you", 62, 1, false), ("are", 60, 2, false),
        ];
        var notes = new List<SungNote>();
        double t = 0.5;
        foreach (var w in words)
        {
            notes.Add(new SungNote(t, w.Beats * 0.5, w.Pitch, w.Lyric, Hyphen: w.Hyphen, Breath: w.Lyric == "star"));
            t += w.Beats * 0.5;
        }
        return new SungScore(notes, Language: "en");
    }

    [Fact]
    public async Task ARealEnglishVoicebank_SingsTwinkle_InTune()
    {
        var voice = Environment.GetEnvironmentVariable("CANTORIA_UTAU_ENGLISH_VOICE");
        if (voice is null || !UtauOptions.Built)
        {
            return;
        }
        var score = Twinkle();
        // Each recording: its beat and end, when it sounds, and how long of it after its beat is heard before the next.
        var segments = UtauPhonemizer.Segments(score, UtauVoicebank.Load(voice), "utau/en");
        var timings = UtauSinger.Timings(segments);
        for (int k = 0; k < segments.Count; k++)
        {
            var s = segments[k];
            double heard = (k + 1 < segments.Count ? timings[k + 1].From : timings[k].To) - s.Start;
            _output.WriteLine($"{s.Note,3} {s.Start,7:0.000} {s.End,7:0.000}  sounds {timings[k].From,7:0.000}..{timings[k].To,7:0.000}  after beat {heard * 1000,4:0} ms  {s.Oto.Alias}");
        }
        using var singer = new UtauSinger(new UtauOptions(voice));
        var audio = await singer.SingAsync(score);
        var held = PitchCheck.Of(audio, score).Where(r => score.Notes[r.Index].Duration >= 0.5).ToList();
        foreach (var r in held)
        {
            _output.WriteLine($"note {r.Index}: written {r.Written}, sung {r.Sung:0.00}, voiced {r.Voiced:0%}");
        }
        foreach (var r in held)
        {
            // (little's "tle" ends on st, unvoiced: about 68% of it is voiced; 56% while the l of "U l-" died away.)
            Assert.True(r.Voiced >= 0.6, $"note {r.Index} is voiced {r.Voiced:0%}");
            Assert.InRange(r.Sung!.Value, r.Written - 0.5, r.Written + 0.5);
        }
    }

    // Issue #4: a VCCV English bank (Hitsune Kumi English's aliases), as Kumi's own guide lays a word out.
    [Fact]
    public void AVccvBank_SingsTwinkle_InItsOwnSymbols()
    {
        string[] aliases = ["-&", "-tw", "w1", "1ng", "kx", "xl", "tw", "li", "i t", "tx", "sta", "ar-", "-h8", "8I", "I w", "wu", "un", "d3", "3 w", "ut", "yo", "_a"];
        var bank = UtauVoicebank.Load(Bank("vccv", string.Concat(aliases.Select(a => $"a.wav={a},0,100,-500,60,20\n"))));
        Assert.True(UtauVccvPhonemizer.IsVccv(bank));
        Assert.Equal(["en"], bank.Languages);
        var segments = UtauPhonemizer.Segments(Twinkle(), bank, "utau/vccv");
        Assert.Equal(["-tw", "w1", "1ng", "kx", "xl", "tw", "w1", "1ng", "kx", "xl", "li", "i t", "tx", "xl", "sta", "ar-",
            "-h8", "8I", "I w", "wu", "un", "d3", "3 w", "wu", "ut", "yo", "_a", "ar-"], segments.Select(s => s.Oto.Alias));
        Assert.True(segments[0].Bridge && segments[0].End == 0.5);    // -tw before the first beat
    }

    [Fact]
    public async Task ARealVccvVoicebank_SingsTwinkle_InTune()
    {
        var voice = Environment.GetEnvironmentVariable("CANTORIA_UTAU_VCCV_VOICE");
        if (voice is null || !UtauOptions.Built)
        {
            return;
        }
        var score = Twinkle();
        var bank = UtauVoicebank.Load(voice);
        Assert.True(UtauVccvPhonemizer.IsVccv(bank));
        foreach (var s in UtauPhonemizer.Segments(score, bank, "utau/vccv"))
        {
            _output.WriteLine($"{s.Note,3} {s.Start,7:0.000} {s.End,7:0.000}  {s.Oto.Alias}");
        }
        using var singer = new UtauSinger(new UtauOptions(voice));
        var audio = await singer.SingAsync(score);
        foreach (var r in PitchCheck.Of(audio, score).Where(r => score.Notes[r.Index].Duration >= 0.5))
        {
            _output.WriteLine($"note {r.Index}: written {r.Written}, sung {r.Sung:0.00}, voiced {r.Voiced:0%}");
            Assert.InRange(r.Sung!.Value, r.Written - 0.5, r.Written + 0.5);
        }
    }

    /// <summary>我爱你 / 北京 / 朋友 / 长城, a syllable a half second, each line after a rest.</summary>
    private static SungScore Chinese()
    {
        string[][] lines = [["我", "爱", "你"], ["北", "京"], ["朋", "友"], ["长", "城"]];
        var notes = new List<SungNote>();
        double t = 0.5;
        foreach (var line in lines)
        {
            foreach (var syllable in line)
            {
                notes.Add(new SungNote(t, 0.5, 64, syllable));
                t += 0.5;
            }
            t += 0.5;
        }
        return new SungScore(notes, Language: "zh");
    }

    // Issue #4: a Chinese CVVC bank of the JOAN & OSCAR list (Hitsune Kumi Chinese's aliases).
    [Fact]
    public void AChineseCvvcBank_SingsPinyin_BridgedFromEachFinalAsSpelledAlone()
    {
        string[] aliases = ["- wo", "wo ai", "ai n", "ni", "yi R", "- bei", "ei j", "jing", "ying R", "- peng", "eng y", "you", "you R",
            "- chang", "ang ch", "cheng", "eng R"];
        var bank = UtauVoicebank.Load(Bank("zh", string.Concat(aliases.Select(a => $"a.wav={a},0,100,-500,60,20\n")) + "a.wav=- zhi,0,100,-500,60,20\n"));
        Assert.Equal(["zh"], bank.Languages);
        // 长城 is read chang by the word (ChinesePhonemizer.Read), 友 you bridged from peng's eng by y.
        Assert.Equal(aliases, UtauPhonemizer.Segments(Chinese(), bank, "utau/zh").Select(s => s.Oto.Alias));
        Assert.Equal(("b", "yan"), UtauChinesePhonemizer.Split("bian"));
        Assert.Equal(("g", "wei"), UtauChinesePhonemizer.Split("gui"));
        Assert.Equal(("j", "yuen"), UtauChinesePhonemizer.Split("jun"));
        Assert.Equal(("l", "yu"), UtauChinesePhonemizer.Split("lv"));
        Assert.Equal(("zh", "h-i"), UtauChinesePhonemizer.Split("zhi"));
        Assert.Equal(("b", "wo"), UtauChinesePhonemizer.Split("bo"));
        Assert.Equal(("", "an"), UtauChinesePhonemizer.Split("an"));
    }

    // A folder's own oto.ini is read before those of the folders in it, whatever their names.
    [Fact]
    public void AFoldersOwnOtoIni_IsReadBeforeTheOnesBelowIt()
    {
        var folder = Bank("order", "a.wav=- a,0,100,-500,60,20\n", sub: "_CV");
        var below = Path.Combine(folder, "_CV", "Presamp oto");
        Directory.CreateDirectory(below);
        File.WriteAllText(Path.Combine(below, "oto.ini"), "a.wav=- a,5,100,-500,60,20\n");
        Assert.Equal(Path.Combine(folder, "_CV", "a.wav"), UtauVoicebank.Load(folder).Get("- a")!.File);
    }

    [Fact]
    public async Task ARealChineseVoicebank_SingsInTune()
    {
        var voice = Environment.GetEnvironmentVariable("CANTORIA_UTAU_CHINESE_VOICE");
        if (voice is null || !UtauOptions.Built)
        {
            return;
        }
        var score = Chinese();
        foreach (var s in UtauPhonemizer.Segments(score, UtauVoicebank.Load(voice), "utau/zh"))
        {
            _output.WriteLine($"{s.Note,3} {s.Start,7:0.000} {s.End,7:0.000}  {s.Oto.Alias}");
        }
        using var singer = new UtauSinger(new UtauOptions(voice));
        var audio = await singer.SingAsync(score);
        foreach (var r in PitchCheck.Of(audio, score))
        {
            _output.WriteLine($"note {r.Index}: written {r.Written}, sung {r.Sung:0.00}, voiced {r.Voiced:0%}");
            Assert.InRange(r.Sung!.Value, r.Written - 0.5, r.Written + 0.5);
        }
    }

    /// <summary>밥이 좋아 / 꽃 / 국물, a syllable a half second, each line after a rest.</summary>
    private static SungScore Korean()
    {
        string[][] lines = [["밥", "이", "좋", "아"], ["꽃"], ["국", "물"]];
        var notes = new List<SungNote>();
        double t = 0.5;
        foreach (var line in lines)
        {
            foreach (var syllable in line)
            {
                notes.Add(new SungNote(t, 0.5, 64, syllable));
                t += 0.5;
            }
            t += 0.5;
        }
        return new SungScore(notes, Language: "ko");
    }

    // Issue #4: a Korean CVVC bank (Hitsune Kumi Korean's aliases, as OpenUtau's CVC KOR reads them).
    [Fact]
    public void AKoreanCvvcBank_SingsEachSyllable_TheFinalsCarriedOnAndSaidAsAtAWordsEnd()
    {
        string[] aliases = ["- ba", "a b", "bi", "i j", "jo", "o a", "a R", "- ggo", "ot", "o t", "- gu", "u ng", "ung", "mu", "ul", "u l"];
        var bank = UtauVoicebank.Load(Bank("kr", string.Concat(aliases.Select(a => $"a.wav={a},0,100,-500,60,20\n"))));
        Assert.Equal(["ko"], UtauVoicebank.LanguagesOf(["- eo", "a k"]));
        Assert.Equal(["ja", "ko"], UtauVoicebank.LanguagesOf(["- か", "- eu"]));
        Assert.Equal(["ko"], UtauVoicebank.LanguagesOf(["- eo", "- zi"]));    // Kumi Korean's English z is not Mandarin
        var segments = UtauPhonemizer.Segments(Korean(), bank, "utau/kr");
        // 밥이 바비 and 좋아 조아 (KoreanPhonemizer.Carry); 꽃's ㅊ ends as t; 국물 궁물, its ㄹ ending the line.
        Assert.Equal(["- ba", "a b", "bi", "i j", "jo", "o a", "a R", "- ggo", "ot", "- gu", "u ng", "mu", "ul"], segments.Select(s => s.Oto.Alias));
        var bridge = segments[1];
        Assert.True(bridge.Bridge && bridge.End == 1.0);     // before 비's beat
        var ng = segments[10];
        Assert.Equal((4.38, 4.5), (Math.Round(ng.Start, 3), ng.End));   // the end of 국's note
    }

    [Fact]
    public void AKoreanBank_SaysTheAliasesItLacks()
    {
        var bank = UtauVoicebank.Load(Bank("kr2", "a.wav=- ba,0,100,-500,60,20\n"));
        var e = Assert.Throws<SingerException>(() => UtauPhonemizer.Segments(new SungScore([new SungNote(0, 0.5, 60, "바"), new SungNote(0.5, 0.5, 60, "뷔")], Language: "ko"), bank, "utau/kr2"));
        Assert.Equal(SaidKind.NoSound, e.Problem?.Kind);
        Assert.Contains("\"bwi\"", e.Message);
        Assert.Throws<SingerException>(() => UtauPhonemizer.Segments(new SungScore([new SungNote(0, 0.5, 60, "ba")], Language: "ko"), bank, "utau/kr2"));
    }

    [Fact]
    public async Task ARealKoreanVoicebank_SingsInTune()
    {
        var voice = Environment.GetEnvironmentVariable("CANTORIA_UTAU_KOREAN_VOICE");
        if (voice is null || !UtauOptions.Built)
        {
            return;
        }
        var score = Korean();
        foreach (var s in UtauPhonemizer.Segments(score, UtauVoicebank.Load(voice), "utau/ko"))
        {
            _output.WriteLine($"{s.Note,3} {s.Start,7:0.000} {s.End,7:0.000}  {s.Oto.Alias}");
        }
        using var singer = new UtauSinger(new UtauOptions(voice));
        var audio = await singer.SingAsync(score);
        foreach (var r in PitchCheck.Of(audio, score))
        {
            _output.WriteLine($"note {r.Index}: written {r.Written}, sung {r.Sung:0.00}, voiced {r.Voiced:0%}");
            Assert.InRange(r.Sung!.Value, r.Written - 0.5, r.Written + 0.5);
        }
    }
}
