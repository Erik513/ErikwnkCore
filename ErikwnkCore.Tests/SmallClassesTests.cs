using System.Net;
using System.Net.Http;
using System.Reflection;
using ErikwnkCore.Updater;

namespace ErikwnkCore.Tests;

public class SmallClassesTests
{
    [Fact]
    public void TheSecondGuardOfAName_IsNotTheFirstInstance_UntilTheFirstIsGone()
    {
        string name = "ErikwnkCoreTest" + Guid.NewGuid().ToString("N");

        using (SingleInstanceGuard first = new SingleInstanceGuard(name))
        {
            SingleInstanceGuard second = new SingleInstanceGuard(name);

            Assert.True(first.IsFirstInstance);
            Assert.False(second.IsFirstInstance);
            second.Dispose();
            second.Dispose();
        }

        using SingleInstanceGuard later = new SingleInstanceGuard(name);
        Assert.True(later.IsFirstInstance);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void AGuardWithoutAName_IsRefused(string name)
    {
        Assert.Throws<ArgumentException>(() => new SingleInstanceGuard(name));
    }

    [Fact]
    public void KeepingAwake_AndLettingSleepAgain_AreNoError()
    {
        SleepPreventer.PreventSleep();
        SleepPreventer.AllowSleep();
    }

    [Fact]
    public void TheFoldersOfTheProgram_AreBelowTheRoot_AndOnlyMadeWhenAsked()
    {
        string root = Path.Combine(Path.GetTempPath(), "core-appdata-" + Guid.NewGuid().ToString("N"));
        string? before = AppData.Root;

        try
        {
            AppData.Root = root;

            string planned = AppData.Folder("Cache", create: false);
            Assert.Equal(Path.Combine(root, AppData.ProgramName, "Cache"), planned);
            Assert.False(Directory.Exists(planned));

            Assert.True(Directory.Exists(AppData.Folder("Cache")));

            // A file where the folder should be: the path still comes back.
            File.WriteAllText(Path.Combine(root, AppData.ProgramName, "taken"), "");
            Assert.EndsWith("taken", AppData.Folder("taken"));
        }
        finally
        {
            AppData.Root = before;
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void TheDownloadsFolder_IsThere()
    {
        Assert.True(Path.IsPathRooted(KnownFolders.Downloads));
    }

    [Fact]
    public void AnAssemblyAskedForInAnotherVersion_IsTakenByItsName_OthersAreNot()
    {
        AssemblyResolution.EnsureRegistered();
        AssemblyResolution.EnsureRegistered();

        Assert.Equal("System.Memory", Assembly.Load(new AssemblyName("System.Memory, Version=99.0.0.0")).GetName().Name);
        Assert.Throws<FileNotFoundException>(() => Assembly.Load(new AssemblyName("No.Such.Assembly, Version=1.0.0.0")));
    }

    private sealed class Answer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    // (Only the failing way: a download that worked would start the swap of the running program.)
    [Fact]
    public async Task AnUpdateThatCannotBeDownloaded_ChangesNothing()
    {
        SelfUpdater updater = new SelfUpdater(new HttpClient(new Answer()));

        Assert.False(await updater.DownloadAndPrepareUpdateAsync("https://example.com/app.exe", null, CancellationToken.None));
    }

    [Fact]
    public void AnUpdaterNeedsAClient()
    {
        Assert.Throws<ArgumentNullException>(() => new SelfUpdater(null!));
    }
}
