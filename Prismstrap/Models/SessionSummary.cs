namespace Prismstrap.Models
{
    /// <summary>
    /// The optional "session finished" note: how long the last game visit lasted. It only reads the join and leave times that the
    /// activity tracker already keeps on this computer; nothing is sent anywhere. No dependency on the rest of the application,
    /// so it can be unit tested on its own.
    /// </summary>
    public static class SessionSummary
    {
        /// <summary>A shorter visit than this is not worth a notification (a failed join, a teleport that bounced).</summary>
        public static readonly TimeSpan MinimumDuration = TimeSpan.FromMinutes(1);

        /// <summary>A longer one than this is a clock change or a stale record, not a session.</summary>
        public static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(2);

        public static TimeSpan? Duration(DateTime joined, DateTime? left)
        {
            if (left is null || joined == default)
                return null;

            var duration = left.Value - joined;

            return duration < TimeSpan.Zero ? null : duration;
        }

        public static bool ShouldNotify(DateTime joined, DateTime? left)
        {
            var duration = Duration(joined, left);

            return duration is not null && duration >= MinimumDuration && duration <= MaximumDuration;
        }

        /// <summary>Whole hours and the minutes left over; seconds are dropped, never rounded up.</summary>
        public static (int Hours, int Minutes) Split(TimeSpan duration)
        {
            int total = (int)Math.Floor(Math.Max(duration.TotalMinutes, 0));

            return (total / 60, total % 60);
        }
    }
}
