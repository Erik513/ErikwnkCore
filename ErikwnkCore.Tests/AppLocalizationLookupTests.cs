namespace ErikwnkCore.Tests;

[Collection("AppLocalization")]
public class AppLocalizationLookupTests : IDisposable
{
    public AppLocalizationLookupTests()
    {
        AppLocalization.Clear();
        AppLocalization.Language = AppLanguage.English;
    }

    public void Dispose()
    {
        AppLocalization.Language = AppLanguage.English;
        AppLocalization.Clear();
    }

    [Fact]
    public void AText_ComesInTheLanguage_ElseInEnglish_ElseAsItsKey()
    {
        AppLocalization.Register(AppLanguage.English, new Dictionary<string, string> { ["hello"] = "Hello {0}", ["only"] = "Only" });
        AppLocalization.Register(AppLanguage.German, new Dictionary<string, string> { ["hello"] = "Hallo {0}" });
        AppLocalization.Register(AppLanguage.German, null);
        int changes = 0;
        EventHandler count = (sender, e) => changes++;
        AppLocalization.LanguageChanged += count;

        try
        {
            AppLocalization.Language = AppLanguage.German;
            AppLocalization.Language = AppLanguage.German;

            Assert.Equal(1, changes);
            Assert.Equal("Hallo Ada", AppLocalization.Get("hello", "Ada"));
            Assert.Equal("Only", AppLocalization.Get("only"));
            Assert.Equal("missing", AppLocalization.Get("missing"));
            Assert.Equal("", AppLocalization.Get((string?)null));
        }
        finally
        {
            AppLocalization.LanguageChanged -= count;
        }
    }

    [Theory]
    [InlineData(AppLanguage.German, false, "31.12.2025")]
    [InlineData(AppLanguage.German, true, "31.12.2025 07:05")]
    [InlineData(AppLanguage.English, false, "2025-12-31")]
    [InlineData(AppLanguage.English, true, "2025-12-31 07:05")]
    public void ADate_IsWrittenAsTheLanguageDoes(AppLanguage language, bool time, string expected)
    {
        AppLocalization.Language = language;

        Assert.Equal(expected, AppDateFormatter.Format(new DateTime(2025, 12, 31, 7, 5, 0), time));
    }
}
