namespace Prismstrap
{
    /// <summary>
    /// The FastFlags that Roblox's own allowlist lets a client configuration set.
    ///
    /// Source: Roblox DevForum announcement "Allowlist for local client configuration via Fast Flags",
    /// 29 September 2025 (https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569).
    /// Roblox states that the list can change, and that a flag which is not on it is ignored by the client.
    ///
    /// Prismstrap never writes a flag that is not on this list, because it would have no effect and because the project
    /// only offers settings Roblox permits (see POLICY.md). The class has no dependency on the rest of the application
    /// so it can be unit tested on its own. When Roblox changes its list, change <see cref="Names"/> and nothing else.
    /// </summary>
    public static class FastFlagAllowlist
    {
        public const string SourceUrl = "https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569";

        public static readonly string SourceDate = "2025-09-29";

        public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal)
        {
            // geometry
            "DFIntCSGLevelOfDetailSwitchingDistance",
            "DFIntCSGLevelOfDetailSwitchingDistanceL12",
            "DFIntCSGLevelOfDetailSwitchingDistanceL23",
            "DFIntCSGLevelOfDetailSwitchingDistanceL34",

            // rendering
            "FFlagHandleAltEnterFullscreenManually",
            "DFFlagTextureQualityOverrideEnabled",
            "DFIntTextureQualityOverride",
            "FIntDebugForceMSAASamples",
            "DFFlagDisableDPIScale",
            "FFlagDebugGraphicsPreferD3D11",
            "FFlagDebugSkyGray",
            "DFFlagDebugPauseVoxelizer",
            "DFIntDebugFRMQualityLevelOverride",
            "FIntFRMMaxGrassDistance",
            "FIntFRMMinGrassDistance",
            "FFlagDebugGraphicsPreferVulkan",
            "FFlagDebugGraphicsPreferOpenGL",

            // user interface
            "FIntGrassMovementReducedMotionFactor",
        };

        /// <summary>Names are case sensitive, exactly as the client reads them.</summary>
        public static bool IsAllowed(string? name) => name is not null && Names.Contains(name);

        /// <summary>
        /// Splits a set of flags into the ones Roblox accepts and the names that were left out.
        /// The result keeps the original order and values.
        /// </summary>
        public static (Dictionary<string, object> Allowed, List<string> Rejected) Filter(IEnumerable<KeyValuePair<string, object>> flags)
        {
            var allowed = new Dictionary<string, object>();
            var rejected = new List<string>();

            foreach (var pair in flags)
            {
                if (IsAllowed(pair.Key))
                    allowed[pair.Key] = pair.Value;
                else
                    rejected.Add(pair.Key);
            }

            return (allowed, rejected);
        }
    }
}
