using Microsoft.Win32;

namespace Prismstrap
{
    /// <summary>
    /// The part of the settings import that touches the computer: it finds the other launchers, reads their files (read-only)
    /// and applies a plan. What is taken, and from which numbers, is decided in <see cref="SettingsImporter"/>.
    /// </summary>
    internal static class SettingsImportService
    {
        public sealed record Candidate(ImportSource Source, string Directory);

        /// <summary>Each launcher that has a Settings.json, looked for where its uninstall entry says and in its usual folder.</summary>
        public static List<Candidate> FindInstalled()
        {
            var found = new List<Candidate>();

            foreach (var source in new[] { ImportSource.Fishstrap, ImportSource.Corestrap, ImportSource.Bloxstrap })
            {
                string name = SettingsImporter.FolderName(source);
                var directories = new List<string>();

                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{name}");

                    if (key?.GetValue("InstallLocation") is string location && !String.IsNullOrWhiteSpace(location))
                        directories.Add(location);
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
                {
                    App.Logger.WriteException("SettingsImportService::FindInstalled", ex);
                }

                directories.Add(Path.Combine(Paths.LocalAppData, name));

                string? directory = directories.FirstOrDefault(d => File.Exists(Path.Combine(d, SettingsImporter.SettingsFileName)));

                if (directory is not null)
                    found.Add(new Candidate(source, directory));
            }

            return found;
        }

        private static string ReadShared(string path)
        {
            // the other launcher may have the file open while it runs; reading must not get in its way
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        public static ImportPlan ReadPlan(Candidate candidate)
        {
            string settings = ReadShared(Path.Combine(candidate.Directory, SettingsImporter.SettingsFileName));

            string flagsPath = Path.Combine(candidate.Directory, SettingsImporter.FlagsRelativePath);
            string? flags = File.Exists(flagsPath) ? ReadShared(flagsPath) : null;

            return SettingsImporter.Plan(candidate.Source, settings, flags, code => Locale.SupportedLocales.ContainsKey(code));
        }

        /// <summary>Keeps a copy of today's files, applies the plan, and saves.</summary>
        public static void Apply(ImportPlan plan)
        {
            const string LOG_IDENT = "SettingsImportService::Apply";

            foreach (string file in new[] { App.Settings.FileLocation, App.FastFlags.FileLocation })
            {
                if (File.Exists(file))
                    File.Copy(file, file + ".before-import", true);
            }

            var settings = App.Settings.Prop;

            foreach (var (name, value) in plan.Booleans)
            {
                switch (name)
                {
                    case "CheckForUpdates": settings.CheckForUpdates = value; break;
                    case "ConfirmLaunches": settings.ConfirmLaunches = value; break;
                    case "WPFSoftwareRender": settings.WPFSoftwareRender = value; break;
                    case "EnableActivityTracking": settings.EnableActivityTracking = value; break;
                    case "UseDiscordRichPresence": settings.UseDiscordRichPresence = value; break;
                    case "HideRPCButtons": settings.HideRPCButtons = value; break;
                    case "ShowAccountOnRichPresence": settings.ShowAccountOnRichPresence = value; break;
                    case "ShowServerDetails": settings.ShowServerDetails = value; break;
                    default: App.Logger.WriteLine(LOG_IDENT, $"Ignoring unknown setting '{name}'"); break;
                }
            }

            if (plan.Theme is not null && Enum.TryParse(plan.Theme, out Theme theme))
                settings.Theme = theme;

            if (plan.BootstrapperStyle is not null && Enum.TryParse(plan.BootstrapperStyle, out BootstrapperStyle style))
                settings.BootstrapperStyle = style;

            if (plan.Locale is not null)
                settings.Locale = plan.Locale;

            foreach (var (name, value) in plan.Flags)
                App.FastFlags.SetValue(name, value);

            App.Settings.Save();
            App.FastFlags.Save();

            App.Logger.WriteLine(LOG_IDENT, $"Imported {plan.SettingCount} setting(s) and {plan.Flags.Count} FastFlag(s) from {plan.Source}");
        }
    }
}
