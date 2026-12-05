using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Prismstrap.UI.ViewModels.Settings;

namespace Prismstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for PrismstrapPage.xaml
    /// </summary>
    public partial class PrismstrapPage
    {
        public PrismstrapPage()
        {
            DataContext = new PrismstrapViewModel();
            InitializeComponent();
        }
    }
}
