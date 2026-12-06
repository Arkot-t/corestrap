namespace Prismstrap.Models
{
    /// <summary>
    /// The arithmetic behind the accessibility settings: interface size and reduced motion. No dependency on the rest of the
    /// application, so it can be unit tested on its own.
    /// </summary>
    public static class AccessibilityLogic
    {
        /// <summary>The interface sizes that can be chosen, in percent.</summary>
        public static readonly IReadOnlyList<int> ScaleSteps = new[] { 100, 110, 125, 150 };

        /// <summary>The largest share of the screen's usable area that a scaled window may take.</summary>
        public const double MaxShareOfScreen = 0.95;

        /// <summary>The nearest size that can be chosen; a value that makes no sense gives 100.</summary>
        public static int NormalizeScale(int percent)
        {
            if (percent <= 0)
                return 100;

            int best = ScaleSteps[0];

            foreach (int step in ScaleSteps)
            {
                // on a tie the smaller size wins
                if (Math.Abs(step - percent) < Math.Abs(best - percent))
                    best = step;
            }

            return best;
        }

        public static double ScaleFactor(int percent) => NormalizeScale(percent) / 100.0;

        /// <param name="userChoice">True to reduce, false to keep full motion, null to follow Windows.</param>
        /// <param name="systemAnimationsEnabled">Windows' "Show animations" setting.</param>
        public static bool ShouldReduceMotion(bool? userChoice, bool systemAnimationsEnabled) => userChoice ?? !systemAnimationsEnabled;

        /// <summary>
        /// The size of a window once the interface is scaled: larger by the factor, but never beyond most of the screen's usable
        /// area, and never smaller than before.
        /// </summary>
        public static (double Width, double Height) ScaledWindowSize(double width, double height, double factor, double areaWidth, double areaHeight)
        {
            double limitWidth = Math.Max(width, areaWidth * MaxShareOfScreen);
            double limitHeight = Math.Max(height, areaHeight * MaxShareOfScreen);

            return (Math.Min(width * factor, limitWidth), Math.Min(height * factor, limitHeight));
        }
    }
}
