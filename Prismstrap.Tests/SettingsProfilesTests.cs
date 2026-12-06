using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class SettingsProfilesTests
    {
        private static Dictionary<string, object> Flags(params (string, object)[] pairs) =>
            pairs.ToDictionary(p => p.Item1, p => p.Item2);

        private static Dictionary<string, string> Strings(params (string, string)[] pairs) =>
            pairs.ToDictionary(p => p.Item1, p => p.Item2);

        private static ProfileData WithProfile(string name, Dictionary<string, string> flags, params long[] places)
        {
            var data = new ProfileData();
            data.Profiles.Add(new SettingsProfile { Name = name, Flags = flags, PlaceIds = places.ToList() });
            return data;
        }

        // ---- names

        [Theory]
        [InlineData("Competitive", true)]
        [InlineData("  Quality  ", true)]
        [InlineData("Rendimiento (portátil)", true)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData(null, false)]
        [InlineData("a/b", false)]
        [InlineData("a\\b", false)]
        [InlineData("what?", false)]
        [InlineData("tab\tname", false)]
        public void Names_are_checked(string? name, bool expected) =>
            Assert.Equal(expected, ProfileLogic.IsValidName(name));

        [Fact]
        public void A_name_longer_than_the_limit_is_refused() =>
            Assert.False(ProfileLogic.IsValidName(new string('x', ProfileLogic.MaxNameLength + 1)));

        // ---- save

        [Fact]
        public void Saving_keeps_only_allowlisted_flags_as_strings()
        {
            var (data, result) = ProfileLogic.Save(new ProfileData(), "Mine", Flags(
                ("FIntDebugForceMSAASamples", 4),
                ("DFIntTextureQualityOverride", "2"),
                ("FFlagSomethingElse", "True")));

            Assert.Equal(ProfileResult.Ok, result);

            var profile = Assert.Single(data.Profiles);
            Assert.Equal(2, profile.Flags.Count);
            Assert.Equal("4", profile.Flags["FIntDebugForceMSAASamples"]);
            Assert.False(profile.Flags.ContainsKey("FFlagSomethingElse"));
        }

        [Fact]
        public void Saving_does_not_change_the_data_that_was_passed_in()
        {
            var original = new ProfileData();

            ProfileLogic.Save(original, "Mine", Flags(("FIntDebugForceMSAASamples", "2")));

            Assert.Empty(original.Profiles);
        }

        [Fact]
        public void Saving_an_existing_name_replaces_the_flags_and_keeps_the_games()
        {
            var data = WithProfile("Mine", Strings(("FIntDebugForceMSAASamples", "2")), 111);

            var (next, result) = ProfileLogic.Save(data, "mine", Flags(("DFIntTextureQualityOverride", "1")));

            Assert.Equal(ProfileResult.Ok, result);

            var profile = Assert.Single(next.Profiles);
            Assert.Equal(new[] { "DFIntTextureQualityOverride" }, profile.Flags.Keys);
            Assert.Equal(new[] { 111L }, profile.PlaceIds);
        }

        [Fact]
        public void An_invalid_name_is_refused()
        {
            var original = new ProfileData();
            var (data, result) = ProfileLogic.Save(original, "bad/name", Flags());

            Assert.Equal(ProfileResult.InvalidName, result);
            Assert.Same(original, data);
        }

        [Fact]
        public void The_number_of_profiles_is_limited()
        {
            var data = new ProfileData();

            for (int i = 0; i < ProfileLogic.MaxProfiles; i++)
                data = ProfileLogic.Save(data, $"P{i}", Flags()).Data;

            var (same, result) = ProfileLogic.Save(data, "One too many", Flags());

            Assert.Equal(ProfileResult.LimitReached, result);
            Assert.Equal(ProfileLogic.MaxProfiles, same.Profiles.Count);
        }

        // ---- delete

        [Fact]
        public void A_profile_can_be_deleted_by_name_ignoring_case()
        {
            var data = WithProfile("Mine", Strings());

            var (next, result) = ProfileLogic.Delete(data, "MINE");

            Assert.Equal(ProfileResult.Ok, result);
            Assert.Empty(next.Profiles);
            Assert.Single(data.Profiles);
        }

        [Fact]
        public void Deleting_a_missing_profile_reports_it() =>
            Assert.Equal(ProfileResult.NotFound, ProfileLogic.Delete(new ProfileData(), "nope").Result);

        // ---- games

        [Fact]
        public void A_game_belongs_to_one_profile_and_assigning_it_again_moves_it()
        {
            var data = WithProfile("A", Strings(), 100);
            data.Profiles.Add(new SettingsProfile { Name = "B" });

            var (next, result) = ProfileLogic.AssignGame(data, "B", 100);

            Assert.Equal(ProfileResult.Ok, result);
            Assert.Empty(next.Profiles[0].PlaceIds);
            Assert.Equal(new[] { 100L }, next.Profiles[1].PlaceIds);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void A_game_number_must_be_positive(long placeId) =>
            Assert.Equal(ProfileResult.InvalidGame, ProfileLogic.AssignGame(WithProfile("A", Strings()), "A", placeId).Result);

        [Fact]
        public void The_number_of_games_per_profile_is_limited()
        {
            var data = WithProfile("A", Strings());

            for (long i = 1; i <= ProfileLogic.MaxGamesPerProfile; i++)
                data = ProfileLogic.AssignGame(data, "A", i).Data;

            Assert.Equal(ProfileResult.TooManyGames, ProfileLogic.AssignGame(data, "A", 9999).Result);
        }

        [Fact]
        public void A_game_can_be_removed_from_a_profile()
        {
            var data = WithProfile("A", Strings(), 5, 6);

            var (next, result) = ProfileLogic.UnassignGame(data, "A", 5);

            Assert.Equal(ProfileResult.Ok, result);
            Assert.Equal(new[] { 6L }, next.Profiles[0].PlaceIds);
            Assert.Equal(ProfileResult.NotFound, ProfileLogic.UnassignGame(next, "A", 5).Result);
        }

        // ---- finding the place in a launch link

        [Theory]
        [InlineData("roblox://experiences/start?placeId=606849621", 606849621L)]
        [InlineData("roblox://experiences/start?placeId=606849621&gameInstanceId=abc", 606849621L)]
        [InlineData("roblox-player:1+launchmode:play+placelauncherurl:https%3A%2F%2Fwww.roblox.com%2FGame%2FPlaceLauncher.ashx%3Frequest%3DRequestGame%26browserTrackerId%3D1%26placeId%3D920587237%26isPlayTogetherGame%3Dfalse", 920587237L)]
        [InlineData("placelauncherurl:https%253A%252F%252Fx%253FplaceId%253D42", 42L)]
        [InlineData("PLACEID=7", 7L)]
        public void The_place_is_found_in_launch_links(string arguments, long expected) =>
            Assert.Equal(expected, ProfileLogic.ParsePlaceId(arguments));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("roblox-player:1+launchmode:play+gameinfo:abc")]
        [InlineData("placeId=0")]
        [InlineData("placeId=abc")]
        [InlineData("universeId=55")]
        [InlineData("placeId=99999999999999999999999")]
        public void No_place_is_reported_when_the_link_has_none(string? arguments) =>
            Assert.Null(ProfileLogic.ParsePlaceId(arguments));

        [Fact]
        public void A_malformed_escape_does_not_throw() =>
            Assert.Null(ProfileLogic.ParsePlaceId("%E0%A4%A"));

        // ---- switching

        [Fact]
        public void Nothing_happens_when_there_are_no_profiles_and_no_switch_is_active()
        {
            var data = new ProfileData();

            var plan = ProfileLogic.Plan(data, Strings(("FIntDebugForceMSAASamples", "2")), 123);

            Assert.False(plan.Change);
            Assert.Same(data, plan.Data);
        }

        [Fact]
        public void A_game_with_a_profile_switches_to_it_and_keeps_the_persons_own_flags_aside()
        {
            var own = Strings(("FIntDebugForceMSAASamples", "4"));
            var data = WithProfile("Fast", Strings(("FIntDebugForceMSAASamples", "1")), 555);

            var plan = ProfileLogic.Plan(data, own, 555);

            Assert.True(plan.Change);
            Assert.Equal("1", plan.Flags!["FIntDebugForceMSAASamples"]);
            Assert.Equal("Fast", plan.Data.AutoActive);
            Assert.Equal("4", plan.Data.BaseSnapshot!["FIntDebugForceMSAASamples"]);
            Assert.Null(data.AutoActive);
        }

        [Fact]
        public void Launching_the_same_game_twice_does_not_rewrite_anything()
        {
            var profileFlags = Strings(("FIntDebugForceMSAASamples", "1"));
            var data = WithProfile("Fast", profileFlags, 555);

            var first = ProfileLogic.Plan(data, Strings(("FIntDebugForceMSAASamples", "4")), 555);
            var second = ProfileLogic.Plan(first.Data, new Dictionary<string, string>(first.Flags!), 555);

            Assert.False(second.Change);
            Assert.Same(first.Data, second.Data);
        }

        [Fact]
        public void Switching_between_two_profiles_keeps_the_original_snapshot()
        {
            var data = WithProfile("A", Strings(("FIntDebugForceMSAASamples", "1")), 1);
            data.Profiles.Add(new SettingsProfile { Name = "B", Flags = Strings(("FIntDebugForceMSAASamples", "2")), PlaceIds = { 2 } });

            var own = Strings(("FIntDebugForceMSAASamples", "4"));
            var toA = ProfileLogic.Plan(data, own, 1);
            var toB = ProfileLogic.Plan(toA.Data, toA.Flags!, 2);

            Assert.True(toB.Change);
            Assert.Equal("B", toB.Data.AutoActive);
            Assert.Equal("4", toB.Data.BaseSnapshot!["FIntDebugForceMSAASamples"]);
        }

        [Fact]
        public void A_game_without_a_profile_puts_the_persons_own_flags_back()
        {
            var own = Strings(("FIntDebugForceMSAASamples", "4"));
            var data = WithProfile("Fast", Strings(("FIntDebugForceMSAASamples", "1")), 555);

            var onGame = ProfileLogic.Plan(data, own, 555);
            var onOther = ProfileLogic.Plan(onGame.Data, onGame.Flags!, 777);

            Assert.True(onOther.Change);
            Assert.Equal("4", onOther.Flags!["FIntDebugForceMSAASamples"]);
            Assert.Null(onOther.Data.AutoActive);
            Assert.Null(onOther.Data.BaseSnapshot);
        }

        [Fact]
        public void Opening_the_settings_puts_the_persons_own_flags_back()
        {
            var own = Strings(("DFIntTextureQualityOverride", "3"));
            var data = WithProfile("Fast", Strings(("DFIntTextureQualityOverride", "0")), 9);

            var onGame = ProfileLogic.Plan(data, own, 9);
            var restore = ProfileLogic.Plan(onGame.Data, onGame.Flags!, null);

            Assert.True(restore.Change);
            Assert.Equal("3", restore.Flags!["DFIntTextureQualityOverride"]);
        }

        [Fact]
        public void A_missing_snapshot_never_empties_the_flags_file()
        {
            var data = WithProfile("Fast", Strings(("FIntDebugForceMSAASamples", "1")), 9);
            data.AutoActive = "Fast";
            data.BaseSnapshot = null;

            var plan = ProfileLogic.Plan(data, Strings(("FIntDebugForceMSAASamples", "1")), null);

            Assert.False(plan.Change);
            Assert.Null(plan.Flags);
            Assert.Null(plan.Data.AutoActive);
        }

        [Fact]
        public void A_deleted_profile_is_left_behind_cleanly()
        {
            var own = Strings(("FIntDebugForceMSAASamples", "4"));
            var data = WithProfile("Fast", Strings(("FIntDebugForceMSAASamples", "1")), 9);

            var onGame = ProfileLogic.Plan(data, own, 9);
            var withoutProfile = ProfileLogic.Delete(onGame.Data, "Fast").Data;
            var restore = ProfileLogic.Plan(withoutProfile, onGame.Flags!, 9);

            Assert.True(restore.Change);
            Assert.Equal("4", restore.Flags!["FIntDebugForceMSAASamples"]);
            Assert.Null(restore.Data.AutoActive);
        }

        // ---- export and import

        [Fact]
        public void A_profile_survives_export_and_import()
        {
            var profile = new SettingsProfile
            {
                Name = "Mine",
                Flags = Strings(("FIntDebugForceMSAASamples", "2"), ("FFlagDebugSkyGray", "True")),
                PlaceIds = { 1, 2, 3 }
            };

            var result = ProfileLogic.Import(ProfileLogic.Export(profile));

            Assert.Null(result.Error);
            Assert.Empty(result.Skipped);
            Assert.Equal("Mine", result.Profile!.Name);
            Assert.Equal(profile.Flags, result.Profile.Flags);
            Assert.Empty(result.Profile.PlaceIds); // the games are not part of a shared profile
        }

        [Fact]
        public void Importing_leaves_out_flags_that_are_not_allowed_and_reports_them()
        {
            string json = @"{""format"":""prismstrap-profile"",""version"":1,""name"":""Shared"",""flags"":{
                ""FIntDebugForceMSAASamples"":""4"",
                ""DFIntTaskSchedulerTargetFps"":""9999"",
                ""FFlagDebugSkyGray"":true}}";

            var result = ProfileLogic.Import(json);

            Assert.Null(result.Error);
            Assert.Equal(new[] { "DFIntTaskSchedulerTargetFps" }, result.Skipped);
            Assert.Equal(2, result.Profile!.Flags.Count);
            Assert.Equal("True", result.Profile.Flags["FFlagDebugSkyGray"]);
        }

        [Theory]
        [InlineData(@"""abc""")]
        [InlineData(@"""4; rm -rf""")]
        [InlineData(@"""""")]
        [InlineData(@"""1e99""")]
        [InlineData(@"""12345678901234567890""")]
        public void Importing_refuses_values_that_are_not_plain_numbers_or_booleans(string value)
        {
            var result = ProfileLogic.Import(@"{""format"":""prismstrap-profile"",""flags"":{""FIntDebugForceMSAASamples"":" + value + "}}");

            Assert.Empty(result.Profile!.Flags);
            Assert.Equal(new[] { "FIntDebugForceMSAASamples" }, result.Skipped);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData(@"{""flags"":{}}")]
        [InlineData(@"{""format"":""something-else"",""flags"":{}}")]
        [InlineData(@"{""format"":""prismstrap-profile"",""flags"":[]}")]
        public void Importing_refuses_files_that_are_not_profiles(string json)
        {
            var result = ProfileLogic.Import(json);

            Assert.Null(result.Profile);
            Assert.NotNull(result.Error);
        }

        [Fact]
        public void Importing_refuses_a_file_that_is_too_large() =>
            Assert.Equal("too-large", ProfileLogic.Import(new string('x', ProfileLogic.MaxImportBytes + 1)).Error);

        [Fact]
        public void A_profile_without_a_usable_name_comes_back_without_one_so_the_caller_can_ask()
        {
            var result = ProfileLogic.Import(@"{""format"":""prismstrap-profile"",""name"":""a/b"",""flags"":{}}");

            Assert.Equal("", result.Profile!.Name);
        }

        [Fact]
        public void The_number_of_imported_flags_is_limited()
        {
            // only 18 flags exist on the allowlist, so the limit is checked with names that are not on it
            var parts = Enumerable.Range(0, ProfileLogic.MaxFlagsPerProfile + 10).Select(i => $@"""Flag{i}"":""1""");
            var result = ProfileLogic.Import(@"{""format"":""prismstrap-profile"",""flags"":{" + string.Join(",", parts) + "}}");

            Assert.Equal(ProfileLogic.MaxFlagsPerProfile + 10, result.Skipped.Count);
        }

        [Fact]
        public void Adding_an_imported_profile_goes_through_the_same_checks_as_saving()
        {
            var result = ProfileLogic.Add(new ProfileData(), new SettingsProfile { Name = "x/y" });

            Assert.Equal(ProfileResult.InvalidName, result.Result);
        }

        // ---- the file

        [Fact]
        public void The_data_round_trips_through_the_file()
        {
            string dir = Path.Combine(Path.GetTempPath(), "prism-profiles-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "Profiles.json");

            try
            {
                var data = WithProfile("Mine", Strings(("FIntDebugForceMSAASamples", "2")), 10, 20);
                data.AutoActive = "Mine";
                data.BaseSnapshot = Strings(("DFIntTextureQualityOverride", "1"));

                ProfileLogic.SaveFile(path, data);
                var loaded = ProfileLogic.LoadFile(path);

                Assert.False(File.Exists(path + ".tmp"));
                Assert.Equal("Mine", loaded.AutoActive);
                Assert.Equal(new[] { 10L, 20L }, loaded.Profiles[0].PlaceIds);
                Assert.Equal("1", loaded.BaseSnapshot!["DFIntTextureQualityOverride"]);
            }
            finally
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void A_missing_or_broken_file_gives_empty_data()
        {
            string dir = Path.Combine(Path.GetTempPath(), "prism-profiles-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            try
            {
                Assert.Empty(ProfileLogic.LoadFile(Path.Combine(dir, "missing.json")).Profiles);

                string broken = Path.Combine(dir, "broken.json");
                File.WriteAllText(broken, "{ not json");

                Assert.Empty(ProfileLogic.LoadFile(broken).Profiles);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void A_hand_edited_file_is_cleaned_when_it_is_read()
        {
            string dir = Path.Combine(Path.GetTempPath(), "prism-profiles-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);

            try
            {
                string path = Path.Combine(dir, "Profiles.json");
                File.WriteAllText(path, @"{""Profiles"":[
                    {""Name"":""Good"",""Flags"":{""FIntDebugForceMSAASamples"":""2"",""FFlagNotAllowed"":""True"",""DFIntTextureQualityOverride"":""rm""},""PlaceIds"":[5,-1,5]},
                    {""Name"":""good"",""Flags"":{}},
                    {""Name"":""bad/name"",""Flags"":{}}]}");

                var loaded = ProfileLogic.LoadFile(path);

                var profile = Assert.Single(loaded.Profiles);
                Assert.Equal(new[] { "FIntDebugForceMSAASamples" }, profile.Flags.Keys);
                Assert.Equal(new[] { 5L }, profile.PlaceIds);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
