namespace Prismstrap.Tests
{
    public class SettingsImporterTests
    {
        // JSON written with single quotes keeps the tests readable; this turns them into the real thing
        private static string J(string text) => text.Replace('\'', '"');

        private static bool Supported(string code) => code is "es-ES" or "en-US" or "pt-BR";

        private static ImportPlan Plan(ImportSource source, string settings, string? flags = null) =>
            SettingsImporter.Plan(source, settings, flags, Supported);

        [Fact]
        public void TakesTheOnOffSettingsItKnows()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"
                { 'CheckForUpdates': false, 'ConfirmLaunches': true, 'UseDiscordRichPresence': false, 'ShowServerDetails': true }
                "));

            Assert.Equal(4, plan.Booleans.Count);
            Assert.False(plan.Booleans["CheckForUpdates"]);
            Assert.True(plan.Booleans["ConfirmLaunches"]);
            Assert.False(plan.Booleans["UseDiscordRichPresence"]);
            Assert.True(plan.Booleans["ShowServerDetails"]);
        }

        [Fact]
        public void NeverTakesTelemetryCookiesOrOtherSettingsOutsideTheList()
        {
            var plan = Plan(ImportSource.Fishstrap, J(@"
                { 'EnableAnalytics': true, 'AllowCookieAccess': true, 'EnableWindowManipulation': true,
                  'FakeBorderlessFullscreen': true, 'Channel': 'zcanary', 'RobloxDomain': 'example.test',
                  'EnableBetterMatchmaking': true, 'UseFastFlagManager': false, 'DeveloperMode': true }
                "));

            Assert.Empty(plan.Booleans);
            Assert.True(plan.IsEmpty);
            Assert.Contains(plan.SkippedSettings, s => s.StartsWith("AllowCookieAccess"));
        }

        [Fact]
        public void OnlyRealBooleansCount()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"{ 'CheckForUpdates': 'yes', 'ConfirmLaunches': 1, 'HideRPCButtons': null }"));

            Assert.Empty(plan.Booleans);
        }

        [Fact]
        public void SettingNamesAreMatchedIgnoringCase()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"{ 'checkforupdates': false }"));

            Assert.False(plan.Booleans["CheckForUpdates"]);
        }

        [Theory]
        [InlineData(ImportSource.Bloxstrap, 0, "VistaDialog")]
        [InlineData(ImportSource.Bloxstrap, 4, "ClassicFluentDialog")]
        [InlineData(ImportSource.Bloxstrap, 6, "FluentDialog")]
        [InlineData(ImportSource.Bloxstrap, 7, "FluentAeroDialog")]
        [InlineData(ImportSource.Corestrap, 6, "FluentDialog")]
        // Fishstrap inserted two styles before FluentDialog, so the same style is a different number there
        [InlineData(ImportSource.Fishstrap, 8, "FluentDialog")]
        [InlineData(ImportSource.Fishstrap, 9, "FluentAeroDialog")]
        [InlineData(ImportSource.Fishstrap, 4, "ClassicFluentDialog")]
        public void ReadsStyleNumbersThroughEachProjectsOwnOrder(ImportSource source, int number, string expected)
        {
            var plan = Plan(source, J($@"{{ 'BootstrapperStyle': {number} }}"));

            Assert.Equal(expected, plan.BootstrapperStyle);
        }

        [Theory]
        [InlineData(ImportSource.Bloxstrap, 5)]   // RetiredStyle1
        [InlineData(ImportSource.Bloxstrap, 8)]   // CustomDialog needs extra files
        [InlineData(ImportSource.Fishstrap, 5)]   // TwentyFiveDialog
        [InlineData(ImportSource.Fishstrap, 6)]   // TerminalDialog
        [InlineData(ImportSource.Fishstrap, 7)]   // RetiredStyle1
        [InlineData(ImportSource.Fishstrap, 10)]  // CustomDialog
        public void LeavesOutStylesPrismstrapDoesNotHave(ImportSource source, int number)
        {
            var plan = Plan(source, J($@"{{ 'BootstrapperStyle': {number} }}"));

            Assert.Null(plan.BootstrapperStyle);
            Assert.Contains(plan.SkippedSettings, s => s.StartsWith("BootstrapperStyle"));
        }

        [Theory]
        [InlineData("-1")]
        [InlineData("99")]
        [InlineData("1.5")]
        [InlineData("\"NoSuchStyle\"")]
        [InlineData("true")]
        [InlineData("null")]
        public void NonsenseStylesAreIgnored(string value)
        {
            var plan = Plan(ImportSource.Bloxstrap, J($@"{{ 'BootstrapperStyle': {value} }}"));

            Assert.Null(plan.BootstrapperStyle);
        }

        [Fact]
        public void StylesWrittenAsNamesAreAccepted()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"{ 'BootstrapperStyle': 'ProgressDialog' }"));

            Assert.Equal("ProgressDialog", plan.BootstrapperStyle);
        }

        [Theory]
        [InlineData(0, "Default")]
        [InlineData(1, "Light")]
        [InlineData(2, "Dark")]
        public void ReadsThemes(int number, string expected) =>
            Assert.Equal(expected, Plan(ImportSource.Fishstrap, J($@"{{ 'Theme': {number} }}")).Theme);

        [Fact]
        public void UnknownThemesAreIgnored()
        {
            Assert.Null(Plan(ImportSource.Bloxstrap, J(@"{ 'Theme': 3 }")).Theme);
            Assert.Null(Plan(ImportSource.Bloxstrap, J(@"{ 'Theme': 'Neon' }")).Theme);
        }

        [Theory]
        [InlineData("es-ES", "es-ES")]
        [InlineData("pt-BR", "pt-BR")]
        [InlineData("nil", null)]
        [InlineData("", null)]
        [InlineData("xx-XX", null)]
        public void LocaleIsTakenOnlyWhenPrismstrapHasIt(string code, string? expected) =>
            Assert.Equal(expected, Plan(ImportSource.Bloxstrap, J($@"{{ 'Locale': '{code}' }}")).Locale);

        [Fact]
        public void CustomIntegrationsAreNeverImportedAndAreReported()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"
                { 'CustomIntegrations': [ { 'Name': 'x', 'Location': 'C:\\tool.exe', 'LaunchArgs': '', 'Delay': 0, 'PreLaunch': false, 'AutoClose': true } ] }
                "));

            Assert.True(plan.IsEmpty);
            Assert.Contains(plan.SkippedSettings, s => s.StartsWith("CustomIntegrations"));
        }

        [Fact]
        public void AnEmptyIntegrationListIsNotWorthMentioning()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"{ 'CustomIntegrations': [] }"));

            Assert.Empty(plan.SkippedSettings);
        }

        [Fact]
        public void FlagsKeepOnlyWhatRobloxAllowsAndAsText()
        {
            var plan = Plan(ImportSource.Bloxstrap, "{}", J(@"
                {
                  'FIntDebugForceMSAASamples': '4',
                  'DFFlagDisableDPIScale': 'True',
                  'DFIntTextureQualityOverride': 2,
                  'FFlagDebugGraphicsPreferVulkan': true,
                  'DFIntTaskSchedulerTargetFps': '9999',
                  'FFlagSomethingElse': 'True',
                  'FFlagHandleAltEnterFullscreenManually': null
                }
                "));

            Assert.Equal(4, plan.Flags.Count);
            Assert.Equal("4", plan.Flags["FIntDebugForceMSAASamples"]);
            Assert.Equal("True", plan.Flags["DFFlagDisableDPIScale"]);
            Assert.Equal("2", plan.Flags["DFIntTextureQualityOverride"]);
            Assert.Equal("True", plan.Flags["FFlagDebugGraphicsPreferVulkan"]);
            Assert.Equal(new[] { "DFIntTaskSchedulerTargetFps", "FFlagSomethingElse", "FFlagHandleAltEnterFullscreenManually" }, plan.SkippedFlags);
        }

        [Fact]
        public void AnUnreadableFlagsFileDoesNotStopTheRest()
        {
            var plan = Plan(ImportSource.Bloxstrap, J(@"{ 'CheckForUpdates': false }"), "{ not json");

            Assert.False(plan.Booleans["CheckForUpdates"]);
            Assert.Empty(plan.Flags);
            Assert.Contains(plan.SkippedSettings, s => s.StartsWith("FastFlags"));
        }

        [Fact]
        public void NoFlagsFileMeansNoFlags()
        {
            Assert.Empty(Plan(ImportSource.Bloxstrap, "{}", null).Flags);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[1,2]")]
        public void BrokenSettingsFilesAreReportedNotGuessed(string text) =>
            Assert.ThrowsAny<JsonException>(() => Plan(ImportSource.Bloxstrap, text));

        [Fact]
        public void CommentsAndTrailingCommasAreTolerated()
        {
            var plan = Plan(ImportSource.Bloxstrap, "{ // note\n \"CheckForUpdates\": false, }");

            Assert.False(plan.Booleans["CheckForUpdates"]);
        }

        [Fact]
        public void EveryImportableSettingIsAPlainOnOffSetting()
        {
            // a guard against someone adding a name that is risky to import: this list is reviewed as policy
            var risky = new[] { "AllowCookieAccess", "EnableAnalytics", "EnableWindowManipulation", "FakeBorderlessFullscreen", "UseDisableAppPatch", "ForceLocalData" };

            Assert.Empty(SettingsImporter.ImportableBooleans.Intersect(risky));
            Assert.Equal(SettingsImporter.ImportableBooleans.Count, SettingsImporter.ImportableBooleans.Distinct().Count());
        }
    }
}
