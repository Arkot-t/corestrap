namespace Prismstrap.Tests
{
    public class FastFlagAllowlistTests
    {
        [Theory]
        [InlineData("FFlagHandleAltEnterFullscreenManually")]
        [InlineData("DFFlagTextureQualityOverrideEnabled")]
        [InlineData("DFIntTextureQualityOverride")]
        [InlineData("FIntDebugForceMSAASamples")]
        [InlineData("DFFlagDisableDPIScale")]
        [InlineData("FFlagDebugGraphicsPreferD3D11")]
        [InlineData("FFlagDebugGraphicsPreferVulkan")]
        [InlineData("FFlagDebugGraphicsPreferOpenGL")]
        [InlineData("FIntGrassMovementReducedMotionFactor")]
        public void ListedFlagsAreAllowed(string name) => Assert.True(FastFlagAllowlist.IsAllowed(name));

        [Theory]
        [InlineData("DFIntTaskSchedulerTargetFps")]
        [InlineData("FFlagDebugDisplayFPS")]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(null)]
        public void UnlistedFlagsAreRefused(string? name) => Assert.False(FastFlagAllowlist.IsAllowed(name));

        [Fact]
        public void NamesAreCaseSensitiveBecauseTheClientReadsThemExactly()
        {
            Assert.False(FastFlagAllowlist.IsAllowed("fflaghandlealtenterfullscreenmanually"));
            Assert.False(FastFlagAllowlist.IsAllowed("FFlagHandleAltEnterFullscreenManually "));
        }

        [Fact]
        public void SnapshotHasTheEighteenFlagsOfTheSeptember2025Announcement()
        {
            // a change to the list is deliberate: update the class and this number together
            Assert.Equal(18, FastFlagAllowlist.Names.Count);
            Assert.Equal("2025-09-29", FastFlagAllowlist.SourceDate);
        }

        [Fact]
        public void EveryListedNameLooksLikeAFlag()
        {
            string[] prefixes = { "FFlag", "DFFlag", "FInt", "DFInt" };

            foreach (string name in FastFlagAllowlist.Names)
            {
                Assert.Contains(prefixes, p => name.StartsWith(p, StringComparison.Ordinal));
                Assert.All(name, c => Assert.True(char.IsLetterOrDigit(c)));
            }
        }

        [Fact]
        public void FilterKeepsAllowedValuesAndReportsTheRest()
        {
            var input = new Dictionary<string, object>
            {
                { "FIntDebugForceMSAASamples", "4" },
                { "DFIntTaskSchedulerTargetFps", "9999" },
                { "DFFlagDisableDPIScale", "True" },
                { "FFlagSomethingElse", "True" },
            };

            var (allowed, rejected) = FastFlagAllowlist.Filter(input);

            Assert.Equal(2, allowed.Count);
            Assert.Equal("4", allowed["FIntDebugForceMSAASamples"]);
            Assert.Equal("True", allowed["DFFlagDisableDPIScale"]);
            Assert.Equal(new[] { "DFIntTaskSchedulerTargetFps", "FFlagSomethingElse" }, rejected);
        }

        [Fact]
        public void FilterOfNothingIsNothing()
        {
            var (allowed, rejected) = FastFlagAllowlist.Filter(new Dictionary<string, object>());

            Assert.Empty(allowed);
            Assert.Empty(rejected);
        }
    }
}
