namespace Prismstrap.Enums
{
    /// <summary>The light or dark look of the window shown while Roblox starts, chosen apart from the menu's theme.</summary>
    public enum LoadingTheme
    {
        [EnumName(FromTranslation = "Menu.Appearance.LoadingTheme.SameAsMenu")]
        SameAsMenu,
        [EnumName(FromTranslation = "Common.SystemDefault")]
        SystemDefault,
        [EnumName(FromTranslation = "Enums.Theme.Light")]
        Light,
        [EnumName(FromTranslation = "Enums.Theme.Dark")]
        Dark
    }
}
