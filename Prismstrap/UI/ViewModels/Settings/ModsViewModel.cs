using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

using Microsoft.Win32;

using Windows.Win32;
using Windows.Win32.UI.Shell;
using Windows.Win32.Foundation;

using CommunityToolkit.Mvvm.Input;

using Prismstrap.Models.SettingTasks;
using Prismstrap.AppData;

namespace Prismstrap.UI.ViewModels.Settings
{
    public class ModsViewModel : NotifyPropertyChangedViewModel
    {
        private void OpenModsFolder() => Process.Start("explorer.exe", Paths.Modifications);

        private readonly Dictionary<string, byte[]> FontHeaders = new()
        {
            { "ttf", new byte[4] { 0x00, 0x01, 0x00, 0x00 } },
            { "otf", new byte[4] { 0x4F, 0x54, 0x54, 0x4F } },
            { "ttc", new byte[4] { 0x74, 0x74, 0x63, 0x66 } } 
        };

        private void ManageCustomFont()
        {
            if (!String.IsNullOrEmpty(TextFontTask.NewState))
            {
                TextFontTask.NewState = "";
            }
            else
            {
                var dialog = new OpenFileDialog
                {
                    Filter = $"{Strings.Menu_FontFiles}|*.ttf;*.otf;*.ttc"
                };

                if (dialog.ShowDialog() != true)
                    return;

                string type = dialog.FileName.Substring(dialog.FileName.Length-3, 3).ToLowerInvariant();

                if (!FontHeaders.ContainsKey(type) 
                    || !FontHeaders.Any(x => File.ReadAllBytes(dialog.FileName).Take(4).SequenceEqual(x.Value)))
                {
                    Frontend.ShowMessageBox(Strings.Menu_Mods_Misc_CustomFont_Invalid, MessageBoxImage.Error);
                    return;
                }

                TextFontTask.NewState = dialog.FileName;
            }

            OnPropertyChanged(nameof(ChooseCustomFontVisibility));
            OnPropertyChanged(nameof(DeleteCustomFontVisibility));
        }

        // ---------------------------------------------------------------- customization packs

        private string? _selectedPack;
        private readonly PackLimits _packLimits = new();

        public ObservableCollection<string> InstalledPacks { get; } = new();

        public string? SelectedPack
        {
            get => _selectedPack;
            set
            {
                _selectedPack = value;
                OnPropertyChanged(nameof(SelectedPack));
                OnPropertyChanged(nameof(HasSelectedPack));
            }
        }

        public bool HasSelectedPack => _selectedPack is not null;

        public Visibility NoPacksVisibility => InstalledPacks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public Visibility PacksVisibility => InstalledPacks.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        public ICommand ImportPackCommand => new AsyncRelayCommand(ImportPack);

        public ICommand RemovePackCommand => new RelayCommand(RemovePack);

        private void RefreshPacks()
        {
            string? keep = _selectedPack;

            InstalledPacks.Clear();

            foreach (var pack in ModPackManager.List(Paths.ModPacks))
                InstalledPacks.Add(pack.Name);

            SelectedPack = InstalledPacks.FirstOrDefault(x => x.Equals(keep, StringComparison.OrdinalIgnoreCase));

            OnPropertyChanged(nameof(NoPacksVisibility));
            OnPropertyChanged(nameof(PacksVisibility));
        }

        private static string CategoryName(ModAllowlist.Category category) => category switch
        {
            ModAllowlist.Category.Cursor => Strings.Menu_Mods_Packs_Category_Cursor,
            ModAllowlist.Category.Sound => Strings.Menu_Mods_Packs_Category_Sound,
            ModAllowlist.Category.Font => Strings.Menu_Mods_Packs_Category_Font,
            ModAllowlist.Category.FontFamily => Strings.Menu_Mods_Packs_Category_FontFamily,
            ModAllowlist.Category.Skybox => Strings.Menu_Mods_Packs_Category_Skybox,
            _ => category.ToString()
        };

        private static string PackError(string error, string name) => error switch
        {
            "not-a-zip" => Strings.Menu_Mods_Packs_Error_NotZip,
            "too-many-files" => String.Format(Strings.Menu_Mods_Packs_Error_TooManyFiles, new PackLimits().MaxEntries),
            "too-large" => String.Format(Strings.Menu_Mods_Packs_Error_TooLarge, new PackLimits().MaxTotalBytes / (1024 * 1024)),
            "nothing-allowed" => Strings.Menu_Mods_Packs_Error_NothingAllowed,
            "already-installed" => String.Format(Strings.Menu_Mods_Packs_Error_AlreadyInstalled, name),
            "too-many-packs" => String.Format(Strings.Menu_Mods_Packs_Error_TooManyPacks, new PackLimits().MaxPacks),
            "nothing-installed" => Strings.Menu_Mods_Packs_Error_NothingInstalled,
            _ => Strings.Menu_Mods_Packs_Error_InvalidName
        };

        private async Task ImportPack()
        {
            const string LOG_IDENT = "ModsViewModel::ImportPack";

            var dialog = new OpenFileDialog { Filter = $"{Strings.Menu_Mods_Packs_FileFilter}|*.zip" };

            if (dialog.ShowDialog() != true)
                return;

            string tempRoot = Path.Combine(Paths.Temp, "Packs");
            PreparedPack? pack = null;

            try
            {
                Directory.CreateDirectory(tempRoot);

                // unpacking and checking is disk work, so the window stays responsive
                pack = await Task.Run(() => ModPackManager.Prepare(dialog.FileName, tempRoot, _packLimits));

                string name = ModPackManager.SafeName(pack.Inspection.SuggestedName);

                if (name.Length == 0)
                    name = "Pack";

                if (pack.Inspection.Error is not null)
                {
                    Frontend.ShowMessageBox(PackError(pack.Inspection.Error, name), MessageBoxImage.Warning);
                    return;
                }

                if (pack.Inspection.AllowedCount == 0)
                {
                    Frontend.ShowMessageBox(Strings.Menu_Mods_Packs_Error_NothingAllowed, MessageBoxImage.Warning);
                    return;
                }

                string categories = String.Join(", ", pack.Inspection.ByCategory.Select(g => $"{g.Count()} {CategoryName(g.Key)}"));

                string ignored = "";

                if (pack.Inspection.RejectedCount > 0)
                {
                    string examples = String.Concat(pack.Inspection.Entries.Where(e => !e.Allowed).Take(5).Select(e => $"\n- {e.Path}"));
                    ignored = String.Format(Strings.Menu_Mods_Packs_ConfirmIgnored, pack.Inspection.RejectedCount, examples) + "\n";
                }

                var answer = Frontend.ShowMessageBox(
                    String.Format(Strings.Menu_Mods_Packs_Confirm, name, pack.Inspection.AllowedCount, categories, ignored),
                    MessageBoxImage.Question, MessageBoxButton.YesNo);

                if (answer != MessageBoxResult.Yes)
                    return;

                var result = ModPackManager.Install(pack, Paths.Modifications, Paths.ModPacks, name, _packLimits);

                if (result.Error is not null)
                {
                    Frontend.ShowMessageBox(PackError(result.Error, name), MessageBoxImage.Warning);
                    return;
                }

                string skipped = result.SkippedExisting.Count == 0 ? "" : String.Format(Strings.Menu_Mods_Packs_DoneSkipped, result.SkippedExisting.Count);

                Frontend.ShowMessageBox(String.Format(Strings.Menu_Mods_Packs_Done, name, result.Installed, skipped), MessageBoxImage.Information);

                SelectedPack = name;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Mods_Packs_Error_Read, ex.Message), MessageBoxImage.Warning);
            }
            finally
            {
                pack?.Dispose();
                RefreshPacks();
            }
        }

        private void RemovePack()
        {
            if (_selectedPack is null)
                return;

            var answer = Frontend.ShowMessageBox(String.Format(Strings.Menu_Mods_Packs_RemoveConfirm, _selectedPack), MessageBoxImage.Question, MessageBoxButton.YesNo);

            if (answer != MessageBoxResult.Yes)
                return;

            try
            {
                var (removed, kept) = ModPackManager.Remove(Paths.ModPacks, Paths.Modifications, _selectedPack);

                string keptText = kept == 0 ? "" : String.Format(Strings.Menu_Mods_Packs_RemovedKept, kept);

                Frontend.ShowMessageBox(String.Format(Strings.Menu_Mods_Packs_Removed, removed, keptText), MessageBoxImage.Information);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                App.Logger.WriteException("ModsViewModel::RemovePack", ex);
                Frontend.ShowMessageBox(String.Format(Strings.Menu_Mods_Packs_Error_Read, ex.Message), MessageBoxImage.Warning);
            }

            RefreshPacks();
        }

        public ModsViewModel()
        {
            RefreshPacks();
        }

        public ICommand OpenModsFolderCommand => new RelayCommand(OpenModsFolder);

        public Visibility ChooseCustomFontVisibility => !String.IsNullOrEmpty(TextFontTask.NewState) ? Visibility.Collapsed : Visibility.Visible;

        public Visibility DeleteCustomFontVisibility => !String.IsNullOrEmpty(TextFontTask.NewState) ? Visibility.Visible : Visibility.Collapsed;

        public ICommand ManageCustomFontCommand => new RelayCommand(ManageCustomFont);

        public ICommand OpenCompatSettingsCommand => new RelayCommand(OpenCompatSettings);

        public FontModPresetTask TextFontTask { get; } = new();

        private void OpenCompatSettings()
        {
            string path = new RobloxPlayerData().ExecutablePath;

            if (File.Exists(path))
                PInvoke.SHObjectProperties(HWND.Null, SHOP_TYPE.SHOP_FILEPATH, path, "Compatibility");
            else
                Frontend.ShowMessageBox(Strings.Common_RobloxNotInstalled, MessageBoxImage.Error);

        }
    }
}
