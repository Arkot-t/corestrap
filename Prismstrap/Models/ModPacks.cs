using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Prismstrap.Models
{
    /// <summary>The limits a pack is held to. Tests use smaller ones.</summary>
    public sealed class PackLimits
    {
        public int MaxEntries { get; set; } = 2000;
        public long MaxEntryBytes { get; set; } = 50L * 1024 * 1024;
        public long MaxTotalBytes { get; set; } = 200L * 1024 * 1024;
        public int MaxPacks { get; set; } = 30;
    }

    public sealed class PackEntry
    {
        public string Path { get; set; } = "";
        public long Size { get; set; }
        public bool Allowed { get; set; }
        public ModAllowlist.Category? Category { get; set; }
        public string Reason { get; set; } = "";
    }

    public sealed class PackInspection
    {
        public List<PackEntry> Entries { get; } = new();

        public string SuggestedName { get; set; } = "";

        /// <summary>Set when the file cannot be used as a pack at all: "not-a-zip", "too-many-files" or "too-large".</summary>
        public string? Error { get; set; }

        public int AllowedCount => Entries.Count(e => e.Allowed);

        public int RejectedCount => Entries.Count(e => !e.Allowed);

        public long AllowedBytes => Entries.Where(e => e.Allowed).Sum(e => e.Size);

        public IEnumerable<IGrouping<ModAllowlist.Category, PackEntry>> ByCategory =>
            Entries.Where(e => e.Allowed && e.Category is not null).GroupBy(e => e.Category!.Value);
    }

    public sealed class PackFile
    {
        public string Path { get; set; } = "";
        public string Sha256 { get; set; } = "";
    }

    public sealed class InstalledPack
    {
        public string Name { get; set; } = "";
        public DateTime InstalledUtc { get; set; }
        public List<PackFile> Files { get; set; } = new();
    }

    public sealed class PackInstallResult
    {
        public string? Error { get; set; }
        public int Installed { get; set; }

        /// <summary>Files that were left alone because the mods folder already had a file by that name.</summary>
        public List<string> SkippedExisting { get; } = new();
    }

    /// <summary>The files of a pack that passed every check, unpacked in a folder that is deleted when this is disposed.</summary>
    public sealed class PreparedPack : IDisposable
    {
        internal string StagingDirectory { get; }
        internal List<string> AcceptedPaths { get; } = new();

        public PackInspection Inspection { get; }

        internal PreparedPack(string stagingDirectory, PackInspection inspection)
        {
            StagingDirectory = stagingDirectory;
            Inspection = inspection;
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(StagingDirectory))
                    Directory.Delete(StagingDirectory, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // it is in the temporary folder; Windows cleans it up in the end
            }
        }
    }

    /// <summary>
    /// Customization packs: a zip of cursors, sounds, fonts or skyboxes in the layout of the Roblox folder, installed into the mods
    /// folder and removable as a unit. Every file goes through the same closed list as any other mod (<see cref="ModAllowlist"/>),
    /// and a pack can never carry FastFlags: those have their own page and their own allowlist.
    ///
    /// Nothing in a pack is trusted: names are checked before anything is written, files are unpacked into a staging folder with a
    /// counted copy (a zip lies about its sizes), and a file that is already in the mods folder is never overwritten.
    /// No dependency on the rest of the application, so it can be unit tested on its own.
    /// </summary>
    public static class ModPackManager
    {
        public const int MaxNameLength = 40;

        private static readonly string[] IgnoredNames = { ".ds_store", "thumbs.db", "desktop.ini" };

        public static string SafeName(string? name)
        {
            if (String.IsNullOrWhiteSpace(name))
                return "";

            var builder = new StringBuilder();

            foreach (char c in name.Trim())
            {
                if (Char.IsLetterOrDigit(c) || c is ' ' or '_' or '-' or '.' or '(' or ')')
                    builder.Append(c);
            }

            string result = builder.ToString().Trim().Trim('.');

            return result.Length > MaxNameLength ? result[..MaxNameLength].Trim() : result;
        }

        // paths are kept with backslashes (the layout of the Roblox folder) and turned into the platform's own only to touch the disk
        private static string OnDisk(string root, string relative) =>
            Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));

        private static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');

        private static bool IsIgnored(string path)
        {
            string normalized = Normalize(path);
            string name = normalized.Split('/')[^1].ToLowerInvariant();

            return normalized.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase) || IgnoredNames.Contains(name);
        }

        /// <summary>
        /// Reads a pack and unpacks the files that may be installed into a staging folder. Nothing outside that folder is written.
        /// </summary>
        public static PreparedPack Prepare(string zipPath, string tempRoot, PackLimits? limits = null)
        {
            limits ??= new PackLimits();

            string staging = Path.Combine(tempRoot, "pack-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);

            var inspection = new PackInspection { SuggestedName = SafeName(Path.GetFileNameWithoutExtension(zipPath)) };
            var prepared = new PreparedPack(staging, inspection);

            try
            {
                using var archive = ZipFile.OpenRead(zipPath);

                var files = archive.Entries
                    .Where(e => !String.IsNullOrEmpty(e.Name) && !IsIgnored(e.FullName))
                    .ToList();

                if (files.Count > limits.MaxEntries)
                {
                    inspection.Error = "too-many-files";
                    return prepared;
                }

                string prefix = CommonWrapper(files.Select(e => Normalize(e.FullName)).ToList());
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                long total = 0;

                foreach (var entry in files)
                {
                    string relative = Normalize(entry.FullName);

                    if (prefix.Length > 0 && relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        relative = relative[prefix.Length..];

                    relative = relative.Replace('/', '\\');

                    var item = new PackEntry { Path = relative, Size = entry.Length };
                    inspection.Entries.Add(item);

                    var verdict = ModAllowlist.CheckPath(relative);

                    if (!verdict.Allowed)
                    {
                        item.Reason = verdict.Reason;
                        continue;
                    }

                    if (verdict.Category == ModAllowlist.Category.FastFlags)
                    {
                        item.Reason = "FastFlags are not part of a pack";
                        continue;
                    }

                    if (!seen.Add(relative))
                    {
                        item.Reason = "the pack has this file twice";
                        continue;
                    }

                    if (entry.Length > limits.MaxEntryBytes)
                    {
                        item.Reason = "the file is too large";
                        continue;
                    }

                    string target = OnDisk(staging, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);

                    long written = CopyCounted(entry, target, limits.MaxEntryBytes);

                    if (written < 0)
                    {
                        File.Delete(target);
                        item.Reason = "the file is larger than it says";
                        continue;
                    }

                    total += written;

                    if (total > limits.MaxTotalBytes)
                    {
                        inspection.Error = "too-large";
                        return prepared;
                    }

                    item.Size = written;

                    var content = ModAllowlist.Check(staging, relative);

                    if (!content.Allowed)
                    {
                        File.Delete(target);
                        item.Reason = content.Reason;
                        continue;
                    }

                    item.Allowed = true;
                    item.Category = content.Category;
                    prepared.AcceptedPaths.Add(relative);
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or NotSupportedException)
            {
                inspection.Error = "not-a-zip";
            }

            return prepared;
        }

        // when every file sits in one folder that is not part of the Roblox layout, that folder is the pack's own and is dropped
        private static string CommonWrapper(IReadOnlyList<string> paths)
        {
            if (paths.Count == 0)
                return "";

            string first = paths[0].Split('/')[0];

            if (first.Equals("content", StringComparison.OrdinalIgnoreCase) || first.Equals("ClientSettings", StringComparison.OrdinalIgnoreCase))
                return "";

            bool shared = paths.All(p => p.Contains('/') && p.Split('/')[0].Equals(first, StringComparison.OrdinalIgnoreCase));

            return shared ? first + "/" : "";
        }

        // returns the number of bytes written, or -1 when the entry turned out to be larger than allowed
        private static long CopyCounted(ZipArchiveEntry entry, string target, long maxBytes)
        {
            using var input = entry.Open();
            using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);

            var buffer = new byte[81920];
            long written = 0;
            int read;

            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                written += read;

                if (written > maxBytes)
                    return -1;

                output.Write(buffer, 0, read);
            }

            return written;
        }

        private static string HashFile(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sha = SHA256.Create();

            return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
        }

        // the prefix keeps a pack called "con" or "nul" from being a reserved device name on Windows
        private static string ManifestFileName(string name) => "pack-" + name + ".json";

        private static string ManifestPath(string packsDirectory, string name) => Path.Combine(packsDirectory, ManifestFileName(name));

        private static bool InsideRoot(string root, string fullPath)
        {
            string prefix = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;

            return Path.GetFullPath(fullPath).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Copies the checked files into the mods folder. A file that is already there is left exactly as it is.</summary>
        public static PackInstallResult Install(PreparedPack pack, string modsRoot, string packsDirectory, string? name, PackLimits? limits = null)
        {
            limits ??= new PackLimits();

            var result = new PackInstallResult();
            string safe = SafeName(name);

            if (pack.Inspection.Error is not null)
            {
                result.Error = pack.Inspection.Error;
                return result;
            }

            if (safe.Length == 0)
            {
                result.Error = "invalid-name";
                return result;
            }

            if (pack.AcceptedPaths.Count == 0)
            {
                result.Error = "nothing-allowed";
                return result;
            }

            Directory.CreateDirectory(packsDirectory);

            var installed = List(packsDirectory);

            // names are compared without regard to case, as Windows file names are
            if (File.Exists(ManifestPath(packsDirectory, safe)) || installed.Any(p => p.Name.Equals(safe, StringComparison.OrdinalIgnoreCase)))
            {
                result.Error = "already-installed";
                return result;
            }

            if (installed.Count >= limits.MaxPacks)
            {
                result.Error = "too-many-packs";
                return result;
            }

            var manifest = new InstalledPack { Name = safe, InstalledUtc = DateTime.UtcNow };

            foreach (string relative in pack.AcceptedPaths)
            {
                string source = OnDisk(pack.StagingDirectory, relative);
                string destination = OnDisk(modsRoot, relative);

                // belt and braces: the verdict already refused such paths
                if (!InsideRoot(modsRoot, destination))
                {
                    result.SkippedExisting.Add(relative);
                    continue;
                }

                if (File.Exists(destination))
                {
                    result.SkippedExisting.Add(relative);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(source, destination, false);

                manifest.Files.Add(new PackFile { Path = relative, Sha256 = HashFile(destination) });
            }

            result.Installed = manifest.Files.Count;

            if (manifest.Files.Count == 0)
            {
                result.Error = "nothing-installed";
                return result;
            }

            string manifestPath = ManifestPath(packsDirectory, safe);
            string temporary = manifestPath + ".tmp";

            File.WriteAllText(temporary, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, manifestPath, true);

            return result;
        }

        /// <summary>The installed packs. A manifest that was edited by hand to point outside the mods folder is cleaned.</summary>
        public static IReadOnlyList<InstalledPack> List(string packsDirectory)
        {
            var packs = new List<InstalledPack>();

            if (!Directory.Exists(packsDirectory))
                return packs;

            foreach (string file in Directory.GetFiles(packsDirectory, "pack-*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var pack = JsonSerializer.Deserialize<InstalledPack>(File.ReadAllText(file));

                    // the name inside must be the one in the file name, or a hand-edited manifest could point at another pack's file
                    if (pack is null || pack.Name.Length == 0 || SafeName(pack.Name) != pack.Name
                        || !Path.GetFileName(file).Equals(ManifestFileName(pack.Name), StringComparison.OrdinalIgnoreCase))
                        continue;

                    pack.Files = (pack.Files ?? new List<PackFile>())
                        .Where(f => !String.IsNullOrEmpty(f.Path) && ModAllowlist.CheckPath(f.Path).Allowed)
                        .ToList();

                    packs.Add(pack);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    // a manifest that cannot be read is not listed
                }
            }

            return packs;
        }

        /// <summary>
        /// Removes a pack's files, but only the ones that are still exactly as they were installed: a file the person has since
        /// replaced is theirs now and stays. Returns how many files were removed and how many were kept.
        /// </summary>
        public static (int Removed, int Kept) Remove(string packsDirectory, string modsRoot, string? name)
        {
            var pack = List(packsDirectory).FirstOrDefault(p => p.Name.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (pack is null)
                return (0, 0);

            int removed = 0, kept = 0;

            foreach (var file in pack.Files)
            {
                string path = OnDisk(modsRoot, file.Path);

                if (!InsideRoot(modsRoot, path) || !File.Exists(path))
                    continue;

                try
                {
                    if (!String.Equals(HashFile(path), file.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        kept++;
                        continue;
                    }

                    File.Delete(path);
                    removed++;
                    PruneEmptyDirectories(Path.GetDirectoryName(path)!, modsRoot);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    kept++;
                }
            }

            File.Delete(ManifestPath(packsDirectory, pack.Name));

            return (removed, kept);
        }

        private static void PruneEmptyDirectories(string directory, string modsRoot)
        {
            string root = Path.GetFullPath(modsRoot).TrimEnd('\\', '/');

            while (InsideRoot(modsRoot, directory) && Path.GetFullPath(directory).TrimEnd('\\', '/') != root
                   && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
                directory = Path.GetDirectoryName(directory)!;
            }
        }
    }
}
