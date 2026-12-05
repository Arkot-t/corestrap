using Prismstrap.UI.ViewModels.About;

namespace Prismstrap.UI.Elements.About.Pages
{
    /// <summary>
    /// Interaction logic for AboutPage.xaml
    /// </summary>
    public partial class AboutPage
    {
        public AboutPage()
        {
            DataContext = new AboutViewModel();

            InitializeComponent();

            GithubLink.NavigateUri = StaticContent.RepositoryURL;
            WikiLink.NavigateUri = StaticContent.HelpURL;
            IssuesLink.NavigateUri = StaticContent.IssuesURL;
        }
    }
}
