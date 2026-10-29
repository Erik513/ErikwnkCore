namespace ErikwnkCore.Updater;

/// <summary>A newer release: its version, the page of the release, the exe to download (if one is attached) and the text the author wrote for it.</summary>
/// <param name="LatestVersion">The version of the new release.</param>
/// <param name="ReleaseUrl">The page of the release.</param>
/// <param name="DownloadUrl">The exe attached to the release; null when there is none (the page is all there is then).</param>
/// <param name="ReleaseNotes">The text of the release ("What's new"), as the author wrote it (Markdown, as GitHub has it); null or empty when there is none.</param>
public sealed record UpdateCheckResult(
    Version LatestVersion,
    string ReleaseUrl,
    string? DownloadUrl,
    string? ReleaseNotes = null);