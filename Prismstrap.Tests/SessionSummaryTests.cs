using Prismstrap.Models;

namespace Prismstrap.Tests
{
    public class SessionSummaryTests
    {
        private static readonly DateTime Start = new(2026, 5, 1, 12, 0, 0);

        [Theory]
        [InlineData(0, false)]
        [InlineData(59, false)]
        [InlineData(60, true)]
        [InlineData(61, true)]
        [InlineData(3600, true)]
        [InlineData(2 * 24 * 3600, true)]
        [InlineData(2 * 24 * 3600 + 1, false)]
        public void Only_a_visit_of_a_sensible_length_is_noted(int seconds, bool expected)
        {
            Assert.Equal(expected, SessionSummary.ShouldNotify(Start, Start.AddSeconds(seconds)));
        }

        [Fact]
        public void A_visit_with_no_end_is_not_noted()
        {
            Assert.False(SessionSummary.ShouldNotify(Start, null));
            Assert.Null(SessionSummary.Duration(Start, null));
        }

        [Fact]
        public void A_visit_with_no_start_is_not_noted()
        {
            Assert.False(SessionSummary.ShouldNotify(default, Start));
            Assert.Null(SessionSummary.Duration(default, Start));
        }

        [Fact]
        public void A_clock_that_went_backwards_is_not_noted()
        {
            Assert.Null(SessionSummary.Duration(Start, Start.AddMinutes(-10)));
            Assert.False(SessionSummary.ShouldNotify(Start, Start.AddMinutes(-10)));
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(59, 0, 0)]
        [InlineData(60, 0, 1)]
        [InlineData(119, 0, 1)]
        [InlineData(3599, 0, 59)]
        [InlineData(3600, 1, 0)]
        [InlineData(3660, 1, 1)]
        [InlineData(7325, 2, 2)]
        public void Splits_into_hours_and_minutes_without_rounding_up(int seconds, int hours, int minutes)
        {
            Assert.Equal((hours, minutes), SessionSummary.Split(TimeSpan.FromSeconds(seconds)));
        }

        [Fact]
        public void A_negative_duration_splits_to_zero()
        {
            Assert.Equal((0, 0), SessionSummary.Split(TimeSpan.FromMinutes(-5)));
        }
    }
}
