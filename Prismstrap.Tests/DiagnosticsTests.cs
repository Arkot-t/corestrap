using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class DiagnosticsTests
    {
        private static DiagnosticSnapshot Healthy() => new()
        {
            AppVersion = "0.1.0",
            CommitHash = "abc1234",
            OsDescription = "Windows 11 Pro",
            OsBuild = 22631,
            Is64BitOs = true,
            IsServerEdition = false,
            RuntimeDescription = ".NET 6.0.36",
            WebView2Version = "120.0.2210.91",
            InstallDrive = "C:",
            FreeBytes = 50L * 1024 * 1024 * 1024,
            RobloxInstalled = true,
            RobloxVersion = "version-0123456789abcdef",
            GraphicsAdapters = "NVIDIA GeForce RTX 3060",
            RobloxReachable = true
        };

        private static CheckResult Find(IEnumerable<CheckResult> results, string id) => results.Single(r => r.Id == id);

        [Fact]
        public void A_healthy_computer_has_no_warnings_or_problems()
        {
            var results = DiagnosticChecks.Evaluate(Healthy());

            Assert.Equal(DiagnosticChecks.CheckIds.Count, results.Count);
            Assert.Equal(CheckStatus.Ok, DiagnosticChecks.Worst(results));
        }

        [Fact]
        public void Every_check_has_an_english_title() =>
            Assert.All(DiagnosticChecks.CheckIds, id => Assert.True(DiagnosticChecks.EnglishTitles.ContainsKey(id), id));

        [Fact]
        public void The_results_come_in_the_order_of_the_ids()
        {
            var results = DiagnosticChecks.Evaluate(Healthy());

            Assert.Equal(DiagnosticChecks.CheckIds, results.Select(r => r.Id).ToList());
        }

        [Fact]
        public void Windows_Server_is_a_warning_because_Roblox_does_not_support_it()
        {
            var snapshot = Healthy();
            snapshot.IsServerEdition = true;

            Assert.Equal(CheckStatus.Warning, Find(DiagnosticChecks.Evaluate(snapshot), "Os").Status);
        }

        [Fact]
        public void A_windows_older_than_windows_10_is_a_problem()
        {
            var snapshot = Healthy();
            snapshot.OsBuild = 9600;

            Assert.Equal(CheckStatus.Problem, Find(DiagnosticChecks.Evaluate(snapshot), "Os").Status);
        }

        [Fact]
        public void A_32_bit_windows_is_a_problem()
        {
            var snapshot = Healthy();
            snapshot.Is64BitOs = false;

            Assert.Equal(CheckStatus.Problem, Find(DiagnosticChecks.Evaluate(snapshot), "Architecture").Status);
        }

        [Fact]
        public void A_missing_webview2_is_a_warning()
        {
            var snapshot = Healthy();
            snapshot.WebView2Version = null;

            Assert.Equal(CheckStatus.Warning, Find(DiagnosticChecks.Evaluate(snapshot), "WebView2").Status);
        }

        [Theory]
        [InlineData(10L * 1024 * 1024 * 1024, CheckStatus.Ok)]
        [InlineData(2L * 1024 * 1024 * 1024, CheckStatus.Warning)]
        [InlineData(500L * 1024 * 1024, CheckStatus.Problem)]
        public void Disk_space_is_graded(long free, CheckStatus expected)
        {
            var snapshot = Healthy();
            snapshot.FreeBytes = free;

            Assert.Equal(expected, Find(DiagnosticChecks.Evaluate(snapshot), "Disk").Status);
        }

        [Fact]
        public void Unknown_disk_space_is_only_information()
        {
            var snapshot = Healthy();
            snapshot.FreeBytes = null;

            Assert.Equal(CheckStatus.Info, Find(DiagnosticChecks.Evaluate(snapshot), "Disk").Status);
        }

        [Fact]
        public void A_missing_roblox_is_information_not_a_problem()
        {
            var snapshot = Healthy();
            snapshot.RobloxInstalled = false;

            Assert.Equal(CheckStatus.Info, Find(DiagnosticChecks.Evaluate(snapshot), "Roblox").Status);
        }

        [Theory]
        [InlineData("Microsoft Basic Render Driver")]
        [InlineData("Microsoft Remote Display Adapter")]
        [InlineData("Microsoft Hyper-V Video")]
        [InlineData("Parsec Virtual Display Adapter")]
        public void Adapters_that_render_in_software_are_a_warning(string adapter)
        {
            var snapshot = Healthy();
            snapshot.GraphicsAdapters = adapter;

            Assert.Equal(CheckStatus.Warning, Find(DiagnosticChecks.Evaluate(snapshot), "Graphics").Status);
        }

        [Fact]
        public void A_real_adapter_next_to_a_software_one_is_still_flagged_so_the_person_can_see_both()
        {
            var snapshot = Healthy();
            snapshot.GraphicsAdapters = "Intel(R) UHD Graphics, Microsoft Basic Render Driver";

            Assert.Equal(CheckStatus.Warning, Find(DiagnosticChecks.Evaluate(snapshot), "Graphics").Status);
        }

        [Fact]
        public void A_connection_that_failed_is_a_problem_and_keeps_the_reason()
        {
            var snapshot = Healthy();
            snapshot.RobloxReachable = false;
            snapshot.ConnectionError = "The remote name could not be resolved";

            var result = Find(DiagnosticChecks.Evaluate(snapshot), "Connection");

            Assert.Equal(CheckStatus.Problem, result.Status);
            Assert.Contains("remote name", result.Detail);
        }

        [Fact]
        public void A_connection_that_was_not_tested_is_information()
        {
            var snapshot = Healthy();
            snapshot.RobloxReachable = null;

            Assert.Equal(CheckStatus.Info, Find(DiagnosticChecks.Evaluate(snapshot), "Connection").Status);
        }

        [Fact]
        public void The_worst_status_wins()
        {
            var snapshot = Healthy();
            snapshot.WebView2Version = null;     // warning
            snapshot.RobloxReachable = false;    // problem

            Assert.Equal(CheckStatus.Problem, DiagnosticChecks.Worst(DiagnosticChecks.Evaluate(snapshot)));
        }

        // ---- sanitizing

        private static readonly SanitizeContext Person = new()
        {
            UserName = "Maria",
            UserProfilePath = @"C:\Users\Maria",
            MachineName = "MARIA-PC"
        };

        [Fact]
        public void The_profile_folder_user_name_and_computer_name_are_removed()
        {
            string text = @"Opened C:\Users\Maria\AppData\Local\Prismstrap\Logs\x.log on MARIA-PC as Maria";

            string result = DiagnosticChecks.Sanitize(text, Person);

            Assert.DoesNotContain("Maria", result, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(@"%USERPROFILE%\AppData\Local\Prismstrap\Logs\x.log", result);
            Assert.Contains("<computer>", result);
        }

        [Fact]
        public void A_user_name_is_only_replaced_as_a_whole_word()
        {
            var context = new SanitizeContext { UserName = "Sam" };

            Assert.Equal("<user> and Samurai", DiagnosticChecks.Sanitize("Sam and Samurai", context));
        }

        [Fact]
        public void A_very_short_name_is_not_replaced()
        {
            var context = new SanitizeContext { UserName = "Al" };

            Assert.Equal("Also Alabama", DiagnosticChecks.Sanitize("Also Alabama", context));
        }

        [Fact]
        public void The_roblox_session_cookie_is_removed()
        {
            string cookie = "_|WARNING:-DO-NOT-SHARE-THIS.--Sharing-this-will-allow-someone-to-log-in-as-you-and-to-steal-your-ROBUX-and-items.|_ABCDEF0123456789";

            string result = DiagnosticChecks.Sanitize($"cookie was {cookie} ok");

            Assert.DoesNotContain("ABCDEF", result);
            Assert.DoesNotContain("DO-NOT-SHARE", result);
            Assert.Contains("<cookie removed>", result);
        }

        [Theory]
        [InlineData(".ROBLOSECURITY=abcdef")]
        [InlineData(".ROBLOSECURITY: abcdef")]
        public void A_cookie_header_is_removed(string text) =>
            Assert.DoesNotContain("abcdef", DiagnosticChecks.Sanitize(text));

        [Theory]
        [InlineData("Authorization: Bearer abcdefgh12345678")]
        [InlineData("sent Bearer abcdefgh12345678 to server")]
        public void Authorization_values_are_removed(string text) =>
            Assert.DoesNotContain("abcdefgh12345678", DiagnosticChecks.Sanitize(text));

        [Theory]
        [InlineData("server at 128.116.5.21 answered", "128.116.5.21")]
        [InlineData("addr 2001:db8:85a3:0:0:8a2e:370:7334 up", "2001:db8:85a3:0:0:8a2e:370:7334")]
        public void Addresses_are_removed(string text, string address)
        {
            string result = DiagnosticChecks.Sanitize(text);

            Assert.DoesNotContain(address, result);
            Assert.Contains("<ip>", result);
        }

        [Theory]
        [InlineData("version 120.0.2210.91 loaded")]
        [InlineData("runtime 6.0.36")]
        [InlineData("build 22631")]
        public void Versions_are_left_alone(string text) =>
            Assert.Equal(text, DiagnosticChecks.Sanitize(text));

        [Fact]
        public void Emails_are_removed() =>
            Assert.Equal("contact <email> now", DiagnosticChecks.Sanitize("contact someone@example.com now"));

        [Theory]
        [InlineData("UserId: 123456789", "UserId: <id>")]
        [InlineData("userid=987654", "userid=<id>")]
        [InlineData("\"userId\":555555", "\"userId\":<id>")]
        public void Account_numbers_are_removed(string text, string expected) =>
            Assert.Equal(expected, DiagnosticChecks.Sanitize(text));

        [Fact]
        public void Long_keys_are_removed_but_short_identifiers_are_kept()
        {
            string key = new string('a', 48);

            Assert.Equal("key <key> end", DiagnosticChecks.Sanitize($"key {key} end"));
            Assert.Equal("version-0123456789abcdef", DiagnosticChecks.Sanitize("version-0123456789abcdef"));
        }

        [Fact]
        public void Sanitizing_nothing_gives_nothing()
        {
            Assert.Equal("", DiagnosticChecks.Sanitize(null));
            Assert.Equal("", DiagnosticChecks.Sanitize(""));
        }

        // ---- tail and report

        [Fact]
        public void The_tail_keeps_the_last_lines()
        {
            Assert.Equal("c\nd", DiagnosticChecks.Tail("a\r\nb\r\nc\r\nd\r\n", 2));
            Assert.Equal("a\nb", DiagnosticChecks.Tail("a\nb", 10));
            Assert.Equal("", DiagnosticChecks.Tail("a\nb", 0));
            Assert.Equal("", DiagnosticChecks.Tail(null, 5));
        }

        [Fact]
        public void The_report_lists_every_check_and_hides_personal_data()
        {
            var snapshot = Healthy();
            snapshot.RobloxReachable = false;
            snapshot.ConnectionError = @"could not reach 128.116.5.21 from C:\Users\Maria";

            var results = DiagnosticChecks.Evaluate(snapshot);

            string report = DiagnosticChecks.BuildReport(
                snapshot,
                results,
                "Locale: es-ES",
                @"[12:00] opened C:\Users\Maria\file; UserId: 424242; ip 10.1.2.3",
                Person,
                new DateTime(2026, 12, 6, 1, 2, 0, DateTimeKind.Utc));

            Assert.Contains("Prismstrap 0.1.0 (abc1234)", report);
            Assert.Contains("Generated: 2026-12-06 01:02 UTC", report);

            foreach (var title in DiagnosticChecks.EnglishTitles.Values)
                Assert.Contains(title, report);

            Assert.Contains("[PROBLEM] Roblox servers", report);
            Assert.Contains("Locale: es-ES", report);
            Assert.DoesNotContain("Maria", report, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("128.116.5.21", report);
            Assert.DoesNotContain("424242", report);
            Assert.DoesNotContain("10.1.2.3", report);
        }

        [Fact]
        public void The_report_leaves_out_sections_that_are_empty()
        {
            var snapshot = Healthy();

            string report = DiagnosticChecks.BuildReport(snapshot, DiagnosticChecks.Evaluate(snapshot), null, null, null);

            Assert.DoesNotContain("== Settings ==", report);
            Assert.DoesNotContain("== Recent log", report);
        }

        [Fact]
        public void Version_numbers_in_the_checks_are_not_mistaken_for_addresses()
        {
            var snapshot = Healthy();

            string report = DiagnosticChecks.BuildReport(snapshot, DiagnosticChecks.Evaluate(snapshot), null, null, Person);

            Assert.Contains("120.0.2210.91", report);
        }
    }
}
