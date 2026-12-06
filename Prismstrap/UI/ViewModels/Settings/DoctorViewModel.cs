using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

using CommunityToolkit.Mvvm.Input;

using Prismstrap.Models;

namespace Prismstrap.UI.ViewModels.Settings
{
    /// <summary>One row of the diagnosis page.</summary>
    public class DoctorCheckItem
    {
        public string Title { get; init; } = "";
        public string Detail { get; init; } = "";
        public string Hint { get; init; } = "";
        public string StatusText { get; init; } = "";

        // a symbol and a word as well as a colour, so the status never depends on colour alone
        public string Glyph { get; init; } = "";
        public Brush StatusBrush { get; init; } = Brushes.Gray;

        public Visibility HintVisibility => String.IsNullOrEmpty(Hint) ? Visibility.Collapsed : Visibility.Visible;
    }

    public class DoctorViewModel : NotifyPropertyChangedViewModel
    {
        private static readonly Brush OkBrush = Frozen(0x2E, 0x9E, 0x5B);
        private static readonly Brush InfoBrush = Frozen(0x80, 0x86, 0x90);
        private static readonly Brush WarningBrush = Frozen(0xD9, 0x8E, 0x04);
        private static readonly Brush ProblemBrush = Frozen(0xD1, 0x34, 0x38);

        private IReadOnlyList<CheckResult> _results = Array.Empty<CheckResult>();
        private DiagnosticSnapshot? _snapshot;
        private bool _busy;
        private string _summary = "";

        public ObservableCollection<DoctorCheckItem> Checks { get; } = new();

        public string Summary
        {
            get => _summary;
            private set
            {
                _summary = value;
                OnPropertyChanged(nameof(Summary));
            }
        }

        public bool IsBusy
        {
            get => _busy;
            private set
            {
                _busy = value;
                OnPropertyChanged(nameof(IsBusy));
            }
        }

        private AsyncRelayCommand? _runCommand;

        public ICommand RunCommand => _runCommand ??= new AsyncRelayCommand(() => RunAsync(testConnection: true));
        public ICommand CopyReportCommand => new RelayCommand(CopyReport);
        public ICommand RepairCommand => new RelayCommand(Repair);
        public ICommand OpenLogsCommand => new RelayCommand(OpenLogs);

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public async Task RunAsync(bool testConnection)
        {
            if (IsBusy)
                return;

            IsBusy = true;

            try
            {
                _snapshot = await DiagnosticsService.CollectAsync(testConnection);
                _results = DiagnosticChecks.Evaluate(_snapshot);

                Checks.Clear();

                foreach (var result in _results)
                    Checks.Add(ToItem(result));

                Summary = DiagnosticChecks.Worst(_results) switch
                {
                    CheckStatus.Problem => Strings.Menu_Doctor_Summary_Problem,
                    CheckStatus.Warning => Strings.Menu_Doctor_Summary_Warning,
                    _ => Strings.Menu_Doctor_Summary_Ok
                };
            }
            finally
            {
                IsBusy = false;
            }
        }

        private static DoctorCheckItem ToItem(CheckResult result)
        {
            (string text, string glyph, Brush brush) = result.Status switch
            {
                CheckStatus.Ok => (Strings.Menu_Doctor_Status_Ok, "✔", OkBrush),
                CheckStatus.Warning => (Strings.Menu_Doctor_Status_Warning, "⚠", WarningBrush),
                CheckStatus.Problem => (Strings.Menu_Doctor_Status_Problem, "✖", ProblemBrush),
                _ => (Strings.Menu_Doctor_Status_Info, "ℹ", InfoBrush)
            };

            return new DoctorCheckItem
            {
                Title = Title(result.Id),
                Detail = result.Detail,
                Hint = Hint(result.Id, result.Status) ?? "",
                StatusText = text,
                Glyph = glyph,
                StatusBrush = brush
            };
        }

        private static string Title(string id) => id switch
        {
            "Os" => Strings.Menu_Doctor_Check_Os_Title,
            "Architecture" => Strings.Menu_Doctor_Check_Architecture_Title,
            "Runtime" => Strings.Menu_Doctor_Check_Runtime_Title,
            "WebView2" => Strings.Menu_Doctor_Check_WebView2_Title,
            "Disk" => Strings.Menu_Doctor_Check_Disk_Title,
            "Roblox" => Strings.Menu_Doctor_Check_Roblox_Title,
            "Graphics" => Strings.Menu_Doctor_Check_Graphics_Title,
            "Connection" => Strings.Menu_Doctor_Check_Connection_Title,
            _ => id
        };

        // what to do about it; nothing is said when everything is fine
        private static string? Hint(string id, CheckStatus status) => (id, status) switch
        {
            ("Os", CheckStatus.Warning) => Strings.Menu_Doctor_Hint_Os_Warning,
            ("Os", CheckStatus.Problem) => Strings.Menu_Doctor_Hint_Os_Problem,
            ("Architecture", CheckStatus.Problem) => Strings.Menu_Doctor_Hint_Architecture_Problem,
            ("WebView2", CheckStatus.Warning) => Strings.Menu_Doctor_Hint_WebView2_Warning,
            ("Disk", CheckStatus.Warning) => Strings.Menu_Doctor_Hint_Disk_Warning,
            ("Disk", CheckStatus.Problem) => Strings.Menu_Doctor_Hint_Disk_Problem,
            ("Roblox", CheckStatus.Info) => Strings.Menu_Doctor_Hint_Roblox_Info,
            ("Graphics", CheckStatus.Warning) => Strings.Menu_Doctor_Hint_Graphics_Warning,
            ("Connection", CheckStatus.Problem) => Strings.Menu_Doctor_Hint_Connection_Problem,
            _ => null
        };

        private void CopyReport()
        {
            if (_snapshot is null)
                return;

            string report = DiagnosticChecks.BuildReport(
                _snapshot,
                _results,
                DiagnosticsService.SettingsSummary(),
                DiagnosticsService.ReadLogTail(150),
                DiagnosticsService.Person
            );

            try
            {
                Clipboard.SetDataObject(report);
                Frontend.ShowMessageBox(Strings.Menu_Doctor_Copy_Done, MessageBoxImage.Information);
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                // another program is holding the clipboard
                App.Logger.WriteException("DoctorViewModel::CopyReport", ex);
            }
        }

        private void Repair()
        {
            App.State.Prop.ForceReinstall = true;
            App.State.Save();

            Frontend.ShowMessageBox(Strings.Menu_Doctor_Repair_Done, MessageBoxImage.Information);
        }

        private void OpenLogs()
        {
            if (Directory.Exists(Paths.Logs))
                Utilities.ShellExecute(Paths.Logs);
        }
    }
}
