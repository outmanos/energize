using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Energize.Services;

public sealed record UpdateCheckResult(
    bool Succeeded,
    bool UpdateAvailable,
    string Message,
    string CurrentVersion,
    string? LatestVersion = null,
    string? ReleaseUrl = null,
    string? DownloadUrl = null,
    string? DownloadName = null,
    string? DownloadSha256 = null,
    long? DownloadSize = null);

public static class UpdateService
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/outmanos/energize/releases/latest";
    private static readonly HttpClient Client = CreateClient();
    private static readonly HttpClient DownloadClient = CreateDownloadClient();

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var currentVersion = GetCurrentVersion();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

            using var response = await Client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult(
                    Succeeded: true,
                    UpdateAvailable: false,
                    Message: "The public release feed is not available yet.",
                    CurrentVersion: currentVersion.ToString(3));
            }

            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    Succeeded: false,
                    UpdateAvailable: false,
                    Message: $"Update check failed ({(int)response.StatusCode}).",
                    CurrentVersion: currentVersion.ToString(3));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = document.RootElement;
            var tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() : null;
            var releaseUrl = root.TryGetProperty("html_url", out var urlElement) ? urlElement.GetString() : null;
            var releaseName = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;

            if (!TryParseVersion(tag, out var latestVersion))
            {
                return new UpdateCheckResult(
                    Succeeded: false,
                    UpdateAvailable: false,
                    Message: "The latest release does not have a recognizable version tag.",
                    CurrentVersion: currentVersion.ToString(3),
                    ReleaseUrl: releaseUrl);
            }

            string? downloadUrl = null;
            string? downloadName = null;
            string? downloadSha256 = null;
            long? downloadSize = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var assetName = asset.TryGetProperty("name", out var assetNameElement)
                        ? assetNameElement.GetString()
                        : null;
                    if (string.IsNullOrWhiteSpace(assetName) ||
                        !assetName.StartsWith("Energize-Setup-", StringComparison.OrdinalIgnoreCase) ||
                        !assetName.EndsWith("-x64.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    downloadName = assetName;
                    downloadUrl = asset.TryGetProperty("browser_download_url", out var downloadUrlElement)
                        ? downloadUrlElement.GetString()
                        : null;
                    downloadSize = asset.TryGetProperty("size", out var sizeElement) && sizeElement.TryGetInt64(out var size)
                        ? size
                        : null;
                    var digest = asset.TryGetProperty("digest", out var digestElement)
                        ? digestElement.GetString()
                        : null;
                    if (!string.IsNullOrWhiteSpace(digest) && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                        downloadSha256 = digest["sha256:".Length..];
                    break;
                }
            }
            var available = latestVersion > currentVersion;
            var displayVersion = latestVersion.ToString(3);
            var message = available
                ? $"Energize {displayVersion} is available."
                : $"You are up to date ({currentVersion.ToString(3)}).";
            if (!string.IsNullOrWhiteSpace(releaseName) && available)
                message += $" {releaseName}";

            return new UpdateCheckResult(
                Succeeded: true,
                UpdateAvailable: available,
                Message: message,
                CurrentVersion: currentVersion.ToString(3),
                LatestVersion: displayVersion,
                ReleaseUrl: releaseUrl,
                DownloadUrl: downloadUrl,
                DownloadName: downloadName,
                DownloadSha256: downloadSha256,
                DownloadSize: downloadSize);
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheckResult(false, false, "Update check timed out.", currentVersion.ToString(3));
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(false, false, $"Update check failed: {ex.Message}", currentVersion.ToString(3));
        }
    }

    public static async Task<string> DownloadInstallerAsync(
        UpdateCheckResult update,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl) || string.IsNullOrWhiteSpace(update.DownloadName))
            throw new InvalidOperationException("This release does not include a downloadable Windows installer.");

        var updatesDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Energize",
            "Updates");
        Directory.CreateDirectory(updatesDirectory);

        var fileName = Path.GetFileName(update.DownloadName);
        var destinationPath = Path.Combine(updatesDirectory, fileName);
        var temporaryPath = Path.Combine(updatesDirectory, $"{fileName}.{Guid.NewGuid():N}.download");

            foreach (var staleDownload in Directory.EnumerateFiles(updatesDirectory, "*.download"))
            {
                try { File.Delete(staleDownload); }
                catch { }
            }

        try
        {
            using var response = await DownloadClient.GetAsync(
                update.DownloadUrl,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? update.DownloadSize;
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using (var output = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true))
            {

            var buffer = new byte[81920];
            long bytesRead = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                bytesRead += read;
                if (totalBytes is > 0)
                    progress?.Report((double)bytesRead / totalBytes.Value);
            }

            await output.FlushAsync(cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(update.DownloadSha256))
            {
                await using var downloaded = File.OpenRead(temporaryPath);
                var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(downloaded, cancellationToken));
                if (!string.Equals(actualHash, update.DownloadSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The downloaded update did not match the published SHA-256 digest.");
            }

            File.Move(temporaryPath, destinationPath, overwrite: true);
            progress?.Report(1);
            return destinationPath;
        }
        catch
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
            throw;
        }
    }
    private static HttpClient CreateDownloadClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Energize/1.0 (https://github.com/outmanos/energize)");
        return client;
    }
    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Energize/1.0 (https://github.com/outmanos/energize)");
        return client;
    }

    private static Version GetCurrentVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null
            ? new Version(1, 0, 0)
            : new Version(version.Major, version.Minor, Math.Max(0, version.Build));
    }

    private static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
            return false;

        var value = tag.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
            value = value[1..];
        if (!Version.TryParse(value, out var parsed))
            return false;
        version = parsed;
        return true;
    }
}
