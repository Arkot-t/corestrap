using Prismstrap.Models;

namespace Prismstrap.Extensions
{
    public static class MotionPreferenceEx
    {
        /// <summary>True when the interface should keep its motion to a minimum.</summary>
        public static bool ShouldReduce(this MotionPreference preference, bool systemAnimationsEnabled) => AccessibilityLogic.ShouldReduceMotion(
            preference switch
            {
                MotionPreference.Reduced => true,
                MotionPreference.Full => false,
                _ => null
            },
            systemAnimationsEnabled
        );
    }
}
