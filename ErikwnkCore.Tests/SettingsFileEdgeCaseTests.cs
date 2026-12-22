namespace ErikwnkCore.Tests;

public class SettingsFileEdgeCaseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SettingsEdge" + Guid.NewGuid().ToString("N"));

    public SettingsFileEdgeCaseTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    private string PathOf(string name) => Path.Combine(_folder, name);

    [Theory]
    [InlineData("a=b")]
    [InlineData("two\nlines")]
    [InlineData("#comment")]
    [InlineData("list[]")]
    [InlineData("")]
    public void AKeyThatWouldBreakTheFile_IsRefused(string key)
    {
        SettingsFile settings = new SettingsFile(PathOf("keys.ini"));

        Assert.Throws<ArgumentException>(() => settings.Set(key, "x"));
        Assert.Throws<ArgumentException>(() => settings.SetList(key, new[] { "x" }));
        Assert.Empty(settings.Keys);
    }

    [Fact]
    public void AnEmptyList_IsStillThereAfterReading()
    {
        SettingsFile settings = new SettingsFile(PathOf("list.ini"));
        settings.SetList("recent", new[] { "a" });
        settings.SetList("recent", Array.Empty<string>());
        settings.Save();

        SettingsFile read = new SettingsFile(PathOf("list.ini"));

        Assert.True(read.Contains("recent"));
        Assert.Empty(read.GetList("recent"));
    }

    [Fact]
    public void AFileThatCouldNotBeRead_IsNotWrittenOverByWhatTheProgramSets()
    {
        File.WriteAllLines(PathOf("locked.ini"), new[] { "kept=1", "changed=old" });
        SettingsFile settings;

        using (new FileStream(PathOf("locked.ini"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            settings = new SettingsFile(PathOf("locked.ini"));
            settings.Set("changed", "new");

            Assert.False(settings.Save());
        }

        Assert.True(settings.Save());

        SettingsFile read = new SettingsFile(PathOf("locked.ini"));
        Assert.Equal("1", read.Get("kept", ""));
        Assert.Equal("new", read.Get("changed", ""));
    }

    [Fact]
    public void ADamagedLineAmongGoodOnes_KeepsACopyOfTheFile()
    {
        File.WriteAllLines(PathOf("half.ini"), new[] { "a=1", "garbage" });

        SettingsFile settings = new SettingsFile(PathOf("half.ini"));

        Assert.Equal(1, settings.Get("a", 0));
        Assert.True(File.Exists(PathOf("half.ini.damaged")));
    }

    [Fact]
    public void FractionalNumbers_ComeBackExactly()
    {
        SettingsFile settings = new SettingsFile(PathOf("numbers.ini"));
        settings.Set("d", 0.1 + 0.2);
        settings.Set("f", 1f / 3f);
        settings.Set("many", new[] { 1.0 / 3.0 });

        Assert.Equal(0.1 + 0.2, settings.Get("d", 0.0));
        Assert.Equal(1f / 3f, settings.Get("f", 0f));
        Assert.Equal(1.0 / 3.0, settings.Get("many", Array.Empty<double>())[0]);
    }
}
