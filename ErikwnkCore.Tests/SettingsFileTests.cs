namespace ErikwnkCore.Tests;

public class SettingsFileTests : IDisposable
{
    private enum Mode
    {
        Light,
        Dark
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ErikwnkCore-settings-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        AppData.Root = null;

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, true);
    }

    private string PathOf(string name) => Path.Combine(_folder, name);

    [Fact]
    public void ValuesOfEveryKind_SurviveASave_AndAReload()
    {
        var file = new SettingsFile(PathOf("a.ini"));
        DateTime when = new DateTime(2026, 12, 21, 10, 30, 0, DateTimeKind.Utc);

        file.Set("Name", "Erik = ä");
        file.Set("Count", 42);
        file.Set("Ratio", 1.5);
        file.Set("On", true);
        file.Set("Mode", Mode.Dark);
        file.Set("When", when);
        file.Set("Span", TimeSpan.FromMinutes(90));
        file.Save();

        var again = new SettingsFile(PathOf("a.ini"));

        Assert.Equal("Erik = ä", again.Get("Name", ""));
        Assert.Equal(42, again.Get("Count", 0));
        Assert.Equal(1.5, again.Get("Ratio", 0.0));
        Assert.True(again.Get("On", false));
        Assert.Equal(Mode.Dark, again.Get("Mode", Mode.Light));
        Assert.Equal(when, again.Get("When", DateTime.MinValue));
        Assert.Equal(TimeSpan.FromMinutes(90), again.Get("Span", TimeSpan.Zero));
    }

    [Fact]
    public void AMissingKey_OrATextThatDoesNotFit_GivesTheDefault()
    {
        var file = new SettingsFile(PathOf("b.ini"));
        file.Set("Count", "many");
        file.Set("Mode", "Purple");
        file.Set("On", "maybe");

        Assert.Equal(7, file.Get("Missing", 7));
        Assert.Equal(7, file.Get("Count", 7));
        Assert.Equal(Mode.Light, file.Get("Mode", Mode.Light));
        Assert.True(file.Get("On", true));
    }

    [Fact]
    public void Lists_AndTextsWithLineBreaks_AreKept()
    {
        var file = new SettingsFile(PathOf("c.ini"));
        file.SetList("History", new[] { "one", "two\nlines", "back\\slash" });
        file.Save();

        var again = new SettingsFile(PathOf("c.ini"));

        Assert.Equal(new[] { "one", "two\nlines", "back\\slash" }, again.GetList("History"));
        Assert.Empty(again.GetList("Nothing"));
    }

    [Fact]
    public void KeysTheProgramDoesNotKnow_AreKeptWhenItSaves()
    {
        string path = PathOf("d.ini");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "Known=1\nFromANewerVersion=yes\n");

        var file = new SettingsFile(path);
        file.Set("Known", 2);
        file.Save();

        Assert.Contains("FromANewerVersion=yes", File.ReadAllText(path));
        Assert.Contains("Known=2", File.ReadAllText(path));
    }

    [Fact]
    public void Changed_IsRaisedForAnotherValue_OnlyOnce_AndSaveWritesNothingWhenNothingChanged()
    {
        var file = new SettingsFile(PathOf("e.ini"));
        var keys = new List<string>();
        file.Changed += (_, e) => keys.Add(e.Key);

        file.Set("A", 1);
        file.Set("A", 1);
        file.Set("A", 2);
        file.Remove("A");
        file.Remove("A");

        Assert.Equal(new[] { "A", "A", "A" }, keys);
        Assert.True(file.Save());
    }

    [Fact]
    public void AutoSave_WritesAtOnce()
    {
        var file = new SettingsFile(PathOf("f.ini")) { AutoSave = true };

        file.Set("A", 1);

        Assert.Contains("A=1", File.ReadAllText(PathOf("f.ini")));
    }

    [Fact]
    public void AFileThatIsNoSettingsFile_GivesDefaults_AndIsCopiedBeforeTheNextSave()
    {
        string path = PathOf("g.ini");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "<xml>not settings</xml>");

        var file = new SettingsFile(path);

        Assert.Equal(5, file.Get("A", 5));
        Assert.Equal("<xml>not settings</xml>", File.ReadAllText(path + ".damaged"));
    }

    [Fact]
    public void Save_ReturnsFalse_WhereTheFileCannotBeWritten()
    {
        string path = PathOf("h.ini");
        Directory.CreateDirectory(_folder);
        var file = new SettingsFile(path);
        file.Set("A", 1);
        file.Save();
        file.Set("A", 2);

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.False(file.Save());
        }

        Assert.True(file.Save());
    }

    [Fact]
    public void RowsOfNumbers_AreKept_AndAnUnreadableOneGivesTheDefault()
    {
        SettingsFile settings = new SettingsFile(PathOf("numbers.ini"));
        settings.Set("size", new[] { 1280, 720, 1 });
        settings.Set("parts", new[] { 0.25, 0.75 });
        settings.Set("none", new int[0]);
        settings.Set("bad", "1;x");
        settings.Save();

        SettingsFile read = new SettingsFile(PathOf("numbers.ini"));

        Assert.Equal(new[] { 1280, 720, 1 }, read.Get("size", new int[0]));
        Assert.Equal(new[] { 0.25, 0.75 }, read.Get("parts", new double[0]));
        Assert.Empty(read.Get("none", new[] { 5 }));
        Assert.Equal(new[] { 5 }, read.Get("bad", new[] { 5 }));
        Assert.Throws<ArgumentException>(() => read.Set("texts", new[] { "a" }));
    }

    [Theory]
    [InlineData("settings.txt", "settings.txt")]
    [InlineData("view.settings", "view.settings")]
    [InlineData("page.sizes", "page.sizes.ini")]
    public void InAppData_TakesAWholeFileNameWithAKnownEnding(string name, string expected)
    {
        AppData.Root = _folder;

        Assert.Equal(Path.Combine(_folder, AppData.ProgramName, expected), SettingsFile.InAppData(name).Path);
    }

    [Fact]
    public void InAppData_GivesTheSameObjectForTheSameFile_InTheFolderOfTheProgram()
    {
        AppData.Root = _folder;

        SettingsFile first = SettingsFile.InAppData("shared");
        SettingsFile second = SettingsFile.InAppData("shared");

        Assert.Same(first, second);
        Assert.Equal(Path.Combine(_folder, AppData.ProgramName, "shared.ini"), first.Path);
        Assert.False(Directory.Exists(Path.Combine(_folder, AppData.ProgramName)));
        Assert.Equal(Path.Combine(_folder, AppData.ProgramName, "Cache"), AppData.Folder("Cache", create: false));
        Assert.True(Directory.Exists(AppData.Folder("Cache")));
    }

    [Fact]
    public void KnownFolders_Downloads_IsAFolderPath()
    {
        Assert.False(string.IsNullOrWhiteSpace(KnownFolders.Downloads));
        Assert.EndsWith("Downloads", KnownFolders.Downloads.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }
}
