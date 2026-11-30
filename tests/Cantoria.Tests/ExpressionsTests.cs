// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Xunit;

namespace Cantoria.Tests;

/// <summary>Expressions written on lyrics (a trial, 2026-11-29; docs/expressions-2026-11-29.md): what covers
/// what, what is told, and where each is sung in time.</summary>
public class ExpressionsTests
{
    private static List<string> Told(Action sing)
    {
        var told = new List<string>();
        using (SingReport.ListenNotes(s => told.Add(s.Message)))
        {
            sing();
        }
        return told;
    }

    private static SungScore Score(params SungNote[] notes) => new(notes);

    [Fact]
    public void AWordOnASyllable_CoversItsMelisma_AndNotTheNextSyllable()
    {
        var score = Expressions.Resolve(Score(
            new SungNote(0, 0.5, 60, "ゆ", Expressions: ["breathy"]),
            new SungNote(0.5, 0.5, 62, Melisma: true),
            new SungNote(1, 0.5, 64, "き")), "v");
        Assert.Equal(["breathy"], score.Notes[0].Expressions);
        Assert.Equal(["breathy"], score.Notes[1].Expressions);
        Assert.Null(score.Notes[2].Expressions);
    }

    [Fact]
    public void AnUnknownWord_AndTwoOfOneKind_AreTold_AndTheLastOfAKindIsSung()
    {
        SungScore score = Score();
        var told = Told(() => score = Expressions.Resolve(Score(new SungNote(0, 0.5, 60, "a", Expressions: ["growl", "breathy", "Whisper", "crisp"])), "v"));
        Assert.Equal(["whisper", "crisp"], score.Notes[0].Expressions);
        Assert.Contains(told, t => t.Contains("\"growl\" is no expression"));
        Assert.Contains(told, t => t.Contains("\"breathy\" and \"whisper\" are of one kind"));
    }

    [Fact]
    public void AKobushi_IsABend_OnTheSyllablesFirstNote_UnlessABendIsWrittenOrTheNoteIsShort()
    {
        var score = Expressions.Resolve(Score(new SungNote(0, 1, 60, "a", Expressions: ["kobushi"])), "v");
        Assert.Null(score.Notes[0].Expressions);
        var bend = Assert.IsAssignableFrom<IReadOnlyList<(double At, double Cents)>>(score.Notes[0].Bend);
        Assert.Equal(0, bend[0].Cents);
        Assert.Equal(0, bend[^1].Cents);
        Assert.Contains(bend, p => p.Cents > 100);
        Assert.All(bend, p => Assert.InRange(p.At, 0, 1));

        var told = Told(() =>
        {
            Assert.Equal([(0.2, -100.0)], Expressions.Resolve(Score(new SungNote(0, 1, 60, "a", Bend: [(0.2, -100)], Expressions: ["kobushi"])), "v").Notes[0].Bend);
            Assert.Null(Expressions.Resolve(Score(new SungNote(0, 0.2, 60, "a", Expressions: ["kobushi"])), "v").Notes[0].Bend);
        });
        Assert.Equal(2, told.Count);
    }

    [Fact]
    public void AWordOfTheVoice_LeadsItsSyllable_RampsAtItsEnds_AndIsHeldAcrossAShortRest()
    {
        var notes = Expressions.Resolve(Score(
            new SungNote(1, 0.5, 60, "a", Expressions: ["breathy"]),
            new SungNote(1.7, 0.5, 60, "b", Expressions: ["breathy"]),     // 0.2 s rest: held
            new SungNote(3, 0.5, 60, "c")), "v").Notes;
        var f = Expressions.Frames(notes, "breathy", 400, 10, 0)!;       // 10 ms frames from 0
        Assert.Equal(0, f[85]);                                           // before its lead
        Assert.Equal(1, f[95]);                                           // the consonant before the note
        Assert.Equal(1, f[160]);                                          // the rest between the two
        Assert.Equal(0, f[300]);                                          // the plain syllable
        Assert.InRange(f[220], 0.01, 0.99);                               // going over the ramp
        Assert.Null(Expressions.Frames(notes, "whisper", 400, 10, 0));
    }

    [Fact]
    public void ABreathOut_RisesOverTheSyllablesTail_AndACrispIsAtItsStart()
    {
        var notes = Expressions.Resolve(Score(
            new SungNote(1, 0.6, 60, "a", Expressions: ["breathOut", "crisp"]),
            new SungNote(1.6, 0.6, 60, Melisma: true)), "v").Notes;     // the syllable is 1.2 s
        var fade = Expressions.Frames(notes, "breathOut", 300, 10, 0)!;
        Assert.Equal(0, fade[150]);                                       // not in the middle
        Assert.InRange(fade[205], 0.05, 0.95);                            // rising in the last third of a second
        Assert.Equal(1, fade[220]);                                       // at the end, through the release
        Assert.Equal(0, fade[240]);
        var crisp = Expressions.Frames(notes, "crisp", 300, 10, 0)!;
        Assert.Equal(1, crisp[95]);
        Assert.Equal(0, crisp[150]);
    }

    [Fact]
    public void WhatAVoiceDoesNotSing_IsToldOnceAWord()
    {
        var notes = new[] { new SungNote(0, 1, 60, "a", Expressions: ["breathy", "crisp"]), new SungNote(1, 1, 60, "b", Expressions: ["breathy"]) };
        var told = Told(() => Expressions.TellUnsung(notes, ["crisp"], "voicevox/x"));
        Assert.Equal("voicevox/x does not sing the expression \"breathy\" (it sings crisp); those syllables are sung without it", Assert.Single(told));
    }

    [Fact]
    public void TheScoreJson_CarriesThem_AndAPhraseKeyTellsThem()
    {
        var score = ScoreJson.Read("""{ "notes": [ { "start": 0, "duration": 1, "pitch": 60, "lyric": "a", "expressions": ["breathy", " crisp "] } ] }""");
        Assert.Equal(["breathy", "crisp"], score.Notes[0].Expressions);
        Assert.Contains("\"expressions\"", ScoreJson.Write(score));
        Assert.Equal("", Expressions.KeyOf([new SungNote(0, 1, 60, "a")]));
        Assert.NotEqual("", Expressions.KeyOf(score.Notes));
    }
}
