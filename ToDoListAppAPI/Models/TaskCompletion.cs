using System.Text.Json.Serialization;

namespace ToDoListAppAPI.Models
{
    /// <summary>
    /// One time the user completed a task: the history behind the statistics. Recurring tasks never stay
    /// completed, so this is the only trace of them being done. It outlives the task, which may be deleted.
    /// </summary>
    public class TaskCompletion
    {
        public int Id { get; set; }

        public string UserId { get; set; } = "";

        /// <summary>The task, while it exists.</summary>
        public int? TaskId { get; set; }

        [JsonIgnore]
        public Task? Task { get; set; }

        /// <summary>The user's own date when they completed it: days and streaks follow their calendar.</summary>
        public DateOnly CompletedOn { get; set; }

        public DateTime CompletedAt { get; set; }
    }

    public record WeekCount(DateOnly Start, int Count);

    /// <summary>What the user has completed over time: the last weeks, and how many days in a row.</summary>
    public record CompletionStats(int TotalCompleted, int CurrentStreak, int LongestStreak, IReadOnlyList<WeekCount> Weeks)
    {
        /// <summary>Weeks shown, the current one last.</summary>
        public const int WeeksShown = 12;

        /// <param name="completedOn">The day of each completion, in any order.</param>
        /// <param name="today">The user's date.</param>
        public static CompletionStats From(IReadOnlyCollection<DateOnly> completedOn, DateOnly today)
        {
            var days = completedOn.ToHashSet();

            // Weeks start on Monday
            var thisWeek = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var weeks = Enumerable.Range(0, WeeksShown)
                .Select(i => thisWeek.AddDays(-7 * (WeeksShown - 1 - i)))
                .Select(start => new WeekCount(start, completedOn.Count(day => day >= start && day < start.AddDays(7))))
                .ToList();

            // A streak still counts today until the day is over: it may end yesterday
            var streakEnd = days.Contains(today) ? today : today.AddDays(-1);
            var current = 0;
            while (days.Contains(streakEnd.AddDays(-current)))
            {
                current++;
            }

            var longest = 0;
            foreach (var day in days.Where(day => !days.Contains(day.AddDays(-1))))
            {
                var length = 1;
                while (days.Contains(day.AddDays(length)))
                {
                    length++;
                }
                longest = Math.Max(longest, length);
            }

            return new CompletionStats(completedOn.Count, current, longest, weeks);
        }
    }
}
