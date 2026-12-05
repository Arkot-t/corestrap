using System.Security.Cryptography;
using System.Text.RegularExpressions;

using Prismstrap.Models.APIs.GitHub;

namespace Prismstrap
{
    /// <summary>
    /// The decisions of the updater, kept apart from the network and the user interface so they can be tested:
    /// which release is the newest, which of its files is the program, what checksum it must have, and whether a file matches.
    ///
    /// Prismstrap is below 1.0 while it is in pre-release: GitHub's "latest release" address skips pre-releases, so
    /// the updater lists the releases itself and, while the running version starts with 0, includes pre-releases.
    /// From 1.0 on, only full releases are offered.
    /// </summary>
    public static class UpdateChecker
    {
        private static readonly Regex Sha256Hex = new("^[0-9a-f]{64}$", RegexOptions.Compiled);

        /// <summary>"v0.1.0", "0.1.0+abc123" and "v0.1.0-pre.2" all give 0.1.0.0. Anything else gives null.</summary>
        public static Version? ParseVersion(string? tag)
        {
            if (String.IsNullOrWhiteSpace(tag))
                return null;

            string text = tag.Trim();

            if (text.StartsWith('v') || text.StartsWith('V'))
                text = text[1..];

            int cut = text.IndexOfAny(new[] { '+', '-' });
            if (cut != -1)
                text = text[..cut];

            // "1" or "1.2.3.4.5" are not versions we publish
            int dots = text.Count(c => c == '.');
            if (dots < 1 || dots > 3 || !Regex.IsMatch(text, @"^\d+(\.\d+)+$"))
                return null;

            if (!Version.TryParse(text, out Version? version))
                return null;

            // "0.1" and "0.1.0" are the same version; System.Version would call the first one older
            return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
        }

        /// <summary>While the program is a 0.x version, pre-releases are part of the normal release line.</summary>
        public static bool IncludePrereleases(Version current) => current.Major == 0;

        /// <summary>The newest published release the running version may be offered. Drafts and unparsable tags never count.</summary>
        public static GithubRelease? PickLatest(IEnumerable<GithubRelease>? releases, Version current)
        {
            bool includePrereleases = IncludePrereleases(current);

            return (releases ?? Enumerable.Empty<GithubRelease>())
                .Where(r => r is not null && !r.Draft && (includePrereleases || !r.Prerelease) && r.Assets is not null)
                .Select(r => (Release: r, Version: ParseVersion(r.TagName)))
                .Where(x => x.Version is not null)
                .OrderByDescending(x => x.Version)
                .Select(x => x.Release)
                .FirstOrDefault();
        }

        /// <summary>
        /// The one file named like "Prismstrap-v0.1.0.exe". If there is none, or more than one, there is no safe choice: null.
        /// </summary>
        public static GithubReleaseAsset? SelectExecutable(GithubRelease release, string projectName)
        {
            var pattern = new Regex($@"^{Regex.Escape(projectName)}-v\d+\.\d+\.\d+(\.\d+)?\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            var matches = (release.Assets ?? new()).Where(a => a?.Name is not null && pattern.IsMatch(a.Name)).ToList();

            return matches.Count == 1 ? matches[0] : null;
        }

        /// <summary>The "name.exe.sha256" file published next to the program, if any.</summary>
        public static GithubReleaseAsset? SelectChecksumFile(GithubRelease release, GithubReleaseAsset executable) =>
            (release.Assets ?? new()).FirstOrDefault(a => a?.Name is not null && a.Name.Equals(executable.Name + ".sha256", StringComparison.OrdinalIgnoreCase));

        /// <summary>The download must come from this project's own releases over HTTPS, nowhere else.</summary>
        public static bool IsTrustedDownloadUrl(string? url, string repository)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
                return false;

            return uri.Scheme == Uri.UriSchemeHttps
                && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                && uri.IsDefaultPort
                && String.IsNullOrEmpty(uri.UserInfo)
                && uri.AbsolutePath.StartsWith($"/{repository}/releases/download/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>"sha256:ABC..." gives the lowercase hex, or null when it is not a SHA-256 digest.</summary>
        public static string? ParseSha256Digest(string? digest)
        {
            if (digest is null || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                return null;

            string hex = digest["sha256:".Length..].Trim().ToLowerInvariant();

            return Sha256Hex.IsMatch(hex) ? hex : null;
        }

        /// <summary>
        /// Reads the contents of a ".sha256" file: either "hex  filename" (the format of sha256sum) or only the hex.
        /// A line for a different file name is ignored.
        /// </summary>
        public static string? ParseChecksumFile(string? contents, string fileName)
        {
            foreach (string raw in (contents ?? "").Split('\n'))
            {
                string[] parts = raw.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length == 0)
                    continue;

                string hex = parts[0].ToLowerInvariant();

                if (!Sha256Hex.IsMatch(hex))
                    continue;

                if (parts.Length == 1)
                    return hex;

                string name = parts[1].TrimStart('*');

                if (name.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                    return hex;
            }

            return null;
        }

        public static string ComputeSha256(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            using var sha256 = SHA256.Create();
            return Convert.ToHexString(sha256.ComputeHash(stream)).ToLowerInvariant();
        }

        /// <summary>True only when the file exists and its SHA-256 equals the expected value.</summary>
        public static bool HashMatches(string filePath, string? expectedHex)
        {
            if (expectedHex is null || !Sha256Hex.IsMatch(expectedHex.ToLowerInvariant()) || !File.Exists(filePath))
                return false;

            return String.Equals(ComputeSha256(filePath), expectedHex, StringComparison.OrdinalIgnoreCase);
        }
    }
}
