using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

using Prismstrap.Models;

namespace Prismstrap.UI.ViewModels.Settings
{
    public class ProfilesViewModel : NotifyPropertyChangedViewModel
    {
        private ProfileData _data = ProfileService.Load();

        private string? _selectedProfile;
        private long? _selectedGame;

        public ObservableCollection<string> ProfileNames { get; } = new();

        public ObservableCollection<long> Games { get; } = new();

        public string NewProfileName { get; set; } = "";

        public string NewGameText { get; set; } = "";

        public ICommand SaveCurrentCommand => new RelayCommand(SaveCurrent);
        public ICommand ApplyCommand => new RelayCommand(Apply);
        public ICommand DeleteCommand => new RelayCommand(Delete);
        public ICommand ExportCommand => new RelayCommand(Export);
        public ICommand ImportCommand => new RelayCommand(Import);
        public ICommand AddGameCommand => new RelayCommand(AddGame);
        public ICommand RemoveGameCommand => new RelayCommand(RemoveGame);

        public ProfilesViewModel()
        {
            Refresh();
        }

        public bool FlagManagerEnabled => App.Settings.Prop.UseFastFlagManager;

        public bool HasSelection => _selectedProfile is not null;

        public string? SelectedProfile
        {
            get => _selectedProfile;
            set
            {
                _selectedProfile = value;
                RefreshGames();

                OnPropertyChanged(nameof(SelectedProfile));
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(Summary));
            }
        }

        public long? SelectedGame
        {
            get => _selectedGame;
            set
            {
                _selectedGame = value;
                OnPropertyChanged(nameof(SelectedGame));
            }
        }

        public string Summary
        {
            get
            {
                var profile = ProfileLogic.Find(_data, _selectedProfile);

                return profile is null ? "" : String.Format(Strings.Menu_Profiles_Summary, profile.Flags.Count, profile.PlaceIds.Count);
            }
        }

        private void Refresh()
        {
            string? keep = _selectedProfile;

            ProfileNames.Clear();

            foreach (var profile in _data.Profiles)
                ProfileNames.Add(profile.Name);

            SelectedProfile = ProfileNames.FirstOrDefault(x => x.Equals(keep, StringComparison.OrdinalIgnoreCase));
        }

        private void RefreshGames()
        {
            Games.Clear();

            var profile = ProfileLogic.Find(_data, _selectedProfile);

            if (profile is not null)
            {
                foreach (long id in profile.PlaceIds)
                    Games.Add(id);
            }

            SelectedGame = null;
        }

        // saves what a change produced; a result other than Ok is explained to the person and nothing changes
        private bool Commit((ProfileData Data, ProfileResult Result) change)
        {
            if (change.Result != ProfileResult.Ok)
            {
                string message = change.Result switch
                {
                    ProfileResult.InvalidName => String.Format(Strings.Menu_Profiles_InvalidName, ProfileLogic.MaxNameLength),
                    ProfileResult.LimitReached => String.Format(Strings.Menu_Profiles_LimitReached, ProfileLogic.MaxProfiles),
                    ProfileResult.InvalidGame => Strings.Menu_Profiles_InvalidGame,
                    ProfileResult.TooManyGames => String.Format(Strings.Menu_Profiles_TooManyGames, ProfileLogic.MaxGamesPerProfile),
                    _ => Strings.Menu_Profiles_NotFound
                };

                Frontend.ShowMessageBox(message, MessageBoxImage.Warning);
                return false;
            }

            try
            {
                ProfileService.Save(change.Data);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("ProfilesViewModel::Commit", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_SaveFailed, ex.Message), MessageBoxImage.Warning);
                return false;
            }

            _data = change.Data;
            return true;
        }

        private void SaveCurrent()
        {
            string name = NewProfileName.Trim();

            if (ProfileLogic.Find(_data, name) is not null)
            {
                var answer = Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_Replace, name), MessageBoxImage.Question, MessageBoxButton.YesNo);

                if (answer != MessageBoxResult.Yes)
                    return;
            }

            if (!Commit(ProfileLogic.Save(_data, name, App.FastFlags.Prop)))
                return;

            _selectedProfile = name;
            Refresh();

            NewProfileName = "";
            OnPropertyChanged(nameof(NewProfileName));
        }

        private void Apply()
        {
            var profile = ProfileLogic.Find(_data, _selectedProfile);

            if (profile is null)
                return;

            App.FastFlags.ReplaceAll(profile.Flags);

            // the same as any other change in the settings: it is written when Save is pressed
            Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_Applied, profile.Name), MessageBoxImage.Information);
        }

        private void Delete()
        {
            if (_selectedProfile is null)
                return;

            var answer = Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_DeleteConfirm, _selectedProfile), MessageBoxImage.Question, MessageBoxButton.YesNo);

            if (answer != MessageBoxResult.Yes)
                return;

            if (Commit(ProfileLogic.Delete(_data, _selectedProfile)))
            {
                _selectedProfile = null;
                Refresh();
            }
        }

        private void AddGame()
        {
            if (_selectedProfile is null)
                return;

            // the number in a game's address: roblox.com/games/<number>/<name>
            if (!long.TryParse(NewGameText.Trim(), out long placeId))
            {
                Frontend.ShowMessageBox(Strings.Menu_Profiles_InvalidGame, MessageBoxImage.Warning);
                return;
            }

            if (!Commit(ProfileLogic.AssignGame(_data, _selectedProfile, placeId)))
                return;

            RefreshGames();
            OnPropertyChanged(nameof(Summary));

            NewGameText = "";
            OnPropertyChanged(nameof(NewGameText));
        }

        private void RemoveGame()
        {
            if (_selectedProfile is null || _selectedGame is not long game)
                return;

            if (!Commit(ProfileLogic.UnassignGame(_data, _selectedProfile, game)))
                return;

            RefreshGames();
            OnPropertyChanged(nameof(Summary));
        }

        private void Export()
        {
            var profile = ProfileLogic.Find(_data, _selectedProfile);

            if (profile is null)
                return;

            var dialog = new SaveFileDialog
            {
                Filter = $"{Strings.Menu_Profiles_FileFilter}|*.json",
                FileName = $"{profile.Name}.prismprofile.json"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                File.WriteAllText(dialog.FileName, ProfileLogic.Export(profile));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("ProfilesViewModel::Export", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_SaveFailed, ex.Message), MessageBoxImage.Warning);
            }
        }

        private void Import()
        {
            var dialog = new OpenFileDialog { Filter = $"{Strings.Menu_Profiles_FileFilter}|*.json" };

            if (dialog.ShowDialog() != true)
                return;

            ProfileImportResult result;

            try
            {
                var info = new FileInfo(dialog.FileName);

                // checked before reading, so a huge file is never loaded
                result = info.Length > ProfileLogic.MaxImportBytes
                    ? new ProfileImportResult { Error = "too-large" }
                    : ProfileLogic.Import(File.ReadAllText(dialog.FileName));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("ProfilesViewModel::Import", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_SaveFailed, ex.Message), MessageBoxImage.Warning);
                return;
            }

            if (result.Profile is null)
            {
                Frontend.ShowMessageBox(Strings.Menu_Profiles_ImportFailed, MessageBoxImage.Warning);
                return;
            }

            // a shared profile without a usable name takes the file's
            string name = result.Profile.Name;

            if (!ProfileLogic.IsValidName(name))
                name = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(dialog.FileName));

            if (!ProfileLogic.IsValidName(name))
                name = Strings.Menu_Profiles_ImportedName;

            name = name.Trim();

            if (ProfileLogic.Find(_data, name) is not null)
            {
                var answer = Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_Replace, name), MessageBoxImage.Question, MessageBoxButton.YesNo);

                if (answer != MessageBoxResult.Yes)
                    return;
            }

            result.Profile.Name = name;

            if (!Commit(ProfileLogic.Add(_data, result.Profile)))
                return;

            _selectedProfile = name;
            Refresh();

            string skipped = result.Skipped.Count == 0
                ? ""
                : String.Format(Strings.Menu_Profiles_ImportSkipped, result.Skipped.Count, String.Join(", ", result.Skipped.Take(8)));

            Frontend.ShowMessageBox(String.Format(Strings.Menu_Profiles_ImportDone, name, result.Profile.Flags.Count, skipped), MessageBoxImage.Information);
        }
    }
}
