using System.Globalization;

namespace Prismstrap.Tests
{
    public class CacheCleanerTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "prismstrap-cleaner-" + Guid.NewGuid().ToString("N"));

        public CacheCleanerTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        private string Write(string relative, int size)
        {
            string path = Path.Combine(_root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, new byte[size]);
            return path;
        }

        [Fact]
        public void MeasureCountsWithoutDeleting()
        {
            string a = Write("a.bin", 100);
            Write(Path.Combine("sub", "deep", "b.bin"), 50);

            var report = CacheCleaner.Measure(_root);

            Assert.Equal(2, report.Files);
            Assert.Equal(150, report.Bytes);
            Assert.Equal(0, report.Failed);
            Assert.True(File.Exists(a));
        }

        [Fact]
        public void CleanRemovesFilesAndEmptyFoldersButKeepsTheRoot()
        {
            Write("a.bin", 10);
            Write(Path.Combine("sub", "deep", "b.bin"), 20);

            var report = CacheCleaner.Clean(_root);

            Assert.Equal(2, report.Files);
            Assert.Equal(30, report.Bytes);
            Assert.True(Directory.Exists(_root));
            Assert.Empty(Directory.GetFileSystemEntries(_root));
        }

        [Fact]
        public void KeptFilesAndTheFoldersHoldingThemSurvive()
        {
            string current = Write(Path.Combine("logs", "current.log"), 5);
            string old = Write(Path.Combine("logs", "old.log"), 7);

            var report = CacheCleaner.Clean(_root, path => path.Equals(current, StringComparison.OrdinalIgnoreCase));

            Assert.Equal(1, report.Files);
            Assert.Equal(7, report.Bytes);
            Assert.True(File.Exists(current));
            Assert.False(File.Exists(old));
        }

        [Fact]
        public void LockedFilesAreLeftAloneAndCounted()
        {
            string locked = Write("locked.bin", 9);
            Write("free.bin", 3);

            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                // Windows refuses to delete an open file; on other systems the file simply goes
                var report = CacheCleaner.Clean(_root);

                if (OperatingSystem.IsWindows())
                {
                    Assert.Equal(1, report.Files);
                    Assert.Equal(1, report.Failed);
                    Assert.True(File.Exists(locked));
                }
                else
                {
                    Assert.Equal(0, report.Failed);
                }
            }
        }

        [Fact]
        public void MissingEmptyAndDriveRootPathsDoNothing()
        {
            Write("keep.bin", 1);

            Assert.Equal(default, CacheCleaner.Clean(""));
            Assert.Equal(default, CacheCleaner.Clean("   "));
            Assert.Equal(default, CacheCleaner.Clean(Path.Combine(_root, "does-not-exist")));
            Assert.Equal(default, CacheCleaner.Clean(Path.GetPathRoot(_root)!));
            Assert.True(File.Exists(Path.Combine(_root, "keep.bin")));
        }

        [Fact]
        public void LinksOutOfTheFolderAreNeitherEnteredNorDeleted()
        {
            string outside = Path.Combine(Path.GetTempPath(), "prismstrap-outside-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outside);
            string precious = Path.Combine(outside, "precious.txt");
            File.WriteAllText(precious, "do not delete");

            try
            {
                try
                {
                    Directory.CreateSymbolicLink(Path.Combine(_root, "link"), outside);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
                {
                    return; // this machine does not allow creating a link; nothing to verify
                }

                Write("inside.bin", 4);

                var report = CacheCleaner.Clean(_root);

                Assert.Equal(1, report.Files);
                Assert.True(File.Exists(precious));
            }
            finally
            {
                Directory.Delete(outside, true);
            }
        }

        [Theory]
        [InlineData(0, "0 B")]
        [InlineData(1023, "1023 B")]
        [InlineData(1024, "1 KB")]
        [InlineData(1536, "1.5 KB")]
        [InlineData(5L * 1024 * 1024, "5 MB")]
        [InlineData(3L * 1024 * 1024 * 1024 + 512L * 1024 * 1024, "3.5 GB")]
        [InlineData(-5, "0 B")]
        public void FormatSizeUsesBinaryUnits(long bytes, string expected) =>
            Assert.Equal(expected, CacheCleaner.FormatSize(bytes, CultureInfo.InvariantCulture));

        [Fact]
        public void FormatSizeFollowsTheGivenCulture() =>
            Assert.Equal("1,5 KB", CacheCleaner.FormatSize(1536, new CultureInfo("es-ES")));
    }
}
