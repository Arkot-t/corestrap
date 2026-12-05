using Prismstrap.Models.APIs.GitHub;

namespace Prismstrap.Tests
{
    public class UpdateCheckerTests : IDisposable
    {
        private const string Repo = "Arkot-t/prismstrap";
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "prismstrap-update-" + Guid.NewGuid().ToString("N"));

        public UpdateCheckerTests() => Directory.CreateDirectory(_dir);

        public void Dispose() => Directory.Delete(_dir, true);

        private static GithubRelease Release(string tag, bool prerelease = false, bool draft = false, params string[] assets) => new()
        {
            TagName = tag,
            Prerelease = prerelease,
            Draft = draft,
            Assets = assets.Select(n => new GithubReleaseAsset { Name = n, BrowserDownloadUrl = $"https://github.com/{Repo}/releases/download/{tag}/{n}" }).ToList()
        };

        [Theory]
        [InlineData("v0.1.0", "0.1.0.0")]
        [InlineData("0.1.0", "0.1.0.0")]
        [InlineData("V1.2.3", "1.2.3.0")]
        [InlineData("v0.1.0+abc123", "0.1.0.0")]
        [InlineData("v0.2.0-pre.1", "0.2.0.0")]
        [InlineData("0.1", "0.1.0.0")]
        [InlineData("v1.2.3.4", "1.2.3.4")]
        public void ParsesTheTagsWePublish(string tag, string expected) =>
            Assert.Equal(Version.Parse(expected), UpdateChecker.ParseVersion(tag));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("latest")]
        [InlineData("v1")]
        [InlineData("v1.2.3.4.5")]
        [InlineData("v1.x.3")]
        [InlineData("nightly-2026")]
        public void RefusesWhatIsNotAVersion(string? tag) => Assert.Null(UpdateChecker.ParseVersion(tag));

        [Fact]
        public void ShortAndLongFormsOfTheSameVersionCompareEqual() =>
            Assert.Equal(UpdateChecker.ParseVersion("0.1"), UpdateChecker.ParseVersion("v0.1.0"));

        [Fact]
        public void PrereleasesAreOnlyOfferedWhileTheProgramIsBelowOnePointZero()
        {
            Assert.True(UpdateChecker.IncludePrereleases(new Version(0, 1, 0)));
            Assert.False(UpdateChecker.IncludePrereleases(new Version(1, 0, 0)));
            Assert.False(UpdateChecker.IncludePrereleases(new Version(2, 3, 1)));
        }

        [Fact]
        public void PicksTheHighestVersionNotTheMostRecentlyListed()
        {
            var releases = new[]
            {
                Release("v0.1.1", true, assets: "Prismstrap-v0.1.1.exe"),
                Release("v0.2.0", true, assets: "Prismstrap-v0.2.0.exe"),
                Release("v0.1.9", true, assets: "Prismstrap-v0.1.9.exe"),
            };

            Assert.Equal("v0.2.0", UpdateChecker.PickLatest(releases, new Version(0, 1, 0))!.TagName);
        }

        [Fact]
        public void IgnoresDraftsAndUnparsableTags()
        {
            var releases = new[]
            {
                Release("v0.9.0", true, draft: true, assets: "Prismstrap-v0.9.0.exe"),
                Release("nightly", true, assets: "Prismstrap-nightly.exe"),
                Release("v0.1.5", true, assets: "Prismstrap-v0.1.5.exe"),
            };

            Assert.Equal("v0.1.5", UpdateChecker.PickLatest(releases, new Version(0, 1, 0))!.TagName);
        }

        [Fact]
        public void StableProgramsDoNotGetPrereleases()
        {
            var releases = new[]
            {
                Release("v1.1.0", true, assets: "Prismstrap-v1.1.0.exe"),
                Release("v1.0.1", false, assets: "Prismstrap-v1.0.1.exe"),
            };

            Assert.Equal("v1.0.1", UpdateChecker.PickLatest(releases, new Version(1, 0, 0))!.TagName);
        }

        [Fact]
        public void NothingToPickIsNull()
        {
            Assert.Null(UpdateChecker.PickLatest(null, new Version(0, 1, 0)));
            Assert.Null(UpdateChecker.PickLatest(Array.Empty<GithubRelease>(), new Version(0, 1, 0)));
        }

        [Fact]
        public void SelectsTheOnlyExecutableAndIgnoresChecksumFiles()
        {
            var release = Release("v0.1.0", true, assets: new[] { "Prismstrap-v0.1.0.exe", "Prismstrap-v0.1.0.exe.sha256", "notes.txt" });

            var exe = UpdateChecker.SelectExecutable(release, "Prismstrap");

            Assert.Equal("Prismstrap-v0.1.0.exe", exe!.Name);
            Assert.Equal("Prismstrap-v0.1.0.exe.sha256", UpdateChecker.SelectChecksumFile(release, exe)!.Name);
        }

        [Fact]
        public void NoSafeChoiceWhenThereIsNoneOrMoreThanOneExecutable()
        {
            Assert.Null(UpdateChecker.SelectExecutable(Release("v0.1.0", assets: "notes.txt"), "Prismstrap"));
            Assert.Null(UpdateChecker.SelectExecutable(Release("v0.1.0", assets: new[] { "Prismstrap-v0.1.0.exe", "Prismstrap-v0.1.1.exe" }), "Prismstrap"));
            Assert.Null(UpdateChecker.SelectExecutable(Release("v0.1.0", assets: "Other-v0.1.0.exe"), "Prismstrap"));
            Assert.Null(UpdateChecker.SelectExecutable(Release("v0.1.0", assets: "Prismstrap-v0.1.0.exe.zip"), "Prismstrap"));
        }

        [Theory]
        [InlineData("https://github.com/Arkot-t/prismstrap/releases/download/v0.1.0/Prismstrap-v0.1.0.exe", true)]
        [InlineData("http://github.com/Arkot-t/prismstrap/releases/download/v0.1.0/x.exe", false)]
        [InlineData("https://evil.example/Arkot-t/prismstrap/releases/download/v0.1.0/x.exe", false)]
        [InlineData("https://github.com.evil.example/Arkot-t/prismstrap/releases/download/v0.1.0/x.exe", false)]
        [InlineData("https://github.com/Someone-else/prismstrap/releases/download/v0.1.0/x.exe", false)]
        [InlineData("https://github.com/Arkot-t/prismstrap/archive/main.zip", false)]
        [InlineData("https://user@github.com/Arkot-t/prismstrap/releases/download/v0.1.0/x.exe", false)]
        [InlineData("https://github.com:8443/Arkot-t/prismstrap/releases/download/v0.1.0/x.exe", false)]
        [InlineData("not a url", false)]
        [InlineData(null, false)]
        public void OnlyThisProjectsReleaseFilesAreTrusted(string? url, bool expected) =>
            Assert.Equal(expected, UpdateChecker.IsTrustedDownloadUrl(url, Repo));

        private const string Hex = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

        [Theory]
        [InlineData("sha256:e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Hex)]
        [InlineData("SHA256:E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855", Hex)]
        [InlineData("sha1:da39a3ee5e6b4b0d3255bfef95601890afd80709", null)]
        [InlineData("sha256:xyz", null)]
        [InlineData("sha256:abcd", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void ReadsGitHubDigests(string? digest, string? expected) => Assert.Equal(expected, UpdateChecker.ParseSha256Digest(digest));

        [Fact]
        public void ReadsChecksumFilesInBothCommonFormats()
        {
            Assert.Equal(Hex, UpdateChecker.ParseChecksumFile($"{Hex}  Prismstrap-v0.1.0.exe\n", "Prismstrap-v0.1.0.exe"));
            Assert.Equal(Hex, UpdateChecker.ParseChecksumFile($"{Hex} *Prismstrap-v0.1.0.exe\r\n", "Prismstrap-v0.1.0.exe"));
            Assert.Equal(Hex, UpdateChecker.ParseChecksumFile($"{Hex}\n", "Prismstrap-v0.1.0.exe"));
            Assert.Equal(Hex, UpdateChecker.ParseChecksumFile($"{Hex.ToUpperInvariant()}  Prismstrap-v0.1.0.exe", "Prismstrap-v0.1.0.exe"));
        }

        [Fact]
        public void ChecksumLinesForOtherFilesOrGarbageAreIgnored()
        {
            Assert.Null(UpdateChecker.ParseChecksumFile($"{Hex}  other.exe", "Prismstrap-v0.1.0.exe"));
            Assert.Null(UpdateChecker.ParseChecksumFile("not a checksum", "Prismstrap-v0.1.0.exe"));
            Assert.Null(UpdateChecker.ParseChecksumFile("", "Prismstrap-v0.1.0.exe"));
            Assert.Null(UpdateChecker.ParseChecksumFile(null, "Prismstrap-v0.1.0.exe"));
        }

        [Fact]
        public void HashMatchesOnlyTheExactContents()
        {
            string path = Path.Combine(_dir, "a.bin");
            File.WriteAllBytes(path, Array.Empty<byte>());

            Assert.True(UpdateChecker.HashMatches(path, Hex));
            Assert.True(UpdateChecker.HashMatches(path, Hex.ToUpperInvariant()));

            File.WriteAllBytes(path, new byte[] { 1 });
            Assert.False(UpdateChecker.HashMatches(path, Hex));
        }

        [Fact]
        public void HashMatchFailsClosed()
        {
            string path = Path.Combine(_dir, "b.bin");
            File.WriteAllBytes(path, Array.Empty<byte>());

            Assert.False(UpdateChecker.HashMatches(path, null));
            Assert.False(UpdateChecker.HashMatches(path, ""));
            Assert.False(UpdateChecker.HashMatches(path, "e3b0"));
            Assert.False(UpdateChecker.HashMatches(Path.Combine(_dir, "missing.bin"), Hex));
        }
    }
}
