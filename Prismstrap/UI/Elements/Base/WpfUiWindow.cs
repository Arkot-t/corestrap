using System.Windows;
using System.Windows.Interop;
using System.Windows.Navigation;
using Prismstrap.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;

namespace Prismstrap.UI.Elements.Base
{
    public abstract class WpfUiWindow : UiWindow
    {
        private readonly IThemeService _themeService = new ThemeService();

        public WpfUiWindow()
        {
            ApplyTheme();
        }

        // the loading dialogs themselves, and windows opened while a launch is running (a question or an error over the loading screen)
        private bool IsLoadingFlow => this is IBootstrapperDialog || App.Bootstrapper is not null;

        public void ApplyTheme()
        {
            const int customThemeIndex = 2; // index for CustomTheme merged dictionary

            // the loading screen has its own theme setting, and so does anything shown on top of it while Roblox starts;
            // every other window (menu, settings, installer) follows the menu theme
            Enums.Theme theme = IsLoadingFlow ? App.Settings.Prop.LoadingTheme.GetFinal() : App.Settings.Prop.Theme.GetFinal();

            // Windows' high contrast mode wins over the chosen theme: the library's own high contrast resources use the system
            // colours, and our own dictionary is the light or the dark one, whichever the system window colour is closest to
            bool highContrast = SystemParameters.HighContrast;

            if (highContrast)
            {
                var window = SystemColors.WindowColor;
                theme = (0.299 * window.R + 0.587 * window.G + 0.114 * window.B) < 128 ? Enums.Theme.Dark : Enums.Theme.Light;
            }

            _themeService.SetTheme(highContrast ? ThemeType.HighContrast : theme == Enums.Theme.Dark ? ThemeType.Dark : ThemeType.Light);
            _themeService.SetSystemAccent();

            // there doesn't seem to be a way to query the name for merged dictionaries
            var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/Style/{Enum.GetName(theme)}.xaml") };
            Application.Current.Resources.MergedDictionaries[customThemeIndex] = dict;

#if QA_BUILD
            this.BorderBrush = System.Windows.Media.Brushes.Red;
            this.BorderThickness = new Thickness(4);
#endif
        }

        /// <summary>
        /// Whether this window's own size grows with the interface size. A window that remembers its size (the settings) says no
        /// and does it itself, so that what it remembers does not grow every time it is opened.
        /// </summary>
        protected virtual bool ScaleWindowSize => true;

        /// <summary>How much larger than normal this window is drawn. The loading screen is never scaled.</summary>
        protected double UiScaleFactor => IsLoadingFlow ? 1.0 : AccessibilityLogic.ScaleFactor(App.Settings.Prop.UiScalePercent);

        /// <summary>True when the person asked for less motion, or Windows has animations turned off and they did not decide otherwise.</summary>
        protected static bool ReduceMotion => App.Settings.Prop.Motion.ShouldReduce(SystemParameters.ClientAreaAnimation);

        protected override void OnSourceInitialized(EventArgs e)
        {
            if (App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active)
            {
                if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
                    hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            }

            base.OnSourceInitialized(e);

            ApplyUiScale();
        }

        private void ApplyUiScale()
        {
            double factor = UiScaleFactor;

            if (factor <= 1.0 || Content is not FrameworkElement root)
                return;

            root.LayoutTransform = new System.Windows.Media.ScaleTransform(factor, factor);

            // a window that sizes itself to its content grows with it; one with a fixed size has to be told
            if (ScaleWindowSize && SizeToContent == SizeToContent.Manual && !Double.IsNaN(Width) && !Double.IsNaN(Height))
                GrowWindow(factor);
        }

        protected void GrowWindow(double factor)
        {
            var area = SystemParameters.WorkArea;
            var (width, height) = AccessibilityLogic.ScaledWindowSize(Width, Height, factor, area.Width, area.Height);

            MinWidth = Math.Min(MinWidth * factor, width);
            MinHeight = Math.Min(MinHeight * factor, height);
            Width = width;
            Height = height;
        }

        protected void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Utilities.ShellExecute(e.Uri.AbsoluteUri);
        }
    }
}
