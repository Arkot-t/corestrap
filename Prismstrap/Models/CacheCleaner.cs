using System.Globalization;

namespace Prismstrap
{
    /// <summary>What a pass over a folder found or removed.</summary>
    public readonly record struct CleanReport(int Files, long Bytes, int Failed)
    {
        public static CleanReport operator +(CleanReport a, CleanReport b) => new(a.Files + b.Files, a.Bytes + b.Bytes, a.Failed + b.Failed);
    }

    /// <summary>
    /// Removes the files inside folders that Prismstrap itself created (its download cache, its logs, its temporary files).
    /// It never follows links out of the folder, never touches the folder itself, and refuses a drive root.
    /// The class has no dependency on the rest of the application so it can be unit tested on its own.
    /// </summary>
    public static class CacheCleaner
    {
        /// <summary>Counts what <see cref="Clean"/> would remove, without removing anything.</summary>
        public static CleanReport Measure(string directory, Func<string, bool>? keep = null) => Walk(directory, keep, delete: false);

        /// <summary>
        /// Deletes the files below <paramref name="directory"/> (and the folders left empty), except those for which
        /// <paramref name="keep"/> returns true. A file that is in use is left alone and counted as failed.
        /// </summary>
        public static CleanReport Clean(string directory, Func<string, bool>? keep = null) => Walk(directory, keep, delete: true);

        private static CleanReport Walk(string directory, Func<string, bool>? keep, bool delete)
        {
            if (String.IsNullOrWhiteSpace(directory))
                return default;

            string root = Path.GetFullPath(directory);

            // a mistake in a caller must never turn into "delete a whole drive"
            if (String.Equals(Path.GetPathRoot(root), root, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(root))
                return default;

            int files = 0, failed = 0;
            long bytes = 0;

            var pending = new Stack<string>();
            var visited = new List<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                string current = pending.Pop();
                visited.Add(current);

                IEnumerable<string> entries;

                try
                {
                    entries = Directory.EnumerateFileSystemEntries(current).ToList();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    failed++;
                    continue;
                }

                foreach (string entry in entries)
                {
                    FileAttributes attributes;

                    try
                    {
                        attributes = File.GetAttributes(entry);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        failed++;
                        continue;
                    }

                    // junctions and symbolic links could lead anywhere: they are neither entered nor deleted
                    if (attributes.HasFlag(FileAttributes.ReparsePoint))
                        continue;

                    if (attributes.HasFlag(FileAttributes.Directory))
                    {
                        pending.Push(entry);
                        continue;
                    }

                    if (keep?.Invoke(entry) == true)
                        continue;

                    try
                    {
                        long size = new FileInfo(entry).Length;

                        if (delete)
                            File.Delete(entry);

                        files++;
                        bytes += size;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        failed++;
                    }
                }
            }

            if (delete)
            {
                // deepest first, so a folder whose contents were just removed can be removed too; the root stays
                foreach (string folder in visited.OrderByDescending(x => x.Length))
                {
                    if (String.Equals(folder, root, StringComparison.OrdinalIgnoreCase))
                        continue;

                    try
                    {
                        Directory.Delete(folder, recursive: false);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // not empty (something was kept or in use): leave it
                    }
                }
            }

            return new CleanReport(files, bytes, failed);
        }

        /// <summary>1536 becomes "1.5 KB". Uses binary units, like Windows Explorer.</summary>
        public static string FormatSize(long bytes, CultureInfo? culture = null)
        {
            culture ??= CultureInfo.CurrentCulture;

            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = Math.Max(bytes, 0);
            int unit = 0;

            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return unit == 0
                ? String.Format(culture, "{0} {1}", (long)value, units[unit])
                : String.Format(culture, "{0:0.#} {1}", value, units[unit]);
        }
    }
}
