using System.Globalization;
using System.Text;

namespace Prismstrap.Models
{
    /// <summary>
    /// The address of the project's invite page (docs/join/), which turns a shared address into a roblox:// link.
    ///
    /// The values travel in the address fragment (after the #), which a browser never sends to the site, so the site does not learn
    /// who invited whom. Only a server of a public game is shared: the page offers a way to join the same place and server that
    /// Roblox's own "join" link does, and nothing that is not already public to anyone in that server.
    ///
    /// The checks mirror docs/join/join.js. Scripts/Checks/invite-vectors.json is run against both. No dependency on the rest of
    /// the application, so it can be unit tested on its own.
    /// </summary>
    public static class InviteLink
    {
        public const int MaxLaunchDataLength = 200;

        // a Roblox place id is a 64-bit number; real ones are far smaller, so this limit never refuses a real game
        private const long PlaceIdLimit = 1_000_000_000_000_000_000L;

        public static bool IsValidPlaceId(long placeId) => placeId > 0 && placeId < PlaceIdLimit;

        public static bool IsValidInstanceId(string? instanceId) =>
            !String.IsNullOrEmpty(instanceId) && instanceId.Length == 36 && Guid.TryParseExact(instanceId, "D", out _);

        public static bool IsValidLaunchData(string? launchData)
        {
            if (launchData is null)
                return true;

            return launchData.Length <= MaxLaunchDataLength && !launchData.Any(c => c < 32 || c == 127);
        }

        /// <summary>
        /// The web invite for a server of a public game, or null when something is not valid: the person is never handed a link that
        /// the page would refuse.
        /// </summary>
        public static string? BuildWebLink(string siteBase, long placeId, string? instanceId, string? launchData)
        {
            if (!IsValidPlaceId(placeId) || !IsValidInstanceId(instanceId) || !IsValidLaunchData(launchData))
                return null;

            var link = new StringBuilder(siteBase.TrimEnd('/'))
                .Append("/join/#placeId=").Append(placeId.ToString(CultureInfo.InvariantCulture))
                .Append("&gameInstanceId=").Append(instanceId!.ToLowerInvariant());

            if (!String.IsNullOrEmpty(launchData))
                link.Append("&launchData=").Append(Uri.EscapeDataString(launchData));

            return link.ToString();
        }
    }
}
