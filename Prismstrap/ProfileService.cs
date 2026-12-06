using Prismstrap.Models;

namespace Prismstrap
{
    /// <summary>
    /// Connects settings profiles (Models/SettingsProfiles.cs) to the application: where they are saved, and the two moments
    /// the FastFlags file may change by itself, which are starting Roblox for a game that has a profile, and opening the settings.
    /// </summary>
    public static class ProfileService
    {
        public static string FilePath => Path.Combine(Paths.Base, "Profiles.json");

        public static ProfileData Load() => ProfileLogic.LoadFile(FilePath);

        public static void Save(ProfileData data) => ProfileLogic.SaveFile(FilePath, data);

        /// <summary>
        /// Called before the FastFlags file is copied into the Roblox folder. If the game being launched has a profile, its flags
        /// replace the file's for this launch; otherwise the person's own flags are put back. It never stops a launch.
        /// </summary>
        public static void ApplyForLaunch()
        {
            const string LOG_IDENT = "ProfileService::ApplyForLaunch";

            long? placeId = ProfileLogic.ParsePlaceId(App.LaunchSettings.RobloxLaunchArgs);

            Switch(placeId, LOG_IDENT);
        }

        /// <summary>Called when the settings open, so that what the person edits is their own flags and not a game's.</summary>
        public static void RestoreOwnFlags() => Switch(null, "ProfileService::RestoreOwnFlags");

        private static void Switch(long? placeId, string logIdent)
        {
            if (!App.Settings.Prop.UseFastFlagManager)
                return;

            try
            {
                var data = Load();

                if (data.Profiles.Count == 0 && data.AutoActive is null)
                    return;

                var current = ProfileLogic.Snapshot(App.FastFlags.Prop);
                var plan = ProfileLogic.Plan(data, current, placeId);

                if (plan.Change && plan.Flags is not null)
                {
                    App.Logger.WriteLine(logIdent, placeId is null
                        ? "Putting the person's own FastFlags back"
                        : $"Using the profile '{plan.Data.AutoActive}' for place {placeId}");

                    App.FastFlags.ReplaceAll(plan.Flags);
                    App.FastFlags.Save();
                }

                if (!ReferenceEquals(plan.Data, data))
                    Save(plan.Data);
            }
            catch (Exception ex)
            {
                // profiles are a convenience: whatever goes wrong here, Roblox still starts with the flags that are on disk
                App.Logger.WriteLine(logIdent, "Could not switch profiles");
                App.Logger.WriteException(logIdent, ex);
            }
        }
    }
}
