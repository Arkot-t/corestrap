using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class ModAllowlistTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "prismstrap-modtests-" + Guid.NewGuid().ToString("N"));

        public ModAllowlistTests() => Directory.CreateDirectory(_root);

        public void Dispose() => Directory.Delete(_root, true);

        private string Write(string relativePath, byte[] content)
        {
            string full = Path.Combine(_root, relativePath.Replace('\\', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, content);
            return full;
        }

        private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        private static readonly byte[] Exe = { (byte)'M', (byte)'Z', 0x90, 0x00, 0x03, 0x00 };

        // ---------------------------------------------------------------- paths

        [Theory]
        [InlineData(@"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", ModAllowlist.Category.Cursor)]
        [InlineData(@"content\textures\Cursors\KeyboardMouse\ArrowFarCursor.png", ModAllowlist.Category.Cursor)]
        [InlineData(@"CONTENT\TEXTURES\CURSORS\ArrowCursor.PNG", ModAllowlist.Category.Cursor)]
        [InlineData("content/textures/Cursors/KeyboardMouse/ArrowCursor.png", ModAllowlist.Category.Cursor)]
        [InlineData(@"content\sounds\action_jump.mp3", ModAllowlist.Category.Sound)]
        [InlineData(@"content\sounds\ui\click.ogg", ModAllowlist.Category.Sound)]
        [InlineData(@"content\sounds\x.wav", ModAllowlist.Category.Sound)]
        [InlineData(@"content\fonts\CustomFont.ttf", ModAllowlist.Category.Font)]
        [InlineData(@"content\fonts\TwemojiMozilla.ttf", ModAllowlist.Category.Font)]
        [InlineData(@"content\fonts\Foo.otf", ModAllowlist.Category.Font)]
        [InlineData(@"content\fonts\Foo.ttc", ModAllowlist.Category.Font)]
        [InlineData(@"content\fonts\families\Montserrat.json", ModAllowlist.Category.FontFamily)]
        [InlineData(@"content\textures\sky\sky512_bk.tex", ModAllowlist.Category.Skybox)]
        [InlineData(@"content\textures\sky\sky512_up.png", ModAllowlist.Category.Skybox)]
        [InlineData(@"ClientSettings\ClientAppSettings.json", ModAllowlist.Category.FastFlags)]
        [InlineData(@"clientsettings\clientappsettings.json", ModAllowlist.Category.FastFlags)]
        public void Allows_listed_locations(string path, ModAllowlist.Category expected)
        {
            var verdict = ModAllowlist.CheckPath(path);

            Assert.True(verdict.Allowed, verdict.Reason);
            Assert.Equal(expected, verdict.Category);
        }

        [Theory]
        // programs and libraries, anywhere
        [InlineData(@"RobloxPlayerBeta.exe")]
        [InlineData(@"RobloxPlayerBeta.dll")]
        [InlineData(@"dxgi.dll")]
        [InlineData(@"content\sounds\evil.dll")]
        [InlineData(@"content\fonts\evil.exe")]
        [InlineData(@"content\sounds\evil.mp3.exe")]
        [InlineData(@"content\sounds\evil.exe.mp3.bat")]
        [InlineData(@"content\textures\Cursors\run.cmd")]
        [InlineData(@"content\fonts\run.ps1")]
        [InlineData(@"content\scripts\x.lua")]
        // meshes and place files
        [InlineData(@"content\meshes\x.mesh")]
        [InlineData(@"content\textures\sky\x.mesh")]
        [InlineData(@"ExtraContent\places\Mobile.rbxl")]
        [InlineData(@"content\sounds\x.rbxl")]
        // right extension, wrong place
        [InlineData(@"content\textures\other\x.png")]
        [InlineData(@"x.png")]
        [InlineData(@"content\fonts\sub\x.ttf")]
        [InlineData(@"content\fonts\families\x.ttf")]
        [InlineData(@"content\textures\sky\sub\x.png")]
        [InlineData(@"PlatformContent\pc\textures\sky\x.tex")]
        [InlineData(@"content\textures\x.png")]
        // settings folder: exactly one file
        [InlineData(@"ClientSettings\Other.json")]
        [InlineData(@"ClientSettings\ClientAppSettings.json.bak")]
        [InlineData(@"ClientSettings\sub\ClientAppSettings.json")]
        // escaping, absolute paths, streams, device names
        [InlineData(@"content\sounds\..\..\RobloxPlayerBeta.exe")]
        [InlineData(@"..\content\sounds\x.mp3")]
        [InlineData(@"content\sounds\..\sounds\x.mp3")]
        [InlineData(@"content\.\sounds\x.mp3")]
        [InlineData(@"\content\sounds\x.mp3")]
        [InlineData(@"C:\content\sounds\x.mp3")]
        [InlineData(@"content\sounds\x.mp3:evil.exe")]
        [InlineData(@"content\sounds\x.mp3::$DATA")]
        [InlineData(@"content\sounds\NUL.mp3")]
        [InlineData(@"content\sounds\com1.ogg")]
        [InlineData("content\\sounds\\x.mp3.")]
        [InlineData("content\\sounds\\x.mp3 ")]
        [InlineData("content\\sounds\\\\x.mp3")]
        [InlineData("content\\sounds\\x?.mp3")]
        [InlineData("content\\sounds\\x*.mp3")]
        [InlineData("content\\sounds\\x\0.mp3")]
        // degenerate
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(@"content\sounds\")]
        [InlineData(@"content\sounds")]
        [InlineData(@"content\sounds\.mp3x")]
        public void Denies_everything_else(string path)
        {
            var verdict = ModAllowlist.CheckPath(path);

            Assert.False(verdict.Allowed, $"'{path}' must not be allowed");
            Assert.NotEmpty(verdict.Reason);
        }

        [Fact]
        public void Denies_null_path() => Assert.False(ModAllowlist.CheckPath(null).Allowed);

        // ---------------------------------------------------------------- content

        [Fact]
        public void A_real_png_cursor_is_allowed()
        {
            Write(@"content\textures\Cursors\KeyboardMouse\ArrowCursor.png", Png);

            Assert.True(ModAllowlist.Check(_root, @"content\textures\Cursors\KeyboardMouse\ArrowCursor.png").Allowed);
        }

        [Fact]
        public void A_program_renamed_to_png_is_denied()
        {
            Write(@"content\textures\Cursors\ArrowCursor.png", Exe);

            var verdict = ModAllowlist.Check(_root, @"content\textures\Cursors\ArrowCursor.png");

            Assert.False(verdict.Allowed);
        }

        [Theory]
        [InlineData("MZ")]
        [InlineData("\u007fELF")]
        [InlineData("PK\u0003\u0004")]
        [InlineData("#!/bin/sh")]
        public void Executable_signatures_are_denied_even_where_no_format_is_known(string header)
        {
            Write(@"content\textures\sky\sky512_bk.tex", System.Text.Encoding.Latin1.GetBytes(header + "padding-padding"));

            Assert.False(ModAllowlist.Check(_root, @"content\textures\sky\sky512_bk.tex").Allowed);
        }

        [Fact]
        public void A_tex_file_without_executable_signature_is_allowed()
        {
            Write(@"content\textures\sky\sky512_bk.tex", new byte[] { 0x44, 0x44, 0x53, 0x20, 1, 2, 3, 4 });

            Assert.True(ModAllowlist.Check(_root, @"content\textures\sky\sky512_bk.tex").Allowed);
        }

        [Fact]
        public void An_empty_file_is_denied()
        {
            Write(@"content\sounds\x.mp3", Array.Empty<byte>());

            Assert.False(ModAllowlist.Check(_root, @"content\sounds\x.mp3").Allowed);
        }

        [Theory]
        [InlineData(@"content\sounds\a.mp3", new byte[] { (byte)'I', (byte)'D', (byte)'3', 3, 0 })]
        [InlineData(@"content\sounds\b.mp3", new byte[] { 0xFF, 0xFB, 0x90, 0x00 })]
        [InlineData(@"content\sounds\c.ogg", new byte[] { (byte)'O', (byte)'g', (byte)'g', (byte)'S', 0 })]
        [InlineData(@"content\sounds\d.wav", new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'A', (byte)'V', (byte)'E' })]
        [InlineData(@"content\fonts\a.ttf", new byte[] { 0x00, 0x01, 0x00, 0x00, 0, 0 })]
        [InlineData(@"content\fonts\b.otf", new byte[] { (byte)'O', (byte)'T', (byte)'T', (byte)'O', 0 })]
        [InlineData(@"content\fonts\c.ttc", new byte[] { (byte)'t', (byte)'t', (byte)'c', (byte)'f', 0 })]
        [InlineData(@"content\textures\sky\a.jpg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0 })]
        public void Recognised_formats_with_the_right_signature_are_allowed(string path, byte[] content)
        {
            Write(path, content);

            var verdict = ModAllowlist.Check(_root, path);

            Assert.True(verdict.Allowed, verdict.Reason);
        }

        [Theory]
        [InlineData(@"content\sounds\a.mp3")]
        [InlineData(@"content\sounds\c.ogg")]
        [InlineData(@"content\sounds\d.wav")]
        [InlineData(@"content\fonts\a.ttf")]
        [InlineData(@"content\textures\sky\a.jpg")]
        [InlineData(@"content\textures\sky\a.png")]
        public void Recognised_formats_with_plain_text_content_are_denied(string path)
        {
            Write(path, System.Text.Encoding.ASCII.GetBytes("this is just text, not media"));

            Assert.False(ModAllowlist.Check(_root, path).Allowed);
        }

        [Fact]
        public void A_json_object_is_allowed_for_flags_and_font_families()
        {
            Write(@"ClientSettings\ClientAppSettings.json", System.Text.Encoding.UTF8.GetBytes("{ \"FFlagExample\": true }"));
            Write(@"content\fonts\families\Foo.json", System.Text.Encoding.UTF8.GetBytes("{ \"name\": \"Foo\", \"faces\": [] }"));

            Assert.True(ModAllowlist.Check(_root, @"ClientSettings\ClientAppSettings.json").Allowed);
            Assert.True(ModAllowlist.Check(_root, @"content\fonts\families\Foo.json").Allowed);
        }

        [Theory]
        [InlineData("[1, 2, 3]")]
        [InlineData("\"just a string\"")]
        [InlineData("{ not json")]
        [InlineData("MZ{}")]
        public void Json_that_is_not_an_object_is_denied(string content)
        {
            Write(@"ClientSettings\ClientAppSettings.json", System.Text.Encoding.UTF8.GetBytes(content));

            Assert.False(ModAllowlist.Check(_root, @"ClientSettings\ClientAppSettings.json").Allowed);
        }

        [Fact]
        public void An_oversized_json_file_is_denied()
        {
            string big = "{ \"a\": \"" + new string('x', 1024 * 1024 + 10) + "\" }";
            Write(@"ClientSettings\ClientAppSettings.json", System.Text.Encoding.UTF8.GetBytes(big));

            Assert.False(ModAllowlist.Check(_root, @"ClientSettings\ClientAppSettings.json").Allowed);
        }

        [Fact]
        public void A_missing_file_is_denied_not_thrown()
        {
            Assert.False(ModAllowlist.Check(_root, @"content\sounds\missing.mp3").Allowed);
        }

        [Fact]
        public void A_path_that_resolves_outside_the_mods_folder_is_denied()
        {
            var verdict = ModAllowlist.Check(_root, @"content\sounds\..\..\..\x.mp3");

            Assert.False(verdict.Allowed);
        }
    }
}
