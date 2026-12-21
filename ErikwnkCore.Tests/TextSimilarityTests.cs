namespace ErikwnkCore.Tests;

public class TextSimilarityTests
{
    [Theory]
    [InlineData("Café Crème", "Cafe Creme")]
    [InlineData("Ærø", "AEro")]
    [InlineData("Straße", "Strasse")]
    [InlineData("Łódź", "Lodz")]
    [InlineData("Đorđe", "Dorde")]
    [InlineData("Þór", "Thor")]
    [InlineData(null, "")]
    public void Diacritics_AreFolded(string? input, string expected)
    {
        Assert.Equal(expected, TextSimilarity.FoldDiacritics(input));
    }

    [Theory]
    [InlineData("Hello, World!", "helloworld")]
    [InlineData("  Ça va?  ", "cava")]
    [InlineData("Song (feat. X) 2", "songfeatx2")]
    [InlineData("!!! ???", "!!! ???")]
    [InlineData("", "")]
    public void Normalize_KeepsLettersAndDigits_AndASignOnlyTextStays(string input, string expected)
    {
        Assert.Equal(expected, TextSimilarity.Normalize(input));
    }

    [Theory]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("", "abc", 3)]
    [InlineData("abc", "", 3)]
    [InlineData("same", "same", 0)]
    [InlineData("flaw", "lawn", 2)]
    public void TheDistance_IsTheNumberOfSingleLetterChanges(string a, string b, int expected)
    {
        Assert.Equal(expected, TextSimilarity.LevenshteinDistance(a, b));
        Assert.Equal(expected, TextSimilarity.LevenshteinDistance(b, a));
    }

    [Fact]
    public void TheRatio_IsOneForTheSame_AndFallsWithTheDifference()
    {
        Assert.Equal(1.0, TextSimilarity.SimilarityRatio("Café", "CAFE!"));
        Assert.Equal(1.0, TextSimilarity.SimilarityRatio("", null));
        Assert.Equal(0.0, TextSimilarity.SimilarityRatio("abc", "xyz"));
        Assert.Equal(0.75, TextSimilarity.SimilarityRatio("abcd", "abce"), 5);
        Assert.True(TextSimilarity.SimilarityRatio("Café", "cafe", normalize: false) < 1.0);
    }
}
