using System.Diagnostics;
using System.Net.Http;

namespace ErikwnkCore.Updater;

/// <summary>
/// Downloads a new build and swaps it in for the currently running exe. Windows
/// won't let a running exe overwrite itself, so a short-lived PowerShell helper
/// does the actual file swap and relaunch after this process exits.
/// </summary>
public sealed class SelfUpdater
{
    private readonly HttpClient httpClient;

    /// <summary>Downloads through <paramref name="httpClient"/>.</summary>
    public SelfUpdater(HttpClient httpClient)
    {
        this.httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        AssemblyResolution.EnsureRegistered();
    }

    /// <summary>
    /// Whether the folder of the running exe can be written to: if not (an exe in "Program Files"), the swap helper could not replace it and the old
    /// program would start again without a word. <see cref="DownloadAndPrepareUpdateAsync"/> does not even download then.
    /// </summary>
    public static bool CanReplaceCurrentExe()
    {
        using Process currentProcess = Process.GetCurrentProcess();
        string? exePath = currentProcess.MainModule?.FileName;

        return !string.IsNullOrWhiteSpace(exePath) && CanWriteTo(Path.GetDirectoryName(exePath));
    }

    internal static bool CanWriteTo(string? directory)
    {
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return false;
        }

        string probe = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N"));

        try
        {
            using (File.Create(probe))
            {
            }

            File.Delete(probe);

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Downloads the new exe and hands off to the swap helper. Returns true once the
    /// caller should exit so the helper can complete the swap; false if the download
    /// failed, in which case nothing was changed.
    /// </summary>
    public async Task<bool> DownloadAndPrepareUpdateAsync(
        string downloadUrl,
        IProgress<int>? downloadProgress,
        CancellationToken cancellationToken)
    {
        using Process currentProcess = Process.GetCurrentProcess();
        string? currentExePath = currentProcess.MainModule?.FileName;

        if (string.IsNullOrWhiteSpace(currentExePath) || !CanWriteTo(Path.GetDirectoryName(currentExePath)))
        {
            return false;
        }

        string appName = Path.GetFileNameWithoutExtension(currentExePath);
        string updateDir = Path.Combine(Path.GetTempPath(), $"{appName}_update");
        Directory.CreateDirectory(updateDir);
        string newExePath = Path.Combine(
            updateDir,
            Path.GetFileName(currentExePath) + ".new");

        bool downloaded = await TryDownloadAsync(
                downloadUrl,
                newExePath,
                downloadProgress,
                cancellationToken)
            .ConfigureAwait(false);

        if (!downloaded)
        {
            TryDelete(newExePath);
            return false;
        }

        LaunchSwapHelper(updateDir, currentExePath!, newExePath, currentProcess.Id);
        return true;
    }

    // Every program starts with these two bytes ("MZ"): a page of HTML that a server answers instead of the file does not.
    internal static bool StartsWithExecutableHeader(Stream stream)
    {
        byte[] header = new byte[2];

        return stream.Read(header, 0, 2) == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
    }

    internal async Task<bool> TryDownloadAsync(
        string downloadUrl,
        string destinationPath,
        IProgress<int>? downloadProgress,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await httpClient
                .GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            long? totalBytes = response.Content.Headers.ContentLength;

            using Stream sourceStream = await response.Content
                .ReadAsStreamAsync()
                .ConfigureAwait(false);
            using FileStream fileStream = new(
                destinationPath,
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None);

            byte[] buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;

            while ((bytesRead = await sourceStream
                .ReadAsync(buffer, 0, buffer.Length, cancellationToken)
                .ConfigureAwait(false)) > 0)
            {
                await fileStream
                    .WriteAsync(buffer, 0, bytesRead, cancellationToken)
                    .ConfigureAwait(false);
                totalRead += bytesRead;

                if (totalBytes is > 0)
                {
                    downloadProgress?.Report((int)(totalRead * 100 / totalBytes.Value));
                }
            }

            // What came is what was announced (a cut-off download is no program), and it is a program.
            if (totalBytes is > 0 && totalRead != totalBytes.Value)
            {
                return false;
            }

            await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            fileStream.Seek(0, SeekOrigin.Begin);

            return StartsWithExecutableHeader(fileStream);
        }
        catch
        {
            return false;
        }
    }

    // A text as a PowerShell string in single quotes: a quote in it (an apostrophe in a folder name) is written twice, else it ends the string.
    internal static string QuoteForPowerShell(string text)
    {
        return "'" + text.Replace("'", "''") + "'";
    }

    internal static string BuildSwapScript(string newExePath, string targetExePath, int processId)
    {
        string newExe = QuoteForPowerShell(newExePath);
        string targetExe = QuoteForPowerShell(targetExePath);

        return $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            try { Wait-Process -Id {{processId}} -Timeout 30 } catch {}
            Start-Sleep -Milliseconds 500
            for ($i = 0; $i -lt 20; $i++) {
                try {
                    Move-Item -LiteralPath {{newExe}} -Destination {{targetExe}} -Force -ErrorAction Stop
                    break
                } catch {
                    Start-Sleep -Milliseconds 500
                }
            }
            Start-Process -FilePath {{targetExe}}
            Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force
            """;
    }

    /// <summary>
    /// Spawns a detached PowerShell script that waits for this process to exit, moves
    /// the downloaded exe over the current one, relaunches it, then deletes itself.
    /// </summary>
    private static void LaunchSwapHelper(
        string updateDir,
        string targetExePath,
        string newExePath,
        int processId)
    {
        string scriptPath = Path.Combine(updateDir, "apply-update.ps1");

        File.WriteAllText(scriptPath, BuildSwapScript(newExePath, targetExePath, processId));

        ProcessStartInfo startInfo = new()
        {
            FileName = "powershell.exe",
            Arguments =
                $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        Process.Start(startInfo);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
