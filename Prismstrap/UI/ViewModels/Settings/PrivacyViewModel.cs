using System.Windows;

using Prismstrap.Models;

namespace Prismstrap.UI.ViewModels.Settings
{
    /// <summary>One entry of the network list. The switch, when there is one, is the same setting as on the other pages.</summary>
    public class NetworkItem
    {
        private readonly Func<bool>? _get;
        private readonly Action<bool>? _set;

        public string Title { get; }
        public string Purpose { get; }
        public string Hosts { get; }
        public string Note { get; }

        public bool HasSwitch => _get is not null && _set is not null;

        public Visibility SwitchVisibility => HasSwitch ? Visibility.Visible : Visibility.Collapsed;

        public Visibility NoteVisibility => String.IsNullOrEmpty(Note) ? Visibility.Collapsed : Visibility.Visible;

        public bool Enabled
        {
            get => _get?.Invoke() ?? true;
            set => _set?.Invoke(value);
        }

        public NetworkItem(string title, string purpose, string hosts, string note, Func<bool>? get, Action<bool>? set)
        {
            Title = title;
            Purpose = purpose;
            Hosts = hosts;
            Note = note;
            _get = get;
            _set = set;
        }
    }

    public class PrivacyViewModel : NotifyPropertyChangedViewModel
    {
        public IReadOnlyList<NetworkItem> Items { get; } = NetworkInventory.Endpoints.Select(Build).ToList();

        private static NetworkItem Build(NetworkEndpoint endpoint)
        {
            var settings = App.Settings.Prop;

            (string title, string purpose) = endpoint.Id switch
            {
                "RobloxDownloads" => (Strings.Menu_Privacy_Endpoint_RobloxDownloads_Title, Strings.Menu_Privacy_Endpoint_RobloxDownloads_Purpose),
                "RobloxVersion" => (Strings.Menu_Privacy_Endpoint_RobloxVersion_Title, Strings.Menu_Privacy_Endpoint_RobloxVersion_Purpose),
                "RobloxGameInfo" => (Strings.Menu_Privacy_Endpoint_RobloxGameInfo_Title, Strings.Menu_Privacy_Endpoint_RobloxGameInfo_Purpose),
                "Updates" => (Strings.Menu_Privacy_Endpoint_Updates_Title, Strings.Menu_Privacy_Endpoint_Updates_Purpose),
                "ServerLocation" => (Strings.Menu_Privacy_Endpoint_ServerLocation_Title, Strings.Menu_Privacy_Endpoint_ServerLocation_Purpose),
                "Newsfeed" => (Strings.Menu_Privacy_Endpoint_Newsfeed_Title, Strings.Menu_Privacy_Endpoint_Newsfeed_Purpose),
                "Discord" => (Strings.Menu_Privacy_Endpoint_Discord_Title, Strings.Menu_Privacy_Endpoint_Discord_Purpose),
                _ => (endpoint.Id, "")
            };

            Func<bool>? get = null;
            Action<bool>? set = null;

            switch (endpoint.Setting)
            {
                case "EnableActivityTracking":
                    get = () => settings.EnableActivityTracking;
                    set = value => settings.EnableActivityTracking = value;
                    break;
                case "CheckForUpdates":
                    get = () => settings.CheckForUpdates;
                    set = value => settings.CheckForUpdates = value;
                    break;
                case "ShowServerDetails":
                    get = () => settings.ShowServerDetails;
                    set = value => settings.ShowServerDetails = value;
                    break;
                case "ShowNewsfeed":
                    get = () => settings.ShowNewsfeed;
                    set = value => settings.ShowNewsfeed = value;
                    break;
                case "UseDiscordRichPresence":
                    get = () => settings.UseDiscordRichPresence;
                    set = value => settings.UseDiscordRichPresence = value;
                    break;
            }

            string note = endpoint.Required ? Strings.Menu_Privacy_Required : endpoint.Hosts.Count == 0 ? Strings.Menu_Privacy_LocalOnly : "";

            return new NetworkItem(title, purpose, String.Join(", ", endpoint.Hosts), note, get, set);
        }
    }
}
