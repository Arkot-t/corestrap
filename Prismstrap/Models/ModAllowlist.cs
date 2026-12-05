namespace Prismstrap.Models
{
    /// <summary>
    /// The closed list of files a mod may place into the Roblox installation (POLICY.md, section 4).
    ///
    /// A file is applied only when its path matches a rule below (directory, extension and, for
    /// recognised formats, the file's own signature). Everything else is ignored and logged: executables,
    /// libraries, scripts, meshes, place files, and any file type that is not listed here.
    ///
    /// Extending this list is a policy change: it needs code-owner review and a test in Prismstrap.Tests.
    /// </summary>
    public static class ModAllowlist
    {
        public enum Category
        {
            Cursor,
            Sound,
            Font,
            FontFamily,
            Skybox,
            FastFlags
        }

        public sealed class Verdict
        {
            public bool Allowed { get; }
            public Category? Category { get; }
            public string Reason { get; }

            private Verdict(bool allowed, Category? category, string reason)
            {
                Allowed = allowed;
                Category = category;
                Reason = reason;
            }

            public static Verdict Allow(Category category) => new(true, category, "");
            public static Verdict Deny(string reason) => new(false, null, reason);
        }

        private sealed class Rule
        {
            public Category Category { get; }
            public string[] Directory { get; }
            public bool Recursive { get; }
            public string[] Extensions { get; }

            public Rule(Category category, string[] directory, bool recursive, params string[] extensions)
            {
                Category = category;
                Directory = directory;
                Recursive = recursive;
                Extensions = extensions;
            }
        }

        // Paths are relative to the Roblox installation folder, which is also the layout of the Modifications folder.
        // The skybox location is the engine's default sky (rbxasset://textures/sky/sky512_*.tex); which image formats
        // the client accepts there has not been verified, so a file in a format it does not read simply has no effect.
        private static readonly Rule[] Rules =
        {
            new(Category.Cursor,     new[] { "content", "textures", "Cursors" }, true,  ".png"),
            new(Category.Sound,      new[] { "content", "sounds" },              true,  ".mp3", ".ogg", ".wav"),
            new(Category.Font,       new[] { "content", "fonts" },               false, ".ttf", ".otf", ".ttc"),
            new(Category.FontFamily, new[] { "content", "fonts", "families" },   false, ".json"),
            new(Category.Skybox,     new[] { "content", "textures", "sky" },     false, ".tex", ".png", ".jpg"),
            new(Category.FastFlags,  new[] { "ClientSettings" },                 false, ".json"),
        };

        // the only file allowed in the ClientSettings folder
        private const string FastFlagsFileName = "ClientAppSettings.json";

        private const int MaxJsonBytes = 1024 * 1024;

        private static readonly string[] ReservedDeviceNames =
        {
            "CON", "PRN", "AUX", "NUL",
            "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>Checks only the relative path (no file access).</summary>
        public static Verdict CheckPath(string? relativePath)
        {
            if (String.IsNullOrWhiteSpace(relativePath))
                return Verdict.Deny("empty path");

            string normalized = relativePath.Replace('/', '\\');

            if (normalized.StartsWith('\\') || normalized.Contains(':'))
                return Verdict.Deny("absolute paths and alternate data streams are not allowed");

            string[] segments = normalized.Split('\\');

            foreach (string segment in segments)
            {
                if (segment.Length == 0 || segment == "." || segment == "..")
                    return Verdict.Deny("path contains an empty, '.' or '..' segment");

                if (segment.EndsWith('.') || segment.EndsWith(' '))
                    return Verdict.Deny("path segment ends with a dot or a space");

                if (segment.Any(c => c < 32 || "<>\"|?*".Contains(c)))
                    return Verdict.Deny("path contains characters that are not valid in a file name");

                string stem = segment.Split('.')[0].TrimEnd();

                if (ReservedDeviceNames.Contains(stem, StringComparer.OrdinalIgnoreCase))
                    return Verdict.Deny("path uses a reserved device name");
            }

            string fileName = segments[^1];
            string extension = Path.GetExtension(fileName).ToLowerInvariant();
            string[] directory = segments[..^1];

            bool directoryMatched = false;

            foreach (var rule in Rules)
            {
                bool inRuleDirectory = directory.Length >= rule.Directory.Length
                    && directory.Take(rule.Directory.Length).SequenceEqual(rule.Directory, StringComparer.OrdinalIgnoreCase)
                    && (rule.Recursive || directory.Length == rule.Directory.Length);

                if (!inRuleDirectory)
                    continue;

                if (rule.Category == Category.FastFlags && !fileName.Equals(FastFlagsFileName, StringComparison.OrdinalIgnoreCase))
                    return Verdict.Deny($"only {FastFlagsFileName} is allowed in ClientSettings");

                directoryMatched = true;

                if (rule.Extensions.Contains(extension))
                    return Verdict.Allow(rule.Category);
            }

            return Verdict.Deny(directoryMatched
                ? $"the extension '{extension}' is not allowed in this location"
                : "the location is not on the list of moddable locations");
        }

        /// <summary>
        /// Checks the path and then the file itself: it must not look like an executable, and recognised formats
        /// must carry their own signature (a renamed program is not a cursor).
        /// </summary>
        public static Verdict Check(string modsRoot, string relativePath)
        {
            var pathVerdict = CheckPath(relativePath);

            if (!pathVerdict.Allowed)
                return pathVerdict;

            // belt and braces: the resolved file must still be inside the mods folder
            string root = Path.GetFullPath(modsRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));

            if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return Verdict.Deny("the file resolves outside the mods folder");

            return CheckContent(fullPath, pathVerdict.Category!.Value);
        }

        public static Verdict CheckContent(string fullPath, Category category)
        {
            byte[] header = new byte[16];
            int read;

            try
            {
                using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                read = stream.Read(header, 0, header.Length);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Verdict.Deny("the file could not be read");
            }

            if (read == 0)
                return Verdict.Deny("the file is empty");

            if (LooksExecutable(header, read))
                return Verdict.Deny("the file looks like an executable, a script or an archive");

            string extension = Path.GetExtension(fullPath).ToLowerInvariant();

            bool signatureOk = extension switch
            {
                ".png" => StartsWith(header, read, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
                ".jpg" => StartsWith(header, read, 0xFF, 0xD8, 0xFF),
                ".ogg" => StartsWith(header, read, (byte)'O', (byte)'g', (byte)'g', (byte)'S'),
                ".mp3" => StartsWith(header, read, (byte)'I', (byte)'D', (byte)'3') || (read >= 2 && header[0] == 0xFF && (header[1] & 0xE0) == 0xE0),
                ".wav" => read >= 12
                    && StartsWith(header, read, (byte)'R', (byte)'I', (byte)'F', (byte)'F')
                    && header[8] == (byte)'W' && header[9] == (byte)'A' && header[10] == (byte)'V' && header[11] == (byte)'E',
                ".ttf" or ".otf" or ".ttc" =>
                    StartsWith(header, read, 0x00, 0x01, 0x00, 0x00)
                    || StartsWith(header, read, (byte)'O', (byte)'T', (byte)'T', (byte)'O')
                    || StartsWith(header, read, (byte)'t', (byte)'t', (byte)'c', (byte)'f')
                    || StartsWith(header, read, (byte)'t', (byte)'r', (byte)'u', (byte)'e'),
                ".json" => IsSmallJsonObject(fullPath),
                _ => true // .tex: no positive signature is known; the executable check above still applies
            };

            return signatureOk
                ? Verdict.Allow(category)
                : Verdict.Deny($"the file content does not match its '{extension}' extension");
        }

        private static bool LooksExecutable(byte[] header, int read) =>
            StartsWith(header, read, (byte)'M', (byte)'Z')                              // Windows executables and libraries
            || StartsWith(header, read, 0x7F, (byte)'E', (byte)'L', (byte)'F')          // ELF
            || StartsWith(header, read, (byte)'P', (byte)'K', 0x03, 0x04)               // zip-based archives and packages
            || StartsWith(header, read, (byte)'#', (byte)'!')                           // scripts
            || StartsWith(header, read, 0xCA, 0xFE, 0xBA, 0xBE);                        // Java classes / fat binaries

        private static bool StartsWith(byte[] header, int read, params byte[] prefix)
        {
            if (read < prefix.Length)
                return false;

            for (int i = 0; i < prefix.Length; i++)
            {
                if (header[i] != prefix[i])
                    return false;
            }

            return true;
        }

        private static bool IsSmallJsonObject(string fullPath)
        {
            try
            {
                var info = new FileInfo(fullPath);

                if (info.Length > MaxJsonBytes)
                    return false;

                using var document = JsonDocument.Parse(File.ReadAllBytes(fullPath));

                return document.RootElement.ValueKind == JsonValueKind.Object;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
