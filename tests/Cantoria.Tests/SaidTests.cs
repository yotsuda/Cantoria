// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using System.Text.Json;
using Xunit;

namespace Cantoria.Tests;

/// <summary>What a singer says of a score, as data (Lily#'s request 3): its kind, the score's notes it
/// is about (all of them, the whole score's), its fields and its sentence.</summary>
public class SaidTests
{
    private static List<Said> Told(Action sing)
    {
        var told = new List<Said>();
        using (SingReport.ListenNotes(told.Add))
        {
            sing();
        }
        return told;
    }

    [Fact]
    public void TheAnswer_WritesKindNotesFieldsAndMessage_InThatOrder()
    {
        var said = Said.Of(SaidKind.UnsungExpression, "v does not sing it", [9, 4, 4], ("word", "whisper"), ("sung", new[] { "breathy" }), ("none", null));
        Assert.Equal("""{"kind":"unsung-expression","notes":[4,9],"word":"whisper","sung":["breathy"],"message":"v does not sing it"}""",
            JsonSerializer.Serialize(said.ToJson()));
        // Of no note, no "notes".
        Assert.Equal("""{"kind":"failed","message":"it broke"}""", JsonSerializer.Serialize(Said.Failed("it broke").ToJson()));
    }

    [Fact]
    public void AnExpressionUnknown_OrTwoOfOneKind_IsSaidOnceAWord_WithAllItsNotes()
    {
        var told = Told(() => Expressions.Resolve(new SungScore([
            new SungNote(0, 0.5, 60, "a", Expressions: ["growl"]),
            new SungNote(0.5, 0.5, 60, null, Melisma: true),
            new SungNote(1, 0.5, 60, "b", Expressions: ["growl", "breathy", "whisper"]),
            new SungNote(1.5, 0.5, 60, "c", Expressions: ["breathy", "whisper"]),
        ]), "v"));
        var unknown = Assert.Single(told, s => s.Kind == SaidKind.UnknownExpression);
        Assert.Equal([0, 2], unknown.Notes);
        Assert.Equal([("word", (object)"growl")], unknown.Fields);
        var conflict = Assert.Single(told, s => s.Kind == SaidKind.ExpressionConflict);
        Assert.Equal([2, 3], conflict.Notes);
        Assert.Equal(new[] { "breathy", "whisper" }, (string[])conflict.Fields.Single(f => f.Name == "words").Value);
    }

    [Fact]
    public void AnExpressionTheVoiceDoesNotSing_NamesTheSyllablesThatWriteIt()
    {
        var notes = new[] { new SungNote(0, 1, 60, "a", Expressions: ["whisper"]), new SungNote(1, 1, 60, "b"), new SungNote(2, 1, 60, "c", Expressions: ["Whisper", "crisp"]) };
        var said = Assert.Single(Told(() => Expressions.TellUnsung(notes, ["crisp"], "voicevox/x")));
        Assert.Equal(SaidKind.UnsungExpression, said.Kind);
        Assert.Equal([0, 2], said.Notes);
    }

    [Fact]
    public void AScoreNotSound_IsAProblemOfItsFirstKind_WithThatKindsNotes()
    {
        var score = new SungScore([new SungNote(0, 1, 60, ""), new SungNote(1, 1, 60, "a"), new SungNote(2, 1, 60, " ")]);
        var e = Assert.Throws<SingerException>(score.ThrowIfNotSound);
        Assert.Equal(SaidKind.NoLyric, e.Problem.Kind);
        Assert.Equal([0, 2], e.Problem.Notes);
        Assert.StartsWith("the score is not sound: note 0 at 0 s: no lyric", e.Message);
        Assert.Equal(e.Message, e.Problem.Message);
        Assert.Equal(SaidKind.NotSound, Assert.Throws<SingerException>(new SungScore([new SungNote(0, -1, 60, "a")]).ThrowIfNotSound).Problem.Kind);
    }

    [Fact]
    public void AFailureOfNoKind_IsFailed()
        => Assert.Equal(SaidKind.Failed, new SingerException("the acoustic model failed").Problem.Kind);

    /// <summary>Says something of the first note of every phrase it sings, and fails on a phrase of two notes at its second.</summary>
    private sealed class SaysOfEachPhrase : ISinger
    {
        public string Name => "fake/voice";

        public Task<SungAudio> SingAsync(SungScore score, CancellationToken ct = default)
        {
            SingReport.Say(Said.Of(SaidKind.UnknownSetting, $"first of {score.Notes[0].Lyric}", [0], ("name", "x")));
            if (score.Notes.Count == 2)
            {
                throw new SingerException(Said.Of(SaidKind.NoSound, "no sound", [1]));
            }
            return Task.FromResult(new SungAudio(new float[(int)(score.End * 1000)], 1000));
        }
    }

    [Fact]
    public async Task WhatIsSaidOfAPhraseSungAlone_SpeaksOfTheWholeScoresNotes()
    {
        using var singer = new PhrasedSinger(new SaysOfEachPhrase());
        var told = new List<Said>();
        var e = await Assert.ThrowsAsync<SingerException>(async () =>
        {
            using (SingReport.ListenNotes(told.Add))
            {
                // Three phrases (a rest between each): notes 0, 1, and 2 and 3.
                await singer.SingAsync(new SungScore([
                    new SungNote(0, 0.5, 60, "a"), new SungNote(2, 0.5, 60, "b"),
                    new SungNote(4, 0.5, 60, "c"), new SungNote(4.5, 0.5, 60, "d"),
                ]));
            }
        });
        Assert.Equal([[0], [1], [2]], told.Select(s => s.Notes.ToArray()));
        Assert.Equal(SaidKind.NoSound, e.Problem.Kind);
        Assert.Equal([3], e.Problem.Notes);
    }
}
