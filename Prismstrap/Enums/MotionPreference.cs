namespace Prismstrap.Enums
{
    /// <summary>Whether the interface slides and fades between pages.</summary>
    public enum MotionPreference
    {
        [EnumName(FromTranslation = "Menu.Appearance.Motion.System")]
        System,
        [EnumName(FromTranslation = "Menu.Appearance.Motion.Reduced")]
        Reduced,
        [EnumName(FromTranslation = "Menu.Appearance.Motion.Full")]
        Full
    }
}
