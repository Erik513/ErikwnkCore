namespace ErikwnkCore.Tests;

[Collection("AppLocalization")]
public class AppLocalizationProblemTests : IDisposable
{
    public AppLocalizationProblemTests()
    {
        AppLocalization.Clear();
    }

    public void Dispose()
    {
        AppLocalization.Clear();
    }

    private static void Register(Dictionary<string, string> english, Dictionary<string, string> german)
    {
        AppLocalization.Register(AppLanguage.English, english);
        AppLocalization.Register(AppLanguage.German, german);
    }

    [Fact]
    public void NoRegisteredTexts_AreAProblem()
    {
        Assert.Single(AppLocalization.FindProblems());
    }

    [Fact]
    public void CompleteTables_HaveNoProblems()
    {
        Register(
            new Dictionary<string, string> { ["Hello"] = "Hello {0}", ["Bye"] = "Bye" },
            new Dictionary<string, string> { ["Hello"] = "Hallo {0}", ["Bye"] = "Tschüss" });

        Assert.Empty(AppLocalization.FindProblems());
        Assert.Empty(AppLocalization.FindProblems(new[] { "Hello", "Bye" }));
    }

    [Fact]
    public void AMissingText_AnEmptyOne_AndOtherPlaceholders_AreNamed()
    {
        Register(
            new Dictionary<string, string> { ["OnlyEnglish"] = "x", ["Empty"] = "text", ["Count"] = "{0} of {1}" },
            new Dictionary<string, string> { ["Empty"] = " ", ["Count"] = "{0} von" });

        IReadOnlyList<string> problems = AppLocalization.FindProblems();

        Assert.Contains("No German text: OnlyEnglish", problems);
        Assert.Contains("Empty German text: Empty", problems);
        Assert.Contains(problems, problem => problem.StartsWith("The placeholders differ") && problem.EndsWith(": Count"));
        Assert.Equal(3, problems.Count);
    }

    [Fact]
    public void WithTheKeysOfTheProgram_AKeyWithoutAText_AndATextWithoutAKey_AreNamed()
    {
        Register(
            new Dictionary<string, string> { ["A"] = "a", ["Old"] = "old" },
            new Dictionary<string, string> { ["A"] = "a", ["Old"] = "alt" });

        IReadOnlyList<string> problems = AppLocalization.FindProblems(new[] { "A", "New" });

        Assert.Contains("Text without a key of the program: Old", problems);
        Assert.Contains("No English text: New", problems);
        Assert.Contains("No German text: New", problems);
    }
}
