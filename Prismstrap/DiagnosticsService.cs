using Microsoft.Win32;

using Prismstrap.Models;

namespace Prismstrap
{
    /// <summary>
    /// Collects what the diagnosis page and its report need (Models/Diagnostics.cs does the judging). It only reads: the registry
    /// values Windows keeps about itself, free disk space, and this application's own files. It never touches another process.
    /// </summary>
    public static class DiagnosticsService
    {
        // the Evergreen WebView2 runtime's product code in the Edge updater's registry hive
        private const string WebView2Key = @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";

        private const string DisplayAdaptersClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        private const string ConnectionTestUrl = "https://clientsettingscdn.roblox.com/v2/client-version/WindowsPlayer";

        public static SanitizeContext Person => new()
        {
            UserName = Environment.UserName,
            UserProfilePath = Paths.UserProfile,
            MachineName = Environment.MachineName
        };

        public static async Task<DiagnosticSnapshot> CollectAsync(bool testConnection)
        {
            var snapshot = new DiagnosticSnapshot
            {
                AppVersion = App.Version,
                CommitHash = App.BuildMetadata.CommitHash,
                RuntimeDescription = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                Is64BitOs = Environment.Is64BitOperatingSystem,
                OsBuild = Environment.OSVersion.Version.Build,
                RobloxInstalled = App.IsPlayerInstalled,
                RobloxVersion = App.IsPlayerInstalled ? App.PlayerState.Prop.VersionGuid : null
            };

            ReadWindows(snapshot);
            snapshot.WebView2Version = ReadWebView2();
            snapshot.GraphicsAdapters = ReadAdapters();
            ReadDisk(snapshot);

            if (testConnection)
                await TestConnectionAsync(snapshot);

            return snapshot;
        }

        private static void ReadWindows(DiagnosticSnapshot snapshot)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");

                string name = key?.GetValue("ProductName") as string ?? "Windows";
                string installation = key?.GetValue("InstallationType") as string ?? "";
                string display = key?.GetValue("DisplayVersion") as string ?? "";

                // the registry keeps saying "Windows 10" on Windows 11
                if (snapshot.OsBuild >= 22000 && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                    name = "Windows 11" + name["Windows 10".Length..];

                snapshot.OsDescription = String.IsNullOrEmpty(display) ? name : $"{name} {display}";
                snapshot.IsServerEdition = installation.StartsWith("Server", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Server", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                snapshot.OsDescription = "Windows";
            }
        }

        private static string? ReadWebView2()
        {
            foreach (var (hive, path) in new[]
            {
                (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"),
                (Registry.LocalMachine, WebView2Key),
                (Registry.CurrentUser, WebView2Key)
            })
            {
                try
                {
                    using var key = hive.OpenSubKey(path);

                    if (key?.GetValue("pv") is string version && !String.IsNullOrWhiteSpace(version) && version != "0.0.0.0")
                        return version;
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    // try the next place
                }
            }

            return null;
        }

        private static string? ReadAdapters()
        {
            var names = new List<string>();

            try
            {
                using var root = Registry.LocalMachine.OpenSubKey(DisplayAdaptersClass);

                if (root is null)
                    return null;

                foreach (string subKeyName in root.GetSubKeyNames())
                {
                    // the adapters are the numbered subkeys (0000, 0001, ...); the others hold class properties
                    if (subKeyName.Length != 4 || !subKeyName.All(Char.IsDigit))
                        continue;

                    using var adapter = root.OpenSubKey(subKeyName);

                    if (adapter?.GetValue("DriverDesc") is string description && !String.IsNullOrWhiteSpace(description) && !names.Contains(description))
                        names.Add(description);
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                return null;
            }

            return names.Count == 0 ? null : String.Join(", ", names);
        }

        private static void ReadDisk(DiagnosticSnapshot snapshot)
        {
            try
            {
                string? root = Path.GetPathRoot(Paths.Initialized ? Paths.Base : Paths.LocalAppData);

                if (String.IsNullOrEmpty(root))
                    return;

                var drive = new DriveInfo(root);

                snapshot.InstallDrive = drive.Name.TrimEnd('\\');
                snapshot.FreeBytes = drive.AvailableFreeSpace;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // left unknown
            }
        }

        private static async Task TestConnectionAsync(DiagnosticSnapshot snapshot)
        {
            const string LOG_IDENT = "DiagnosticsService::TestConnection";

            try
            {
                using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                using var response = await App.HttpClient.GetAsync(ConnectionTestUrl, HttpCompletionOption.ResponseHeadersRead, cancel.Token);

                response.EnsureSuccessStatusCode();
                snapshot.RobloxReachable = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                App.Logger.WriteLine(LOG_IDENT, "Could not reach Roblox's servers");
                App.Logger.WriteException(LOG_IDENT, ex);

                snapshot.RobloxReachable = false;
                snapshot.ConnectionError = ex is TaskCanceledException or OperationCanceledException ? "timed out" : ex.Message;
            }
        }

        /// <summary>The settings that matter when somebody is helping: none of them is personal.</summary>
        public static string SettingsSummary()
        {
            var settings = App.Settings.Prop;
            int flags = App.FastFlags.Prop.Count;

            return String.Join(Environment.NewLine, new[]
            {
                $"Locale: {settings.Locale}",
                $"Theme: {settings.Theme}, loading theme: {settings.LoadingTheme}, loading style: {settings.BootstrapperStyle}",
                $"FastFlag manager: {settings.UseFastFlagManager} ({flags} flag(s))",
                $"Activity tracking: {settings.EnableActivityTracking}, Discord presence: {settings.UseDiscordRichPresence}, server location: {settings.ShowServerDetails}",
                $"Update checks: {settings.CheckForUpdates}, software rendering: {settings.WPFSoftwareRender}"
            });
        }

        /// <summary>The end of the current log. Callers sanitize it before it leaves the computer.</summary>
        public static string ReadLogTail(int maxLines)
        {
            string? path = App.Logger.FileLocation;

            if (String.IsNullOrEmpty(path) || !File.Exists(path))
                return "";

            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);

                return DiagnosticChecks.Tail(reader.ReadToEnd(), maxLines);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return "";
            }
        }
    }
}
