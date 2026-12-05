namespace Prismstrap.Extensions
{
    public static class LoadingThemeEx
    {
        /// <summary>Light or dark, never "default": what the loading screen should actually use.</summary>
        public static Theme GetFinal(this LoadingTheme loadingTheme) => loadingTheme switch
        {
            LoadingTheme.Light => Theme.Light,
            LoadingTheme.Dark => Theme.Dark,
            LoadingTheme.SystemDefault => Theme.Default.GetFinal(),
            _ => App.Settings.Prop.Theme.GetFinal()
        };
    }
}
