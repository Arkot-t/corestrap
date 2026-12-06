using Prismstrap.UI.ViewModels.Settings;

namespace Prismstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for PrivacyPage.xaml
    /// </summary>
    public partial class PrivacyPage
    {
        public PrivacyPage()
        {
            DataContext = new PrivacyViewModel();
            InitializeComponent();
        }
    }
}
