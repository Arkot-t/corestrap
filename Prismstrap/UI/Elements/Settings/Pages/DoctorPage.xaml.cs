using System.Windows;

using Prismstrap.UI.ViewModels.Settings;

namespace Prismstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for DoctorPage.xaml
    /// </summary>
    public partial class DoctorPage
    {
        private readonly DoctorViewModel _viewModel = new();

        public DoctorPage()
        {
            DataContext = _viewModel;
            InitializeComponent();
        }

        // the basic checks only read the computer; the test of the connection to Roblox waits for the button
        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (_viewModel.Checks.Count == 0)
                await _viewModel.RunAsync(testConnection: false);
        }
    }
}
