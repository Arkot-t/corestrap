namespace Prismstrap.Models
{
    /// <summary>One thing Prismstrap connects to the internet for.</summary>
    public sealed class NetworkEndpoint
    {
        public string Id { get; }

        /// <summary>The server names, lowercase and without a scheme. Empty when nothing leaves the computer.</summary>
        public IReadOnlyList<string> Hosts { get; }

        /// <summary>True when Prismstrap cannot do its job without it, so there is no switch.</summary>
        public bool Required { get; }

        /// <summary>The name of the setting that turns it off, or null.</summary>
        public string? Setting { get; }

        public NetworkEndpoint(string id, IReadOnlyList<string> hosts, bool required, string? setting = null)
        {
            Id = id;
            Hosts = hosts;
            Required = required;
            Setting = setting;
        }
    }

    /// <summary>
    /// Every server Prismstrap talks to, and why (POLICY.md, section 6). The settings page shows this list, and the policy guard
    /// fails the build when the code contains a server name that is not here (or on the guard's short list of addresses that are
    /// only shown as links), so a new connection cannot be added without being listed and reviewed.
    /// </summary>
    public static class NetworkInventory
    {
        public static readonly IReadOnlyList<NetworkEndpoint> Endpoints = new[]
        {
            // Roblox's own servers: the files of the game and the number of its current version
            new NetworkEndpoint("RobloxDownloads", new[]
            {
                "setup.rbxcdn.com", "setup-aws.rbxcdn.com", "setup-ak.rbxcdn.com", "roblox-setup.cachefly.net", "s3.amazonaws.com"
            }, required: true),

            new NetworkEndpoint("RobloxVersion", new[]
            {
                "clientsettingscdn.roblox.com", "clientsettings.roblox.com"
            }, required: true),

            // public Roblox web APIs, without credentials: the name and icon of the game being played, and the avatar if it is shown
            new NetworkEndpoint("RobloxGameInfo", new[]
            {
                "games.roblox.com", "thumbnails.roblox.com", "users.roblox.com"
            }, required: false, setting: "EnableActivityTracking"),

            // this project's releases on GitHub; the files are served from GitHub's release storage
            new NetworkEndpoint("Updates", new[]
            {
                "api.github.com", "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com"
            }, required: false, setting: "CheckForUpdates"),

            // a third-party service that turns a server's address into a city; the address is sent to it
            new NetworkEndpoint("ServerLocation", new[]
            {
                "ipinfo.io"
            }, required: false, setting: "ShowServerDetails"),

            new NetworkEndpoint("Newsfeed", new[]
            {
                "arkot-t.github.io"
            }, required: false, setting: "ShowNewsfeed"),

            // Discord's rich presence talks to the Discord app on the same computer, not to the internet
            new NetworkEndpoint("Discord", Array.Empty<string>(), required: false, setting: "UseDiscordRichPresence")
        };

        public static IEnumerable<string> Hosts => Endpoints.SelectMany(endpoint => endpoint.Hosts);

        public static bool IsKnownHost(string? host) =>
            !String.IsNullOrWhiteSpace(host) && Hosts.Contains(host.Trim().ToLowerInvariant(), StringComparer.Ordinal);
    }
}
