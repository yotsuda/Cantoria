// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Xunit;

namespace Cantoria.Tests;

public class DynamicsTests
{
    /// <summary>The level Lily# sends for a dynamic of this velocity: (velocity / 90)².</summary>
    private static double LevelOf(int velocity) => Math.Pow(velocity / 90.0, 2);

    [Fact]
    public void LilySharpsLevels_AreMfAt0_Ff1_PpMinus1()
    {
        Assert.Equal(0, Dynamics.Of(null));
        Assert.Equal(0, Dynamics.Of(LevelOf(86)), 2);      // mf
        Assert.Equal(1, Dynamics.Of(LevelOf(102)), 2);     // ff
        Assert.Equal(-1, Dynamics.Of(LevelOf(62)), 2);     // pp
        Assert.InRange(Dynamics.Of(LevelOf(95)), 0.5, 0.7);     // f
        Assert.InRange(Dynamics.Of(LevelOf(70)), -0.7, -0.5);   // p
        Assert.Equal(-Dynamics.Most, Dynamics.Of(0.01));
    }

    [Fact]
    public void AScoreWithNoLevels_HasNoFrames()
    {
        Assert.Null(Dynamics.Frames([new SungNote(0, 1, 60, "a")], 100, 10, 0));
        Assert.Equal("", Dynamics.KeyOf([new SungNote(0, 1, 60, "a")]));
    }

    [Fact]
    public void EachNote_HoldsItsDynamic_ASwellGoesAcross_ARestKeepsTheOneBefore_AndAChangeIsEased()
    {
        var notes = new[]
        {
            new SungNote(0.5, 1, 60, "a", Level: LevelOf(62)),                          // pp from before its start
            new SungNote(1.5, 1, 60, "b", Level: LevelOf(62), LevelEnd: LevelOf(102)),  // pp < ff
            new SungNote(3, 0.5, 60, "c", Level: LevelOf(102)),                          // after a rest
        };
        var f = Dynamics.Frames(notes, 400, 10, 0)!;       // 10 ms frames from 0
        Assert.Equal(-1, f[10], 2);
        Assert.Equal(-1, f[100], 2);
        Assert.InRange(f[200], -0.2, 0.2);                 // the middle of the swell
        Assert.Equal(1, f[280], 2);                        // the rest holds where the swell came to
        Assert.Equal(1, f[320], 2);
        Assert.True(f[150] > f[140], "the swell rises at once, eased");
    }

    [Fact]
    public void ThePhraseKey_ChangesWithTheLevels()
    {
        var pp = Dynamics.KeyOf([new SungNote(0, 1, 60, "a", Level: 0.5)]);
        var ff = Dynamics.KeyOf([new SungNote(0, 1, 60, "a", Level: 1.4)]);
        Assert.NotEqual("", pp);
        Assert.NotEqual(pp, ff);
    }
}
