using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class InviteLinkTests
    {
        private const string Site = "https://arkot-t.github.io/prismstrap";
        private const string Guid1 = "0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10";

        private static JsonElement Vectors()
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "invite-vectors.json")));
            return document.RootElement.Clone();
        }

        public static IEnumerable<object[]> ValidVectors()
        {
            foreach (var v in Vectors().GetProperty("valid").EnumerateArray())
            {
                yield return new object[]
                {
                    v.GetProperty("placeId").GetInt64(),
                    v.GetProperty("gameInstanceId").GetString()!,
                    v.GetProperty("launchData").ValueKind == JsonValueKind.Null ? null! : v.GetProperty("launchData").GetString()!,
                    v.GetProperty("fragment").GetString()!
                };
            }
        }

        [Theory]
        [MemberData(nameof(ValidVectors))]
        public void Builds_the_link_the_page_expects(long placeId, string instanceId, string? launchData, string fragment)
        {
            Assert.Equal($"{Site}/join/#{fragment}", InviteLink.BuildWebLink(Site, placeId, instanceId, launchData));
        }

        [Fact]
        public void Shares_the_vectors_with_the_page_test()
        {
            // the page test reads the same file; this guards against it being emptied
            Assert.True(Vectors().GetProperty("valid").GetArrayLength() >= 4);
            Assert.True(Vectors().GetProperty("invalidFragments").GetArrayLength() >= 20);
        }

        [Fact]
        public void The_link_never_goes_to_the_site_as_a_query()
        {
            string link = InviteLink.BuildWebLink(Site, 12345, Guid1, "x")!;

            Assert.DoesNotContain('?', link);
            Assert.Equal(1, link.Count(c => c == '#'));
        }

        [Theory]
        [InlineData("https://arkot-t.github.io/prismstrap")]
        [InlineData("https://arkot-t.github.io/prismstrap/")]
        public void A_trailing_slash_on_the_site_is_ignored(string site)
        {
            Assert.StartsWith("https://arkot-t.github.io/prismstrap/join/#placeId=1&", InviteLink.BuildWebLink(site, 1, Guid1, null));
        }

        [Theory]
        [InlineData(0L)]
        [InlineData(-1L)]
        [InlineData(1_000_000_000_000_000_000L)]
        [InlineData(long.MaxValue)]
        [InlineData(long.MinValue)]
        public void Refuses_a_place_id_that_is_not_valid(long placeId)
        {
            Assert.False(InviteLink.IsValidPlaceId(placeId));
            Assert.Null(InviteLink.BuildWebLink(Site, placeId, Guid1, null));
        }

        [Theory]
        [InlineData(1L)]
        [InlineData(920587237L)]
        [InlineData(999_999_999_999_999_999L)]
        public void Accepts_a_place_id_in_range(long placeId)
        {
            Assert.True(InviteLink.IsValidPlaceId(placeId));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("notaguid")]
        [InlineData("0b7d7a3c5c6a4e2e9a113f6d2b9c8e10")]
        [InlineData("{0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10}")]
        [InlineData("(0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10)")]
        [InlineData("0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e1g")]
        [InlineData(" 0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10")]
        [InlineData("0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10&x=1")]
        public void Refuses_an_instance_id_that_is_not_a_guid(string? instanceId)
        {
            Assert.False(InviteLink.IsValidInstanceId(instanceId));
            Assert.Null(InviteLink.BuildWebLink(Site, 1, instanceId, null));
        }

        [Fact]
        public void Writes_the_instance_id_in_lowercase()
        {
            Assert.Contains("gameInstanceId=0b7d7a3c-5c6a-4e2e-9a11-3f6d2b9c8e10", InviteLink.BuildWebLink(Site, 1, Guid1.ToUpperInvariant(), null));
        }

        [Fact]
        public void Launch_data_is_limited_in_length_and_content()
        {
            Assert.True(InviteLink.IsValidLaunchData(null));
            Assert.True(InviteLink.IsValidLaunchData(""));
            Assert.True(InviteLink.IsValidLaunchData(new string('x', InviteLink.MaxLaunchDataLength)));
            Assert.False(InviteLink.IsValidLaunchData(new string('x', InviteLink.MaxLaunchDataLength + 1)));
            Assert.False(InviteLink.IsValidLaunchData("a\0b"));
            Assert.False(InviteLink.IsValidLaunchData("a\nb"));
            Assert.False(InviteLink.IsValidLaunchData("a\u007Fb"));
            Assert.Null(InviteLink.BuildWebLink(Site, 1, Guid1, new string('x', 201)));
        }

        [Fact]
        public void Launch_data_cannot_add_parameters_or_end_the_fragment()
        {
            string link = InviteLink.BuildWebLink(Site, 1, Guid1, "x&accessCode=secret#more?y=1")!;
            string fragment = link[(link.IndexOf('#') + 1)..];

            Assert.Equal(3, fragment.Split('&').Length);
            Assert.DoesNotContain("accessCode=secret", fragment);
            Assert.DoesNotContain('?', fragment);
        }

        [Fact]
        public void Empty_launch_data_is_left_out()
        {
            Assert.DoesNotContain("launchData", InviteLink.BuildWebLink(Site, 1, Guid1, "")!);
        }
    }
}
