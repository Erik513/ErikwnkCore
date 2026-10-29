using System.Net;
using System.Net.Http;

namespace ErikwnkCore.Updater.Tests;

public sealed class GitHubUpdateCheckerTests
{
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

    private static GitHubUpdateChecker CheckerFor(Func<HttpResponseMessage> respond)
    {
        return new GitHubUpdateChecker("owner", "repo", new HttpClient(new StubHandler(respond)));
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(json) };
    }

    [Fact]
    public async Task ANewerRelease_IsAvailable_WithItsNotesAndTheExe()
    {
        GitHubUpdateChecker checker = CheckerFor(() => Json(
            """{"tag_name":"v1.2.0","html_url":"https://example.com/r","body":"- faster\n- fixed","assets":[{"name":"app.exe","browser_download_url":"https://example.com/app.exe"}]}"""));

        UpdateCheck check = await checker.CheckAsync(new Version(1, 1, 0), CancellationToken.None);

        Assert.Equal(UpdateCheckStatus.Available, check.Status);
        Assert.Equal(new Version(1, 2, 0), check.Result!.LatestVersion);
        Assert.Equal("- faster\n- fixed", check.Result.ReleaseNotes);
        Assert.Equal("https://example.com/app.exe", check.Result.DownloadUrl);
    }

    [Fact]
    public async Task AReleaseThatIsNotNewer_OrNotAVersion_OrNoReleaseAtAll_IsUpToDate()
    {
        UpdateCheck same = await CheckerFor(() => Json("""{"tag_name":"v1.1.0","html_url":"https://example.com/r"}""")).CheckAsync(new Version(1, 1, 0), CancellationToken.None);
        UpdateCheck odd = await CheckerFor(() => Json("""{"tag_name":"nightly","html_url":"https://example.com/r"}""")).CheckAsync(new Version(1, 1, 0), CancellationToken.None);
        UpdateCheck none = await CheckerFor(() => Json("""{"message":"Not Found"}""", HttpStatusCode.NotFound)).CheckAsync(new Version(1, 1, 0), CancellationToken.None);

        Assert.Equal(UpdateCheckStatus.UpToDate, same.Status);
        Assert.Equal(UpdateCheckStatus.UpToDate, odd.Status);
        Assert.Equal(UpdateCheckStatus.UpToDate, none.Status);
        Assert.Null(same.Result);
    }

    [Fact]
    public async Task ABrokenAnswer_AServerError_AnException_AndACancelledCheck_AreFailed_NeverThrown()
    {
        UpdateCheck error = await CheckerFor(() => Json("{}", HttpStatusCode.InternalServerError)).CheckAsync(new Version(1, 0, 0), CancellationToken.None);
        UpdateCheck limited = await CheckerFor(() => Json("{}", HttpStatusCode.Forbidden)).CheckAsync(new Version(1, 0, 0), CancellationToken.None);
        UpdateCheck malformed = await CheckerFor(() => Json("not json")).CheckAsync(new Version(1, 0, 0), CancellationToken.None);
        UpdateCheck noTag = await CheckerFor(() => Json("""{"html_url":"https://example.com/r"}""")).CheckAsync(new Version(1, 0, 0), CancellationToken.None);
        UpdateCheck thrown = await CheckerFor(() => throw new HttpRequestException("offline")).CheckAsync(new Version(1, 0, 0), CancellationToken.None);

        using CancellationTokenSource cancelled = new();
        cancelled.Cancel();
        UpdateCheck cancelledCheck = await CheckerFor(() => Json("{}")).CheckAsync(new Version(1, 0, 0), cancelled.Token);

        foreach (UpdateCheck check in new[] { error, limited, malformed, noTag, thrown, cancelledCheck })
        {
            Assert.Equal(UpdateCheckStatus.Failed, check.Status);
            Assert.Null(check.Result);
        }
    }

    [Fact]
    public async Task TheOldMethod_StillGivesNullForEverythingButANewerRelease_AndTheNotesWhenThereAreNone_AreNull()
    {
        UpdateCheckResult? failed = await CheckerFor(() => Json("{}", HttpStatusCode.InternalServerError)).CheckForUpdateAsync(new Version(1, 0, 0), CancellationToken.None);
        UpdateCheckResult? upToDate = await CheckerFor(() => Json("""{"tag_name":"v1.0.0","html_url":"https://example.com/r"}""")).CheckForUpdateAsync(new Version(1, 0, 0), CancellationToken.None);
        UpdateCheckResult? newer = await CheckerFor(() => Json("""{"tag_name":"v1.0.1","html_url":"https://example.com/r"}""")).CheckForUpdateAsync(new Version(1, 0, 0), CancellationToken.None);

        Assert.Null(failed);
        Assert.Null(upToDate);
        Assert.NotNull(newer);
        Assert.Null(newer!.ReleaseNotes);
        Assert.Null(newer.DownloadUrl);
    }
}