// Copyright 2026 Yoshifumi Tsuda
// Licensed under the Apache License, Version 2.0. See LICENSE in the repository root.

using Xunit;

namespace Cantoria.Tests;

/// <summary>The credit a voice's terms ask of a published work, by the name a singer gives itself.</summary>
public class VoiceCreditsTests
{
    [Fact]
    public void AVoiceWrittenDown_IsCredited_AsItsTermsAsk_ItsSpeakersToo()
    {
        Assert.Equal("Vocal: Chiaki", VoiceCredits.Of("diffsinger/Chiaki"));
        Assert.Equal("绮萱 (Qixuan), DiffSinger; synthesised with AI", VoiceCredits.Of("diffsinger/Qixuan"));
        Assert.Equal(VoiceCredits.Of("diffsinger/Qixuan"), VoiceCredits.Of("diffsinger/Qixuan/any"));
        Assert.Equal("HTS Voice NIT SONG070 F001, Nagoya Institute of Technology (Sinsy)", VoiceCredits.Of("sinsy/nitech_jp_song070_f001"));
    }

    [Fact]
    public void EveryVoicevoxCharacter_IsCreditedByItsName_NotItsStyle()
    {
        Assert.Equal("VOICEVOX:ずんだもん", VoiceCredits.Of("voicevox/ずんだもん-ノーマル"));
        Assert.Equal("VOICEVOX:小夜/SAYO", VoiceCredits.Of("voicevox/小夜/SAYO-ノーマル"));
    }

    [Fact]
    public void AVoiceNotWrittenDown_HasNone()
    {
        Assert.Null(VoiceCredits.Of("diffsinger/TIGER"));
        Assert.Null(VoiceCredits.Of("sinsy/someone_else"));
        Assert.Null(VoiceCredits.Of("utau/重音テト"));
        Assert.Null(VoiceCredits.Of("voicevox/nostyle"));
        Assert.Null(VoiceCredits.Of("Chiaki"));
    }
}
