using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ErikwnkCore.Updater;

/// <summary>
/// Checks a GitHub repo's "latest release" endpoint for a newer tagged version.
/// Failures (offline, rate limited, malformed response) are swallowed: <see cref="CheckForUpdateAsync"/> reports them as "no update found"
/// since this check is meant to be a best-effort convenience, never a hard requirement; <see cref="CheckAsync"/> tells them apart.
/// </summary>
public sealed class GitHubUpdateChecker
{
    private readonly string releasesApiUrl;
    private readonly string userAgentProductName;
    private readonly HttpClient httpClient;

    /// <summary>Looks at the releases of one GitHub repository through <paramref name="httpClient"/>.</summary>
    public GitHubUpdateChecker(
        string repositoryOwner,
        string repositoryName,
        HttpClient httpClient)
    {
        if (string.IsNullOrWhiteSpace(repositoryOwner))
        {
            throw new ArgumentException(
                "Repository owner is required.", nameof(repositoryOwner));
        }

        if (string.IsNullOrWhiteSpace(repositoryName))
        {
            throw new ArgumentException(
                "Repository name is required.", nameof(repositoryName));
        }

        this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        userAgentProductName = repositoryName;
        releasesApiUrl =
            $"https://api.github.com/repos/{repositoryOwner}/{repositoryName}/releases/latest";

        AssemblyResolution.EnsureRegistered();
    }

    /// <summary>The newer release, or null when there is none - and also when the check did not work; <see cref="CheckAsync"/> tells the two apart.</summary>
    public async Task<UpdateCheckResult?> CheckForUpdateAsync(
        Version currentVersion,
        CancellationToken cancellationToken)
    {
        return (await CheckAsync(currentVersion, cancellationToken).ConfigureAwait(false)).Result;
    }

    /// <summary>
    /// Checks for a newer release and says how it went: <see cref="UpdateCheckStatus.Available"/> with the release,
    /// <see cref="UpdateCheckStatus.UpToDate"/> (also when no release is published yet) or <see cref="UpdateCheckStatus.Failed"/>.
    /// Never throws.
    /// </summary>
    public async Task<UpdateCheck> CheckAsync(
        Version currentVersion,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, releasesApiUrl);
            request.Headers.UserAgent.Add(
                new ProductInfoHeaderValue(userAgentProductName, currentVersion.ToString()));
            request.Headers.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            using HttpResponseMessage response = await httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            // GitHub answers 404 for a repo that has no release yet.
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return new UpdateCheck(UpdateCheckStatus.UpToDate);
            }

            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheck(UpdateCheckStatus.Failed);
            }

            using Stream stream = await response.Content
                .ReadAsStreamAsync()
                .ConfigureAwait(false);
            using JsonDocument json = await JsonDocument
                .ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            JsonElement root = json.RootElement;
            string? tagName = GetString(root, "tag_name");
            string? releaseUrl = GetString(root, "html_url");
            string? downloadUrl = GetExeAssetDownloadUrl(root);
            string? releaseNotes = GetString(root, "body");

            UpdateCheckResult? result = UpdateVersionParser.TryParseNewerRelease(
                tagName,
                releaseUrl,
                downloadUrl,
                currentVersion,
                releaseNotes);

            if (result != null)
            {
                return new UpdateCheck(UpdateCheckStatus.Available, result);
            }

            // No result: an answer without a tag or a page is malformed (the check failed); a tag that is not newer (or not a version at all) is "up to date".
            return string.IsNullOrWhiteSpace(tagName) || string.IsNullOrWhiteSpace(releaseUrl)
                ? new UpdateCheck(UpdateCheckStatus.Failed)
                : new UpdateCheck(UpdateCheckStatus.UpToDate);
        }
        catch
        {
            return new UpdateCheck(UpdateCheckStatus.Failed);
        }
    }

    private static string? GetString(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
    }
    /// <summary>
    /// Finds the .exe attached to the release, if any, so it can be downloaded and
    /// swapped in automatically. Returns null (the caller then just links to the
    /// release page) if no exe asset was attached.
    /// </summary>
    private static string? GetExeAssetDownloadUrl(JsonElement releaseRoot)
    {
        if (!releaseRoot.TryGetProperty("assets", out JsonElement assets) ||
            assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = asset.TryGetProperty("name", out JsonElement nameElement)
                ? nameElement.GetString()
                : null;

            if (name is null || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (asset.TryGetProperty("browser_download_url", out JsonElement urlElement))
            {
                return urlElement.GetString();
            }
        }

        return null;
    }
}
