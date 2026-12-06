using System.Text.RegularExpressions;

namespace Prismstrap.Models
{
    /// <summary>A named set of FastFlags, optionally tied to the games it should be used for.</summary>
    public sealed class SettingsProfile
    {
        public string Name { get; set; } = "";

        /// <summary>Only flags that are on Roblox's allowlist are ever stored here.</summary>
        public Dictionary<string, string> Flags { get; set; } = new();

        /// <summary>Places (the number in a game's address) that switch to this profile when Roblox is started for them.</summary>
        public List<long> PlaceIds { get; set; } = new();
    }

    /// <summary>Everything saved in Profiles.json.</summary>
    public sealed class ProfileData
    {
        public List<SettingsProfile> Profiles { get; set; } = new();

        /// <summary>
        /// The profile whose flags an automatic per-game switch wrote into the FastFlags file, or null when the
        /// file holds the person's own flags.
        /// </summary>
        public string? AutoActive { get; set; }

        /// <summary>The person's own flags, kept while an automatic switch is in effect so they can be put back.</summary>
        public Dictionary<string, string>? BaseSnapshot { get; set; }
    }

    public enum ProfileResult
    {
        Ok,
        InvalidName,
        LimitReached,
        NotFound,
        InvalidGame,
        TooManyGames
    }

    public sealed class SwitchPlan
    {
        /// <summary>True when the FastFlags file must be rewritten with <see cref="Flags"/>.</summary>
        public bool Change { get; }

        public Dictionary<string, string>? Flags { get; }

        /// <summary>The same instance that was passed in when nothing about the saved data changed.</summary>
        public ProfileData Data { get; }

        public SwitchPlan(bool change, Dictionary<string, string>? flags, ProfileData data)
        {
            Change = change;
            Flags = flags;
            Data = data;
        }
    }

    public sealed class ProfileImportResult
    {
        public SettingsProfile? Profile { get; set; }

        /// <summary>Flags that were left out, because they are not on Roblox's allowlist or their value is not a plain number or boolean.</summary>
        public List<string> Skipped { get; } = new();

        public string? Error { get; set; }
    }

    /// <summary>
    /// The logic behind settings profiles. It has no dependency on the rest of the application so it can be unit tested on its own.
    ///
    /// A profile is only a set of allowlisted FastFlags, so switching profiles can never do more than the FastFlags page can.
    /// </summary>
    public static class ProfileLogic
    {
        public const int MaxProfiles = 20;
        public const int MaxNameLength = 40;
        public const int MaxGamesPerProfile = 50;
        public const int MaxFlagsPerProfile = 64;
        public const int MaxImportBytes = 64 * 1024;

        public const string ExportFormat = "prismstrap-profile";

        private static readonly char[] ForbiddenNameCharacters = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        private static readonly Regex PlaceIdRegex = new(@"placeid(?:=|:|%3d)(\d{1,19})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // numbers and booleans only: that is every value the allowlisted flags take
        private static readonly Regex FlagValueRegex = new(@"^(?:-?[0-9]{1,18}|[Tt]rue|[Ff]alse)$", RegexOptions.CultureInvariant);

        public static bool IsValidName(string? name)
        {
            if (name is null)
                return false;

            string trimmed = name.Trim();

            return trimmed.Length is > 0 and <= MaxNameLength
                && !trimmed.Any(char.IsControl)
                && trimmed.IndexOfAny(ForbiddenNameCharacters) < 0;
        }

        public static ProfileData Clone(ProfileData data) => new()
        {
            AutoActive = data.AutoActive,
            BaseSnapshot = data.BaseSnapshot is null ? null : new Dictionary<string, string>(data.BaseSnapshot),
            Profiles = data.Profiles.Select(p => new SettingsProfile
            {
                Name = p.Name,
                Flags = new Dictionary<string, string>(p.Flags),
                PlaceIds = new List<long>(p.PlaceIds)
            }).ToList()
        };

        public static SettingsProfile? Find(ProfileData data, string? name) =>
            name is null ? null : data.Profiles.FirstOrDefault(p => p.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Keeps the allowlisted flags, as strings.</summary>
        public static Dictionary<string, string> Snapshot(IEnumerable<KeyValuePair<string, object>> flags)
        {
            var (allowed, _) = FastFlagAllowlist.Filter(flags);

            return allowed.ToDictionary(pair => pair.Key, pair => pair.Value?.ToString() ?? "");
        }

        /// <summary>Saves the given flags under a name. An existing profile with that name is replaced, and keeps its games.</summary>
        public static (ProfileData Data, ProfileResult Result) Save(ProfileData data, string? name, IEnumerable<KeyValuePair<string, object>> flags)
        {
            if (!IsValidName(name))
                return (data, ProfileResult.InvalidName);

            var next = Clone(data);
            var existing = Find(next, name);
            var snapshot = Snapshot(flags);

            if (existing is not null)
            {
                existing.Flags = snapshot;
                return (next, ProfileResult.Ok);
            }

            if (next.Profiles.Count >= MaxProfiles)
                return (data, ProfileResult.LimitReached);

            next.Profiles.Add(new SettingsProfile { Name = name!.Trim(), Flags = snapshot });

            return (next, ProfileResult.Ok);
        }

        /// <summary>Adds a profile that was read from a file.</summary>
        public static (ProfileData Data, ProfileResult Result) Add(ProfileData data, SettingsProfile profile)
        {
            if (!IsValidName(profile.Name))
                return (data, ProfileResult.InvalidName);

            return Save(data, profile.Name, profile.Flags.ToDictionary(p => p.Key, p => (object)p.Value));
        }

        public static (ProfileData Data, ProfileResult Result) Delete(ProfileData data, string? name)
        {
            var next = Clone(data);
            var target = Find(next, name);

            if (target is null)
                return (data, ProfileResult.NotFound);

            next.Profiles.Remove(target);

            return (next, ProfileResult.Ok);
        }

        /// <summary>A game belongs to at most one profile: assigning it moves it.</summary>
        public static (ProfileData Data, ProfileResult Result) AssignGame(ProfileData data, string? name, long placeId)
        {
            if (placeId <= 0)
                return (data, ProfileResult.InvalidGame);

            var next = Clone(data);
            var target = Find(next, name);

            if (target is null)
                return (data, ProfileResult.NotFound);

            if (!target.PlaceIds.Contains(placeId) && target.PlaceIds.Count >= MaxGamesPerProfile)
                return (data, ProfileResult.TooManyGames);

            foreach (var profile in next.Profiles)
                profile.PlaceIds.Remove(placeId);

            target.PlaceIds.Add(placeId);

            return (next, ProfileResult.Ok);
        }

        public static (ProfileData Data, ProfileResult Result) UnassignGame(ProfileData data, string? name, long placeId)
        {
            var next = Clone(data);
            var target = Find(next, name);

            if (target is null || !target.PlaceIds.Contains(placeId))
                return (data, ProfileResult.NotFound);

            target.PlaceIds.Remove(placeId);

            return (next, ProfileResult.Ok);
        }

        /// <summary>
        /// Finds the place a Roblox launch link is for. The link can carry it as <c>placeId=123</c>, or inside an encoded
        /// address, once or twice over.
        /// </summary>
        public static long? ParsePlaceId(string? launchArguments)
        {
            if (String.IsNullOrWhiteSpace(launchArguments))
                return null;

            string text = launchArguments;

            for (int pass = 0; pass < 3; pass++)
            {
                var match = PlaceIdRegex.Match(text);

                if (match.Success && long.TryParse(match.Groups[1].Value, out long placeId) && placeId > 0)
                    return placeId;

                string decoded;

                try
                {
                    decoded = Uri.UnescapeDataString(text);
                }
                catch (UriFormatException)
                {
                    return null;
                }

                if (decoded == text)
                    return null;

                text = decoded;
            }

            return null;
        }

        /// <summary>
        /// Decides what the FastFlags file should hold when Roblox is started for the given place.
        ///
        /// A place that has a profile switches to it, after the person's own flags are put aside. Any other launch (and
        /// opening the settings) puts the person's own flags back. Nothing is rewritten when the file already holds the right flags.
        /// </summary>
        public static SwitchPlan Plan(ProfileData data, IReadOnlyDictionary<string, string> currentFlags, long? placeId)
        {
            var target = placeId is long id ? data.Profiles.FirstOrDefault(p => p.PlaceIds.Contains(id)) : null;

            if (target is null)
            {
                if (data.AutoActive is null)
                    return new SwitchPlan(false, null, data);

                var restored = Clone(data);
                var baseFlags = restored.BaseSnapshot;

                restored.AutoActive = null;
                restored.BaseSnapshot = null;

                // without a copy of the person's flags the file is left as it is, rather than emptied
                return baseFlags is null
                    ? new SwitchPlan(false, null, restored)
                    : new SwitchPlan(!SameFlags(currentFlags, baseFlags), new Dictionary<string, string>(baseFlags), restored);
            }

            bool alreadyHolds = data.AutoActive == target.Name && SameFlags(currentFlags, target.Flags);

            if (alreadyHolds)
                return new SwitchPlan(false, null, data);

            var next = Clone(data);

            if (next.AutoActive is null)
                next.BaseSnapshot = new Dictionary<string, string>(currentFlags);

            next.AutoActive = target.Name;

            return new SwitchPlan(!SameFlags(currentFlags, target.Flags), new Dictionary<string, string>(target.Flags), next);
        }

        public static bool SameFlags(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b)
        {
            if (a.Count != b.Count)
                return false;

            foreach (var pair in a)
            {
                if (!b.TryGetValue(pair.Key, out string? other) || other != pair.Value)
                    return false;
            }

            return true;
        }

        public static string Export(SettingsProfile profile)
        {
            var document = new Dictionary<string, object>
            {
                ["format"] = ExportFormat,
                ["version"] = 1,
                ["name"] = profile.Name,
                ["flags"] = new SortedDictionary<string, string>(profile.Flags, StringComparer.Ordinal)
            };

            return JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>
        /// Reads a profile somebody shared. Whatever is not on Roblox's allowlist, or does not look like a plain number or
        /// boolean, is left out and reported; nothing else in the file is used. The games are never imported.
        /// </summary>
        public static ProfileImportResult Import(string? json)
        {
            var result = new ProfileImportResult();

            if (String.IsNullOrWhiteSpace(json))
            {
                result.Error = "empty";
                return result;
            }

            if (json.Length > MaxImportBytes)
            {
                result.Error = "too-large";
                return result;
            }

            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;

                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("format", out var format)
                    || format.ValueKind != JsonValueKind.String
                    || format.GetString() != ExportFormat
                    || !root.TryGetProperty("flags", out var flags)
                    || flags.ValueKind != JsonValueKind.Object)
                {
                    result.Error = "format";
                    return result;
                }

                string name = root.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
                    ? nameElement.GetString() ?? ""
                    : "";

                var profile = new SettingsProfile { Name = IsValidName(name) ? name.Trim() : "" };
                int seen = 0;

                foreach (var property in flags.EnumerateObject())
                {
                    if (++seen > MaxFlagsPerProfile)
                    {
                        result.Skipped.Add(property.Name);
                        continue;
                    }

                    string? value = property.Value.ValueKind switch
                    {
                        JsonValueKind.String => property.Value.GetString(),
                        JsonValueKind.Number => property.Value.GetRawText(),
                        JsonValueKind.True => "True",
                        JsonValueKind.False => "False",
                        _ => null
                    };

                    if (!FastFlagAllowlist.IsAllowed(property.Name) || value is null || !FlagValueRegex.IsMatch(value))
                    {
                        result.Skipped.Add(property.Name);
                        continue;
                    }

                    profile.Flags[property.Name] = value;
                }

                result.Profile = profile;
            }
            catch (JsonException)
            {
                result.Error = "format";
            }

            return result;
        }

        public static ProfileData LoadFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return new ProfileData();

                var data = JsonSerializer.Deserialize<ProfileData>(File.ReadAllText(path)) ?? new ProfileData();

                return Sanitize(data);
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                return new ProfileData();
            }
        }

        public static void SaveFile(string path, ProfileData data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

            // written next to the target and moved into place, so a crash cannot leave half a file
            string temporary = path + ".tmp";

            File.WriteAllText(temporary, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
        }

        // the file can be edited by hand: keep only what the rest of the code can rely on
        private static ProfileData Sanitize(ProfileData data)
        {
            var clean = new ProfileData { AutoActive = data.AutoActive, BaseSnapshot = data.BaseSnapshot };
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var profile in data.Profiles ?? new List<SettingsProfile>())
            {
                if (clean.Profiles.Count >= MaxProfiles || !IsValidName(profile.Name) || !names.Add(profile.Name.Trim()))
                    continue;

                var flags = (profile.Flags ?? new Dictionary<string, string>())
                    .Where(p => FastFlagAllowlist.IsAllowed(p.Key) && p.Value is not null && FlagValueRegex.IsMatch(p.Value))
                    .ToDictionary(p => p.Key, p => p.Value);

                clean.Profiles.Add(new SettingsProfile
                {
                    Name = profile.Name.Trim(),
                    Flags = flags,
                    PlaceIds = (profile.PlaceIds ?? new List<long>()).Where(id => id > 0).Distinct().Take(MaxGamesPerProfile).ToList()
                });
            }

            if (clean.BaseSnapshot is not null)
            {
                clean.BaseSnapshot = clean.BaseSnapshot
                    .Where(p => FastFlagAllowlist.IsAllowed(p.Key) && p.Value is not null && FlagValueRegex.IsMatch(p.Value))
                    .ToDictionary(p => p.Key, p => p.Value);
            }

            return clean;
        }
    }
}
