using System.IO.Compression;

using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class ModPackTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "prismstrap-packtests-" + Guid.NewGuid().ToString("N"));

        private string Temp => Path.Combine(_root, "temp");
        private string Mods => Path.Combine(_root, "mods");
        private string Packs => Path.Combine(_root, "packs");

        public ModPackTests()
        {
            Directory.CreateDirectory(_root);
            Directory.CreateDirectory(Temp);
            Directory.CreateDirectory(Mods);
        }

        public void Dispose() => Directory.Delete(_root, true);

        private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        private static readonly byte[] Png2 = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 9, 9, 9, 9 };
        private static readonly byte[] Ogg = { (byte)'O', (byte)'g', (byte)'g', (byte)'S', 0, 2, 0, 0 };
        private static readonly byte[] Exe = { (byte)'M', (byte)'Z', 0x90, 0x00, 0x03, 0x00 };

        private const string Cursor = "content/textures/Cursors/KeyboardMouse/ArrowCursor.png";
        private const string Sound = "content/sounds/action_jump.ogg";

        private string MakeZip(string fileName, params (string Path, byte[] Data)[] entries)
        {
            string path = Path.Combine(_root, fileName);

            using (var stream = new FileStream(path, FileMode.Create))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var (entryPath, data) in entries)
                {
                    var entry = archive.CreateEntry(entryPath);
                    using var output = entry.Open();
                    output.Write(data, 0, data.Length);
                }
            }

            return path;
        }

        private PreparedPack Prepare(string zip, PackLimits? limits = null) => ModPackManager.Prepare(zip, Temp, limits);

        // ---------------------------------------------------------------- names

        [Theory]
        [InlineData("Neon cursors", "Neon cursors")]
        [InlineData("  padded  ", "padded")]
        [InlineData("a/b\\c:d", "abcd")]
        [InlineData("../../evil", "evil")]
        [InlineData("dots...", "dots")]
        [InlineData("", "")]
        [InlineData("   ", "")]
        [InlineData("<>|?*", "")]
        public void SafeName_keeps_only_harmless_characters(string input, string expected)
        {
            Assert.Equal(expected, ModPackManager.SafeName(input));
        }

        [Fact]
        public void SafeName_is_limited_in_length()
        {
            Assert.True(ModPackManager.SafeName(new string('a', 200)).Length <= ModPackManager.MaxNameLength);
        }

        [Fact]
        public void SafeName_handles_null()
        {
            Assert.Equal("", ModPackManager.SafeName(null));
        }

        // ---------------------------------------------------------------- inspection

        [Fact]
        public void Accepts_listed_files_and_groups_them()
        {
            string zip = MakeZip("Neon.zip", (Cursor, Png), (Sound, Ogg));

            using var pack = Prepare(zip);

            Assert.Null(pack.Inspection.Error);
            Assert.Equal(2, pack.Inspection.AllowedCount);
            Assert.Equal(0, pack.Inspection.RejectedCount);
            Assert.Equal("Neon", pack.Inspection.SuggestedName);
            Assert.Contains(pack.Inspection.ByCategory, g => g.Key == ModAllowlist.Category.Cursor);
            Assert.Contains(pack.Inspection.ByCategory, g => g.Key == ModAllowlist.Category.Sound);
            Assert.Equal(Png.Length + Ogg.Length, pack.Inspection.AllowedBytes);
        }

        [Fact]
        public void Rejects_programs_libraries_and_scripts()
        {
            string zip = MakeZip("bad.zip",
                (Cursor, Png),
                ("RobloxPlayerBeta.exe", Exe),
                ("dxgi.dll", Exe),
                ("content/sounds/evil.exe", Exe),
                ("run.bat", new byte[] { 1 }),
                ("content/textures/Cursors/x.png.exe", Exe));

            using var pack = Prepare(zip);

            Assert.Equal(1, pack.Inspection.AllowedCount);
            Assert.Equal(5, pack.Inspection.RejectedCount);
            Assert.All(pack.Inspection.Entries.Where(e => !e.Allowed), e => Assert.NotEmpty(e.Reason));
        }

        [Fact]
        public void Rejects_a_program_renamed_as_a_picture()
        {
            string zip = MakeZip("renamed.zip", ("content/textures/Cursors/ArrowCursor.png", Exe));

            using var pack = Prepare(zip);

            Assert.Equal(0, pack.Inspection.AllowedCount);
            Assert.Equal(1, pack.Inspection.RejectedCount);
        }

        [Fact]
        public void Rejects_paths_that_climb_out_of_the_folder()
        {
            string zip = MakeZip("slip.zip",
                ("../outside.png", Png),
                ("content/../../outside.png", Png),
                ("content/textures/Cursors/../../../../outside.png", Png),
                ("/content/textures/Cursors/abs.png", Png),
                ("C:/Windows/evil.png", Png));

            using var pack = Prepare(zip);

            Assert.Equal(1, pack.Inspection.AllowedCount); // the absolute path loses its leading slash, which is still inside the pack
            Assert.False(File.Exists(Path.Combine(_root, "outside.png")));
            Assert.False(File.Exists(Path.Combine(Temp, "outside.png")));
            Assert.DoesNotContain(Directory.GetFiles(_root, "outside.png", SearchOption.AllDirectories), _ => true);
        }

        [Fact]
        public void Never_takes_FastFlags_in_a_pack()
        {
            string zip = MakeZip("flags.zip",
                (Cursor, Png),
                ("ClientSettings/ClientAppSettings.json", System.Text.Encoding.UTF8.GetBytes("{\"FFlagDebugGraphicsDisableDirect3D11\":\"True\"}")));

            using var pack = Prepare(zip);

            Assert.Equal(1, pack.Inspection.AllowedCount);
            Assert.Contains(pack.Inspection.Entries, e => !e.Allowed && e.Path.EndsWith("ClientAppSettings.json", StringComparison.OrdinalIgnoreCase));
            Assert.False(File.Exists(Path.Combine(Temp, "ClientSettings", "ClientAppSettings.json")));
        }

        [Fact]
        public void Drops_the_folder_a_pack_is_wrapped_in()
        {
            string zip = MakeZip("wrapped.zip", ("My Pack/" + Cursor, Png), ("My Pack/" + Sound, Ogg));

            using var pack = Prepare(zip);

            Assert.Equal(2, pack.Inspection.AllowedCount);
            Assert.All(pack.Inspection.Entries, e => Assert.StartsWith("content\\", e.Path));
        }

        [Fact]
        public void Does_not_drop_the_content_folder_itself()
        {
            string zip = MakeZip("plain.zip", (Cursor, Png));

            using var pack = Prepare(zip);

            Assert.Single(pack.Inspection.Entries);
            Assert.Equal("content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", pack.Inspection.Entries[0].Path);
        }

        [Fact]
        public void Ignores_system_clutter()
        {
            string zip = MakeZip("clutter.zip",
                (Cursor, Png),
                ("__MACOSX/content/textures/Cursors/._ArrowCursor.png", new byte[] { 1 }),
                (".DS_Store", new byte[] { 1 }),
                ("Thumbs.db", new byte[] { 1 }),
                ("desktop.ini", new byte[] { 1 }));

            using var pack = Prepare(zip);

            Assert.Single(pack.Inspection.Entries);
            Assert.Equal(1, pack.Inspection.AllowedCount);
        }

        [Fact]
        public void Reports_a_file_that_is_not_a_zip()
        {
            string path = Path.Combine(_root, "fake.zip");
            File.WriteAllText(path, "this is not an archive");

            using var pack = Prepare(path);

            Assert.Equal("not-a-zip", pack.Inspection.Error);
        }

        [Fact]
        public void Rejects_a_pack_with_too_many_files()
        {
            var entries = Enumerable.Range(0, 6).Select(i => ($"content/sounds/s{i}.ogg", Ogg)).ToArray();
            string zip = MakeZip("many.zip", entries);

            using var pack = Prepare(zip, new PackLimits { MaxEntries = 5 });

            Assert.Equal("too-many-files", pack.Inspection.Error);
            Assert.Equal(0, pack.Inspection.AllowedCount);
        }

        [Fact]
        public void Rejects_a_single_file_over_the_limit()
        {
            byte[] big = new byte[2000];
            Array.Copy(Png, big, Png.Length);

            string zip = MakeZip("big.zip", (Cursor, Png), ("content/textures/Cursors/Big.png", big));

            using var pack = Prepare(zip, new PackLimits { MaxEntryBytes = 1000 });

            Assert.Equal(1, pack.Inspection.AllowedCount);
            Assert.Contains(pack.Inspection.Entries, e => !e.Allowed && e.Path.EndsWith("Big.png"));
        }

        [Fact]
        public void Rejects_a_pack_whose_total_is_over_the_limit()
        {
            byte[] block = new byte[600];
            Array.Copy(Png, block, Png.Length);

            string zip = MakeZip("total.zip",
                ("content/textures/Cursors/A.png", block),
                ("content/textures/Cursors/B.png", block),
                ("content/textures/Cursors/C.png", block));

            using var pack = Prepare(zip, new PackLimits { MaxTotalBytes = 1500 });

            Assert.Equal("too-large", pack.Inspection.Error);
        }

        [Fact]
        public void Reports_a_file_that_appears_twice()
        {
            string path = Path.Combine(_root, "dup.zip");

            using (var stream = new FileStream(path, FileMode.Create))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var data in new[] { Png, Png2 })
                {
                    var entry = archive.CreateEntry(Cursor);
                    using var output = entry.Open();
                    output.Write(data, 0, data.Length);
                }
            }

            using var pack = Prepare(path);

            Assert.Equal(1, pack.Inspection.AllowedCount);
            Assert.Equal(1, pack.Inspection.RejectedCount);
        }

        [Fact]
        public void Disposing_deletes_the_staging_folder()
        {
            string zip = MakeZip("stage.zip", (Cursor, Png));

            var pack = Prepare(zip);
            Assert.NotEmpty(Directory.GetDirectories(Temp));

            pack.Dispose();

            Assert.Empty(Directory.GetDirectories(Temp));
        }

        // ---------------------------------------------------------------- install

        [Fact]
        public void Installs_into_the_mods_folder_and_writes_a_manifest()
        {
            string zip = MakeZip("Neon.zip", (Cursor, Png), (Sound, Ogg));

            using var pack = Prepare(zip);
            var result = ModPackManager.Install(pack, Mods, Packs, "Neon");

            Assert.Null(result.Error);
            Assert.Equal(2, result.Installed);
            Assert.Equal(Png, File.ReadAllBytes(Path.Combine(Mods, "content", "textures", "Cursors", "KeyboardMouse", "ArrowCursor.png")));
            Assert.Equal(Ogg, File.ReadAllBytes(Path.Combine(Mods, "content", "sounds", "action_jump.ogg")));

            var listed = ModPackManager.List(Packs);
            Assert.Single(listed);
            Assert.Equal("Neon", listed[0].Name);
            Assert.Equal(2, listed[0].Files.Count);
            Assert.All(listed[0].Files, f => Assert.Equal(64, f.Sha256.Length));
        }

        [Fact]
        public void Never_overwrites_a_file_that_is_already_there()
        {
            string target = Path.Combine(Mods, "content", "textures", "Cursors", "KeyboardMouse", "ArrowCursor.png");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, Png2);

            string zip = MakeZip("Neon.zip", (Cursor, Png), (Sound, Ogg));

            using var pack = Prepare(zip);
            var result = ModPackManager.Install(pack, Mods, Packs, "Neon");

            Assert.Null(result.Error);
            Assert.Equal(1, result.Installed);
            Assert.Single(result.SkippedExisting);
            Assert.Equal(Png2, File.ReadAllBytes(target));

            // the file that was skipped is not the pack's, so removing the pack leaves it
            Assert.DoesNotContain(ModPackManager.List(Packs)[0].Files, f => f.Path.EndsWith("ArrowCursor.png"));
        }

        [Fact]
        public void Reports_nothing_installed_when_every_file_already_exists()
        {
            string target = Path.Combine(Mods, "content", "sounds", "action_jump.ogg");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, Ogg);

            string zip = MakeZip("Sound.zip", (Sound, Ogg));

            using var pack = Prepare(zip);
            var result = ModPackManager.Install(pack, Mods, Packs, "Sound");

            Assert.Equal("nothing-installed", result.Error);
            Assert.Empty(ModPackManager.List(Packs));
        }

        [Fact]
        public void Refuses_an_invalid_name()
        {
            string zip = MakeZip("x.zip", (Cursor, Png));

            using var pack = Prepare(zip);

            Assert.Equal("invalid-name", ModPackManager.Install(pack, Mods, Packs, "  ").Error);
            Assert.Equal("invalid-name", ModPackManager.Install(pack, Mods, Packs, "<>").Error);
            Assert.False(Directory.Exists(Path.Combine(Mods, "content")));
        }

        [Fact]
        public void Refuses_a_pack_with_nothing_allowed()
        {
            string zip = MakeZip("exe.zip", ("RobloxPlayerBeta.exe", Exe));

            using var pack = Prepare(zip);

            Assert.Equal("nothing-allowed", ModPackManager.Install(pack, Mods, Packs, "Bad").Error);
            Assert.Empty(Directory.GetFiles(Mods, "*", SearchOption.AllDirectories));
        }

        [Fact]
        public void Refuses_a_pack_that_had_an_error()
        {
            string path = Path.Combine(_root, "fake.zip");
            File.WriteAllText(path, "nope");

            using var pack = Prepare(path);

            Assert.Equal("not-a-zip", ModPackManager.Install(pack, Mods, Packs, "Fake").Error);
        }

        [Fact]
        public void Refuses_a_name_that_is_already_installed()
        {
            using (var first = Prepare(MakeZip("a.zip", (Cursor, Png))))
                Assert.Null(ModPackManager.Install(first, Mods, Packs, "Same").Error);

            using var second = Prepare(MakeZip("b.zip", (Sound, Ogg)));

            Assert.Equal("already-installed", ModPackManager.Install(second, Mods, Packs, "same").Error);
            Assert.False(File.Exists(Path.Combine(Mods, "content", "sounds", "action_jump.ogg")));
        }

        [Fact]
        public void Limits_how_many_packs_can_be_installed()
        {
            var limits = new PackLimits { MaxPacks = 2 };

            for (int i = 0; i < 2; i++)
            {
                using var pack = Prepare(MakeZip($"p{i}.zip", ($"content/sounds/s{i}.ogg", Ogg)));
                Assert.Null(ModPackManager.Install(pack, Mods, Packs, $"Pack {i}", limits).Error);
            }

            using var third = Prepare(MakeZip("p3.zip", ("content/sounds/s3.ogg", Ogg)));

            Assert.Equal("too-many-packs", ModPackManager.Install(third, Mods, Packs, "Third", limits).Error);
        }

        [Fact]
        public void A_reserved_device_name_is_a_safe_pack_name()
        {
            using var pack = Prepare(MakeZip("c.zip", (Cursor, Png)));

            Assert.Null(ModPackManager.Install(pack, Mods, Packs, "CON").Error);
            Assert.Equal("CON", Assert.Single(ModPackManager.List(Packs)).Name);
            Assert.DoesNotContain(Directory.GetFiles(Packs), f => Path.GetFileName(f).StartsWith("CON", StringComparison.OrdinalIgnoreCase));
        }

        // ---------------------------------------------------------------- listing

        [Fact]
        public void Lists_nothing_when_there_is_no_folder()
        {
            Assert.Empty(ModPackManager.List(Path.Combine(_root, "nope")));
        }

        [Fact]
        public void Skips_a_manifest_that_cannot_be_read()
        {
            Directory.CreateDirectory(Packs);
            File.WriteAllText(Path.Combine(Packs, "pack-broken.json"), "{ not json");

            Assert.Empty(ModPackManager.List(Packs));
        }

        [Fact]
        public void Skips_a_manifest_whose_name_does_not_match_its_file()
        {
            using (var pack = Prepare(MakeZip("a.zip", (Cursor, Png))))
                ModPackManager.Install(pack, Mods, Packs, "Real");

            string source = Path.Combine(Packs, "pack-Real.json");
            File.Copy(source, Path.Combine(Packs, "pack-Other.json"));

            Assert.Equal("Real", Assert.Single(ModPackManager.List(Packs)).Name);
        }

        [Fact]
        public void Drops_manifest_entries_that_point_outside_the_allowed_places()
        {
            Directory.CreateDirectory(Packs);
            File.WriteAllText(Path.Combine(Packs, "pack-Edited.json"),
                "{\"Name\":\"Edited\",\"Files\":[{\"Path\":\"..\\\\..\\\\victim.txt\",\"Sha256\":\"x\"},{\"Path\":\"RobloxPlayerBeta.exe\",\"Sha256\":\"x\"},{\"Path\":\"content\\\\sounds\\\\ok.ogg\",\"Sha256\":\"x\"}]}");

            var listed = Assert.Single(ModPackManager.List(Packs));

            Assert.Equal("content\\sounds\\ok.ogg", Assert.Single(listed.Files).Path);
        }

        // ---------------------------------------------------------------- removal

        [Fact]
        public void Removes_the_files_the_pack_installed_and_the_empty_folders()
        {
            using (var pack = Prepare(MakeZip("Neon.zip", (Cursor, Png), (Sound, Ogg))))
                ModPackManager.Install(pack, Mods, Packs, "Neon");

            var (removed, kept) = ModPackManager.Remove(Packs, Mods, "Neon");

            Assert.Equal(2, removed);
            Assert.Equal(0, kept);
            Assert.Empty(Directory.GetFiles(Mods, "*", SearchOption.AllDirectories));
            Assert.Empty(Directory.GetDirectories(Mods));
            Assert.True(Directory.Exists(Mods));
            Assert.Empty(ModPackManager.List(Packs));
        }

        [Fact]
        public void Keeps_a_file_the_person_replaced()
        {
            using (var pack = Prepare(MakeZip("Neon.zip", (Cursor, Png), (Sound, Ogg))))
                ModPackManager.Install(pack, Mods, Packs, "Neon");

            string mine = Path.Combine(Mods, "content", "textures", "Cursors", "KeyboardMouse", "ArrowCursor.png");
            File.WriteAllBytes(mine, Png2);

            var (removed, kept) = ModPackManager.Remove(Packs, Mods, "Neon");

            Assert.Equal(1, removed);
            Assert.Equal(1, kept);
            Assert.Equal(Png2, File.ReadAllBytes(mine));
            Assert.False(File.Exists(Path.Combine(Mods, "content", "sounds", "action_jump.ogg")));
        }

        [Fact]
        public void Does_not_touch_other_files_in_the_same_folders()
        {
            string other = Path.Combine(Mods, "content", "sounds", "mine.ogg");
            Directory.CreateDirectory(Path.GetDirectoryName(other)!);
            File.WriteAllBytes(other, Ogg);

            using (var pack = Prepare(MakeZip("S.zip", (Sound, Ogg))))
                ModPackManager.Install(pack, Mods, Packs, "S");

            ModPackManager.Remove(Packs, Mods, "S");

            Assert.True(File.Exists(other));
        }

        [Fact]
        public void Removing_an_unknown_pack_does_nothing()
        {
            Assert.Equal((0, 0), ModPackManager.Remove(Packs, Mods, "Nothing"));
            Assert.Equal((0, 0), ModPackManager.Remove(Packs, Mods, null));
        }

        [Fact]
        public void A_manifest_cannot_be_used_to_delete_files_outside_the_mods_folder()
        {
            string victim = Path.Combine(_root, "victim.txt");
            File.WriteAllText(victim, "keep me");

            Directory.CreateDirectory(Packs);
            File.WriteAllText(Path.Combine(Packs, "pack-Evil.json"),
                "{\"Name\":\"Evil\",\"Files\":[{\"Path\":\"..\\\\victim.txt\",\"Sha256\":\"x\"}]}");

            ModPackManager.Remove(Packs, Mods, "Evil");

            Assert.True(File.Exists(victim));
        }
    }
}
