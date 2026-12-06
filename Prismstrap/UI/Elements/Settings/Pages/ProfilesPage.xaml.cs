using Prismstrap.UI.ViewModels.Settings;

namespace Prismstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for ProfilesPage.xaml
    /// </summary>
    public partial class ProfilesPage
    {
        public ProfilesPage()
        {
            DataContext = new ProfilesViewModel();
            InitializeComponent();
        }
    }
}
