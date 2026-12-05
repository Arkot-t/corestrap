using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;

namespace Prismstrap.UI.ViewModels.Settings
{
    public class PrismstrapViewModel : NotifyPropertyChangedViewModel
    {
        public bool UpdateCheckingEnabled
        {
            get => App.Settings.Prop.CheckForUpdates;
            set => App.Settings.Prop.CheckForUpdates = value;
        }

        public bool NewsfeedEnabled
        {
            get => App.Settings.Prop.ShowNewsfeed;
            set => App.Settings.Prop.ShowNewsfeed = value;
        }

        public ICommand ImportSettingsCommand => new RelayCommand(ImportSettings);

        private void ImportSettings()
        {
            const string LOG_IDENT = "PrismstrapViewModel::ImportSettings";

            var candidates = SettingsImportService.FindInstalled();

            if (candidates.Count == 0)
            {
                Frontend.ShowMessageBox(Strings.Menu_Prismstrap_Import_Nothing, MessageBoxImage.Information);
                return;
            }

            // each launcher found is offered in turn; the first one the person accepts is imported
            foreach (var candidate in candidates)
            {
                string name = candidate.Source.ToString();
                ImportPlan plan;

                try
                {
                    plan = SettingsImportService.ReadPlan(candidate);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Could not read the configuration of {name}");
                    App.Logger.WriteException(LOG_IDENT, ex);

                    Frontend.ShowMessageBox(String.Format(Strings.Menu_Prismstrap_Import_Unreadable, name, ex.Message), MessageBoxImage.Warning);
                    continue;
                }

                if (plan.IsEmpty)
                {
                    Frontend.ShowMessageBox(String.Format(Strings.Menu_Prismstrap_Import_NothingToImport, name), MessageBoxImage.Information);
                    continue;
                }

                // names only: the reasons are written for the log, not for the person
                var leftOut = plan.SkippedSettings.Select(x => x.Split(':')[0]).Concat(plan.SkippedFlags).ToList();
                string skipped = "";

                if (leftOut.Count > 0)
                {
                    string shown = String.Join(", ", leftOut.Take(10));

                    if (leftOut.Count > 10)
                        shown += ", ...";

                    skipped = String.Format(Strings.Menu_Prismstrap_Import_Skipped, leftOut.Count, shown);
                }

                var answer = Frontend.ShowMessageBox(
                    String.Format(Strings.Menu_Prismstrap_Import_Confirm, name, candidate.Directory, plan.SettingCount, plan.Flags.Count, skipped),
                    MessageBoxImage.Question,
                    MessageBoxButton.YesNo
                );

                if (answer != MessageBoxResult.Yes)
                    continue;

                try
                {
                    SettingsImportService.Apply(plan);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "The import failed");
                    App.Logger.WriteException(LOG_IDENT, ex);

                    Frontend.ShowMessageBox(String.Format(Strings.Menu_Prismstrap_Import_Failed, ex.Message), MessageBoxImage.Warning);
                    return;
                }

                Frontend.ShowMessageBox(String.Format(Strings.Menu_Prismstrap_Import_Done, plan.SettingCount, plan.Flags.Count, name), MessageBoxImage.Information);
                return;
            }
        }

        private AsyncRelayCommand? _checkForUpdatesCommand;

        public ICommand CheckForUpdatesCommand => _checkForUpdatesCommand ??= new AsyncRelayCommand(CheckForUpdatesAsync);

        public string UpdateDescription => String.Format(Strings.Menu_Prismstrap_Update_Description, App.Version);

        private async Task CheckForUpdatesAsync()
        {
            const string LOG_IDENT = "PrismstrapViewModel::CheckForUpdates";

            var release = await App.GetLatestRelease();

            if (release is null)
            {
                Frontend.ShowMessageBox(Strings.Menu_Prismstrap_Update_Failed, MessageBoxImage.Warning);
                return;
            }

            var latest = UpdateChecker.ParseVersion(release.TagName);
            var current = UpdateChecker.ParseVersion(App.Version);

            if (latest is null || current is null || latest <= current)
            {
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Prismstrap_Update_UpToDate, App.Version), MessageBoxImage.Information);
                return;
            }

            // the running program cannot be replaced while Roblox's watcher or another window uses it
            if (Process.GetProcessesByName(App.ProjectName).Length > 1)
            {
                Frontend.ShowMessageBox(Strings.Menu_Prismstrap_Update_CloseOthers, MessageBoxImage.Warning);
                return;
            }

            // the program ends right after the update starts, which would lose edits that were not saved yet
            if (App.FastFlags.Changed || App.PendingSettingTasks.Any())
            {
                Frontend.ShowMessageBox(Strings.Menu_Prismstrap_Update_SaveFirst, MessageBoxImage.Information);
                return;
            }

            var answer = Frontend.ShowMessageBox(
                String.Format(
                    Strings.Menu_Prismstrap_Update_Available,
                    release.TagName.TrimStart('v'),
                    App.Version,
                    release.Prerelease ? Strings.Menu_Prismstrap_Update_PrereleaseNote : ""
                ),
                MessageBoxImage.Question,
                MessageBoxButton.YesNo
            );

            if (answer != MessageBoxResult.Yes)
                return;

            try
            {
                string program = await SelfUpdater.DownloadVerifiedAsync(release);

                App.Settings.Save();

                // the new copy replaces the installed one once this process has ended, then opens the settings again
                SelfUpdater.StartUpgrade(program, new[] { "-menu" });
                App.Terminate();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "The update could not be installed");
                App.Logger.WriteException(LOG_IDENT, ex);

                var open = Frontend.ShowMessageBox(
                    String.Format(Strings.Menu_Prismstrap_Update_InstallFailed, ex.Message),
                    MessageBoxImage.Warning,
                    MessageBoxButton.YesNo
                );

                if (open == MessageBoxResult.Yes)
                    Utilities.ShellExecute(StaticContent.DownloadURL);
            }
        }

        private AsyncRelayCommand? _cleanCacheCommand;

        public ICommand CleanCacheCommand => _cleanCacheCommand ??= new AsyncRelayCommand(CleanCacheAsync);

        // only folders Prismstrap created itself: its download cache, its logs and its temporary files.
        // Roblox's own folders, the installed versions, settings and mods are never listed here.
        private static IEnumerable<string> CleanTargets() => new[] { Paths.Downloads, Paths.Logs, Paths.Temp };

        private static CleanReport Sum(Func<string, Func<string, bool>?, CleanReport> action)
        {
            // the log being written right now stays
            bool KeepCurrentLog(string path) => String.Equals(path, App.Logger.FileLocation, StringComparison.OrdinalIgnoreCase);

            var total = default(CleanReport);

            foreach (string directory in CleanTargets())
                total += action(directory, KeepCurrentLog);

            return total;
        }

        private async Task CleanCacheAsync()
        {
            const string LOG_IDENT = "PrismstrapViewModel::CleanCache";

            var found = await Task.Run(() => Sum(CacheCleaner.Measure));

            if (found.Files == 0)
            {
                Frontend.ShowMessageBox(Strings.Menu_Prismstrap_CleanCache_Nothing, MessageBoxImage.Information);
                return;
            }

            var answer = Frontend.ShowMessageBox(
                String.Format(Strings.Menu_Prismstrap_CleanCache_Confirm, found.Files, CacheCleaner.FormatSize(found.Bytes)),
                MessageBoxImage.Question,
                MessageBoxButton.YesNo
            );

            if (answer != MessageBoxResult.Yes)
                return;

            var done = await Task.Run(() => Sum(CacheCleaner.Clean));

            App.Logger.WriteLine(LOG_IDENT, $"Removed {done.Files} file(s), {done.Bytes} byte(s); {done.Failed} could not be removed");

            string freed = CacheCleaner.FormatSize(done.Bytes);

            Frontend.ShowMessageBox(
                done.Failed == 0
                    ? String.Format(Strings.Menu_Prismstrap_CleanCache_Done, freed)
                    : String.Format(Strings.Menu_Prismstrap_CleanCache_DoneWithFailures, freed, done.Failed),
                MessageBoxImage.Information
            );
        }

        public bool ShouldExportConfig { get; set; } = true;

        public bool ShouldExportLogs { get; set; } = true;

        public ICommand ExportDataCommand => new RelayCommand(ExportData);

        private void ExportData()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");

            var dialog = new SaveFileDialog 
            { 
                FileName = $"prismstrap-export-{timestamp}.zip",
                Filter = $"{Strings.FileTypes_ZipArchive}|*.zip" 
            };

            if (dialog.ShowDialog() != true)
                return;

            using var memStream = new MemoryStream();
            using var zipStream = new ZipOutputStream(memStream);

            if (ShouldExportConfig)
            {
                var files = new List<string>()
                {
                    App.Settings.FileLocation,
                    App.State.FileLocation,
                    App.FastFlags.FileLocation
                };

                AddFilesToZipStream(zipStream, files, "Config/");
            }

            if (ShouldExportLogs && Directory.Exists(Paths.Logs))
            {
                var files = Directory.GetFiles(Paths.Logs)
                    .Where(x => !x.Equals(App.Logger.FileLocation, StringComparison.OrdinalIgnoreCase));

                AddFilesToZipStream(zipStream, files, "Logs/");
            }

            zipStream.CloseEntry();
            zipStream.Finish();
            memStream.Position = 0;

            using var outputStream = File.OpenWrite(dialog.FileName);
            memStream.CopyTo(outputStream);

            Process.Start("explorer.exe", $"/select,\"{dialog.FileName}\"");
        }

        private void AddFilesToZipStream(ZipOutputStream zipStream, IEnumerable<string> files, string directory)
        {
            const string LOG_IDENT = "PrismstrapViewModel::AddFilesToZipStream";

            foreach (string file in files)
            {
                if (!File.Exists(file))
                    continue;

                try
                {
                    using FileStream fileStream = File.OpenRead(file);

                    var entry = new ZipEntry(directory + Path.GetFileName(file));
                    entry.DateTime = DateTime.Now;

                    zipStream.PutNextEntry(entry);

                    fileStream.CopyTo(zipStream);
                }
                catch (IOException ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to open '{file}'");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }
        }
    }
}
