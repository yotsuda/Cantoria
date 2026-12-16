using Xunit;

namespace Cantoria.Tests;

public class KanaTests
{
    private static SungScore Score(params string?[] lyrics)
        => new(lyrics.Select((l, i) => new SungNote(i, 1, 60, l, Melisma: l is null)).ToList());

    [Fact]
    public void Kana_IsSung() => Assert.Null(Kana.NotKanaProblem(Score("か", "ガ", "きゃ", "ん", "っ", "ー", null), "Sinsy"));

    [Fact]
    public void Punctuation_IsLeftToTheEngine() => Assert.Null(Kana.NotKanaProblem(Score("さ、", "く。"), "Sinsy"));

    [Fact]
    public void Other_Letters_AreNamed_Once_Each()
        => Assert.Equal("Sinsy sings kana, and 3 syllable(s) are not: fro, g, frog",
            Kana.NotKanaProblem(Score("fro", "g", "frog", "frog", "か"), "Sinsy")?.Message);

    [Fact]
    public void Kanji_IsNotKana() => Assert.Contains("漢", Kana.NotKanaProblem(Score("漢"), "Sinsy")!.Message);

    [Fact]
    public void ALongList_IsCut()
        => Assert.EndsWith("a, b, c, d, e, f, g, h, …", Kana.NotKanaProblem(Score("a", "b", "c", "d", "e", "f", "g", "h", "i"), "Sinsy")!.Message);
}
