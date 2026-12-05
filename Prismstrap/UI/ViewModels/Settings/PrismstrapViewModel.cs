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
