using System.Text.RegularExpressions;

using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class NetworkInventoryTests
    {
        [Fact]
        public void Hosts_are_lowercase_names_without_a_scheme_or_path()
        {
            foreach (string host in NetworkInventory.Hosts)
            {
                Assert.Matches(@"^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$", host);
                Assert.Contains('.', host);
            }
        }

        [Fact]
        public void A_host_is_listed_under_only_one_purpose()
        {
            var all = NetworkInventory.Hosts.ToList();

            Assert.Equal(all.Count, all.Distinct().Count());
        }

        [Fact]
        public void Ids_are_unique_and_every_endpoint_that_is_not_required_has_a_switch()
        {
            Assert.Equal(NetworkInventory.Endpoints.Count, NetworkInventory.Endpoints.Select(e => e.Id).Distinct().Count());

            foreach (var endpoint in NetworkInventory.Endpoints)
            {
                if (endpoint.Required)
                    Assert.Null(endpoint.Setting);
                else
                    Assert.False(String.IsNullOrEmpty(endpoint.Setting), endpoint.Id);
            }
        }

        [Fact]
        public void Only_the_discord_entry_has_no_hosts_because_it_stays_on_the_computer()
        {
            var withoutHosts = NetworkInventory.Endpoints.Where(e => e.Hosts.Count == 0).Select(e => e.Id).ToList();

            Assert.Equal(new[] { "Discord" }, withoutHosts);
        }

        [Theory]
        [InlineData("setup.rbxcdn.com", true)]
        [InlineData("SETUP.RBXCDN.COM", true)]
        [InlineData(" ipinfo.io ", true)]
        [InlineData("example.com", false)]
        [InlineData("evil-setup.rbxcdn.com", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Hosts_are_looked_up_exactly(string? host, bool expected) =>
            Assert.Equal(expected, NetworkInventory.IsKnownHost(host));

        [Fact]
        public void The_third_party_lookup_and_the_newsfeed_are_not_required()
        {
            Assert.False(NetworkInventory.Endpoints.Single(e => e.Id == "ServerLocation").Required);
            Assert.False(NetworkInventory.Endpoints.Single(e => e.Id == "Newsfeed").Required);
        }

        [Fact]
        public void Every_switch_names_a_real_setting()
        {
            // the names are the properties of Settings, which the page binds to; this keeps a typo from hiding a switch
            string[] known = { "EnableActivityTracking", "CheckForUpdates", "ShowServerDetails", "ShowNewsfeed", "UseDiscordRichPresence" };

            foreach (var endpoint in NetworkInventory.Endpoints.Where(e => e.Setting is not null))
                Assert.Contains(endpoint.Setting!, known);
        }
    }
}
