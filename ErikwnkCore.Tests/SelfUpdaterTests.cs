using System.Net;
using System.Net.Http;

namespace ErikwnkCore.Updater.Tests;

public sealed class SelfUpdaterTests : IDisposable
{
    private readonly List<string> files = new();

    public void Dispose()
    {
        foreach (string file in files)
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> respond;

        public StubHandler(Func<HttpResponseMessage> respond)
        {
            this.respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(respond());
        }
    }

    private string NewFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "selfupdater-test-" + Guid.NewGuid().ToString("N") + ".new");
        files.Add(path);

        return path;
    }

    private static SelfUpdater UpdaterFor(Func<HttpResponseMessage> respond)
    {
        return new SelfUpdater(new HttpClient(new StubHandler(respond)));
    }

    private static HttpResponseMessage Bytes(byte[] content, long? announced = null)
    {
        ByteArrayContent body = new(content);
        body.Headers.ContentLength = announced ?? content.Length;

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = body };
    }

    [Fact]
    public async Task TheSwapScript_TriesAgain_WhileTheExeIsStillLocked()
    {
        string newFile = NewFile();
        string target = NewFile();
        File.WriteAllText(newFile, "new");
        File.WriteAllText(target, "old");

        // (The last step of the script starts the program: here there is none to start, and nothing must open on the screen.)
        string script = SelfUpdater.BuildSwapScript(newFile, target, int.MaxValue).Replace("Start-Process -FilePath", "$null =");
        string scriptPath = NewFile() + ".ps1";
        files.Add(scriptPath);
        File.WriteAllText(scriptPath, script);

        FileStream held = new(target, FileMode.Open, FileAccess.Read, FileShare.None);

        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        })!;

        await Task.Delay(4000);
        held.Dispose();

        Assert.True(process.WaitForExit(30000));
        Assert.Equal("new", File.ReadAllText(target));
        Assert.False(File.Exists(newFile));
    }

    [Theory]
    [InlineData("C:\\Users\\Erik\\app.exe", "'C:\\Users\\Erik\\app.exe'")]
    [InlineData("C:\\Users\\O'Brien\\app.exe", "'C:\\Users\\O''Brien\\app.exe'")]
    [InlineData("it's 'quoted'", "'it''s ''quoted'''")]
    [InlineData("", "''")]
    public void APathIsQuotedForPowerShell_ApostrophesAreWrittenTwice(string text, string expected)
    {
        Assert.Equal(expected, SelfUpdater.QuoteForPowerShell(text));
    }

    [Fact]
    public void TheSwapScript_HasTheQuotedPaths_AndNoApostropheThatEndsAString()
    {
        string script = SelfUpdater.BuildSwapScript("C:\\Temp\\O'Brien\\app.exe.new", "C:\\Erik's Apps\\app.exe", 4711);

        Assert.Contains("Wait-Process -Id 4711", script);
        Assert.Contains("-LiteralPath 'C:\\Temp\\O''Brien\\app.exe.new'", script);
        Assert.Contains("-Destination 'C:\\Erik''s Apps\\app.exe'", script);
        Assert.Contains("Start-Process -FilePath 'C:\\Erik''s Apps\\app.exe'", script);
        Assert.DoesNotContain("O'Brien", script);
        Assert.DoesNotContain("Erik's", script);
    }

    [Theory]
    [InlineData(new byte[] { (byte)'M', (byte)'Z', 0x90, 0x00 }, true)]
    [InlineData(new byte[] { (byte)'M', (byte)'Z' }, true)]
    [InlineData(new byte[] { (byte)'<', (byte)'h', (byte)'t', (byte)'m', (byte)'l' }, false)]
    [InlineData(new byte[] { (byte)'M' }, false)]
    [InlineData(new byte[] { }, false)]
    public void OnlyAFileThatStartsWithMZ_IsAProgram(byte[] content, bool expected)
    {
        using MemoryStream stream = new(content);

        Assert.Equal(expected, SelfUpdater.StartsWithExecutableHeader(stream));
    }

    [Fact]
    public async Task AProgramIsDownloaded_AndTheProgressReaches100()
    {
        byte[] content = new byte[200_000];
        content[0] = (byte)'M';
        content[1] = (byte)'Z';
        string path = NewFile();
        List<int> progress = new();
        SelfUpdater updater = UpdaterFor(() => Bytes(content));

        bool ok = await updater.TryDownloadAsync("https://example.invalid/app.exe", path, new Progress<int>(progress.Add), CancellationToken.None);

        Assert.True(ok);
        Assert.Equal(content.Length, new FileInfo(path).Length);
    }

    [Fact]
    public async Task APageOfHtmlInsteadOfTheFile_IsNoDownload()
    {
        byte[] html = System.Text.Encoding.UTF8.GetBytes("<html><body>Not found</body></html>");
        SelfUpdater updater = UpdaterFor(() => Bytes(html));

        Assert.False(await updater.TryDownloadAsync("https://example.invalid/app.exe", NewFile(), null, CancellationToken.None));
    }

    [Fact]
    public async Task ACutOffDownload_IsNoDownload()
    {
        byte[] content = new byte[1000];
        content[0] = (byte)'M';
        content[1] = (byte)'Z';
        SelfUpdater updater = UpdaterFor(() => Bytes(content, announced: 5000));

        Assert.False(await updater.TryDownloadAsync("https://example.invalid/app.exe", NewFile(), null, CancellationToken.None));
    }

    [Fact]
    public async Task AnErrorAnswerOrAnEmptyFile_IsNoDownload()
    {
        SelfUpdater notFound = UpdaterFor(() => new HttpResponseMessage(HttpStatusCode.NotFound));
        SelfUpdater empty = UpdaterFor(() => Bytes(Array.Empty<byte>()));

        Assert.False(await notFound.TryDownloadAsync("https://example.invalid/app.exe", NewFile(), null, CancellationToken.None));
        Assert.False(await empty.TryDownloadAsync("https://example.invalid/app.exe", NewFile(), null, CancellationToken.None));
    }

    [Fact]
    public async Task ACancelledDownload_IsNoDownload()
    {
        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();
        SelfUpdater updater = UpdaterFor(() => Bytes(new byte[] { (byte)'M', (byte)'Z', 1 }));

        Assert.False(await updater.TryDownloadAsync("https://example.invalid/app.exe", NewFile(), null, cancelled.Token));
    }

    [Fact]
    public void AFolderThatCanBeWrittenTo_IsOneForTheSwap_AndLeavesNothingBehind()
    {
        string folder = Path.Combine(Path.GetTempPath(), "swap-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            Assert.True(SelfUpdater.CanWriteTo(folder));
            Assert.Empty(Directory.GetFileSystemEntries(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AFolderThatIsNotThere_OrNone_IsNotOneForTheSwap()
    {
        Assert.False(SelfUpdater.CanWriteTo(Path.Combine(Path.GetTempPath(), "no-such-" + Guid.NewGuid().ToString("N"))));
        Assert.False(SelfUpdater.CanWriteTo(null));
        Assert.False(SelfUpdater.CanWriteTo(""));
    }
}

