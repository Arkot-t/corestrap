using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class AccessibilityTests
    {
        [Theory]
        [InlineData(100, 100)]
        [InlineData(110, 110)]
        [InlineData(125, 125)]
        [InlineData(150, 150)]
        [InlineData(0, 100)]
        [InlineData(-50, 100)]
        [InlineData(90, 100)]
        [InlineData(117, 110)]     // nearer to 110 than 125
        [InlineData(118, 125)]
        [InlineData(1000, 150)]
        public void Sizes_snap_to_the_nearest_step(int input, int expected) =>
            Assert.Equal(expected, AccessibilityLogic.NormalizeScale(input));

        [Fact]
        public void On_a_tie_the_smaller_size_wins() =>
            Assert.Equal(100, AccessibilityLogic.NormalizeScale(105));

        [Fact]
        public void The_factor_is_the_percentage_as_a_multiplier()
        {
            Assert.Equal(1.0, AccessibilityLogic.ScaleFactor(100));
            Assert.Equal(1.25, AccessibilityLogic.ScaleFactor(125));
            Assert.Equal(1.0, AccessibilityLogic.ScaleFactor(0));
        }

        [Fact]
        public void The_default_step_is_one_of_the_steps() =>
            Assert.Contains(100, AccessibilityLogic.ScaleSteps);

        [Theory]
        [InlineData(null, true, false)]    // follow Windows: animations on -> keep motion
        [InlineData(null, false, true)]    // follow Windows: animations off -> reduce
        [InlineData(true, true, true)]
        [InlineData(true, false, true)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void Reduced_motion_follows_the_choice_or_windows(bool? choice, bool systemAnimations, bool expected) =>
            Assert.Equal(expected, AccessibilityLogic.ShouldReduceMotion(choice, systemAnimations));

        [Fact]
        public void A_window_grows_by_the_factor_when_it_fits()
        {
            var (width, height) = AccessibilityLogic.ScaledWindowSize(800, 500, 1.25, 1920, 1040);

            Assert.Equal(1000, width);
            Assert.Equal(625, height);
        }

        [Fact]
        public void A_window_never_grows_past_most_of_the_screen()
        {
            var (width, height) = AccessibilityLogic.ScaledWindowSize(1000, 580, 1.5, 1366, 728);

            Assert.Equal(1366 * AccessibilityLogic.MaxShareOfScreen, width, 6);
            Assert.Equal(728 * AccessibilityLogic.MaxShareOfScreen, height, 6);
        }

        [Fact]
        public void A_window_that_is_already_larger_than_the_limit_is_not_shrunk()
        {
            var (width, height) = AccessibilityLogic.ScaledWindowSize(1900, 1000, 1.5, 1920, 1040);

            Assert.True(width >= 1900);
            Assert.True(height >= 1000);
        }

        [Fact]
        public void A_factor_of_one_leaves_the_size_alone()
        {
            var (width, height) = AccessibilityLogic.ScaledWindowSize(640, 480, 1.0, 1920, 1080);

            Assert.Equal(640, width);
            Assert.Equal(480, height);
        }
    }
}
