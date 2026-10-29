namespace ErikwnkCore.Updater;

/// <summary>How a check for an update ended.</summary>
public enum UpdateCheckStatus
{
    /// <summary>The program is up to date (the latest release is not newer, or there is no release yet).</summary>
    UpToDate,

    /// <summary>A newer release exists: <see cref="UpdateCheck.Result"/> describes it.</summary>
    Available,

    /// <summary>The check did not work (offline, rate limited, a malformed answer, too slow): nothing is known.</summary>
    Failed
}

/// <summary>The answer of a check for an update, which - unlike a plain null - tells "up to date" from "the check failed".</summary>
/// <param name="Status">How the check ended.</param>
/// <param name="Result">The newer release when <paramref name="Status"/> is <see cref="UpdateCheckStatus.Available"/>, else null.</param>
public sealed record UpdateCheck(UpdateCheckStatus Status, UpdateCheckResult? Result = null);