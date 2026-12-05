namespace Prismstrap
{
    /// <summary>
    /// Downloads an update and only returns it once its SHA-256 matches the checksum the release publishes.
    /// A release without a checksum is not installed automatically: the person is sent to the download page instead.
    /// </summary>
    internal static class SelfUpdater
    {
        // kept for the life of the process: the lock must not be released by garbage collection
        private static InterProcessLock? _updaterLock;

        public class UpdateException : Exception
        {
            public UpdateException(string message) : base(message) { }
        }

        /// <returns>The path of the verified program, inside the temporary updates folder.</returns>
        public static async Task<string> DownloadVerifiedAsync(Models.APIs.GitHub.GithubRelease release)
        {
            const string LOG_IDENT = "SelfUpdater::DownloadVerifiedAsync";

            var asset = UpdateChecker.SelectExecutable(release, "Prismstrap")
                ?? throw new UpdateException("The release does not have exactly one Prismstrap-vX.Y.Z.exe file");

            if (!UpdateChecker.IsTrustedDownloadUrl(asset.BrowserDownloadUrl, App.ProjectRepository))
                throw new UpdateException($"Refusing to download from {asset.BrowserDownloadUrl}");

            string? expected = UpdateChecker.ParseSha256Digest(asset.Digest);

            if (expected is null)
            {
                var checksumAsset = UpdateChecker.SelectChecksumFile(release, asset);

                if (checksumAsset is not null && UpdateChecker.IsTrustedDownloadUrl(checksumAsset.BrowserDownloadUrl, App.ProjectRepository))
                {
                    var response = await App.HttpClient.GetAsync(checksumAsset.BrowserDownloadUrl);
                    response.EnsureSuccessStatusCode();

                    expected = UpdateChecker.ParseChecksumFile(await response.Content.ReadAsStringAsync(), asset.Name);
                }
            }

            if (expected is null)
                throw new UpdateException("The release does not publish a SHA-256 checksum for its program");

            Directory.CreateDirectory(Paths.TempUpdates);

            string finalPath = Path.Combine(Paths.TempUpdates, asset.Name);
            string partPath = finalPath + ".part";

            App.Logger.WriteLine(LOG_IDENT, $"Downloading {asset.Name}...");

            using (var response = await App.HttpClient.GetAsync(asset.BrowserDownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();

                await using var file = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None);
                await response.Content.CopyToAsync(file);
            }

            if (!UpdateChecker.HashMatches(partPath, expected))
            {
                try { File.Delete(partPath); } catch (IOException) { }

                throw new UpdateException("The downloaded file does not match the published SHA-256 checksum");
            }

            File.Move(partPath, finalPath, overwrite: true);

            App.Logger.WriteLine(LOG_IDENT, $"Verified {asset.Name} (sha256 {expected})");

            return finalPath;
        }

        /// <summary>Starts the verified program in upgrade mode. The caller must end this process right afterwards.</summary>
        public static void StartUpgrade(string programPath, IEnumerable<string> extraArguments)
        {
            ProcessStartInfo startInfo = new() { FileName = programPath };

            startInfo.ArgumentList.Add("-upgrade");

            foreach (string arg in extraArguments)
                startInfo.ArgumentList.Add(arg);

            // held until this process ends, so the new copy waits for us to finish before it replaces the installed program
            _updaterLock = new InterProcessLock("AutoUpdater");

            Process.Start(startInfo);
        }
    }
}
