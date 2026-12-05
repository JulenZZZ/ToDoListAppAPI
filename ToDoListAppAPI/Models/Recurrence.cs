namespace ToDoListAppAPI.Models
{
    /// <summary>How often a task comes back. Completing a recurring task moves it to its next date instead.</summary>
    public enum TaskRecurrence
    {
        None = 0,
        Daily = 1,
        /// <summary>Monday to Friday.</summary>
        Weekdays = 2,
        Weekly = 3,
        Monthly = 4,
        Yearly = 5
    }

    public static class Recurrences
    {
        /// <summary>
        /// The first date after <paramref name="today"/> in the task's rhythm, counted from its due date
        /// (or from today when it has none), so a task due on Mondays stays on Mondays even if done late.
        /// Months and years keep the day: a task due on the 31st comes back on the 31st, or on the last day of shorter months.
        /// </summary>
        public static DateOnly Next(TaskRecurrence recurrence, DateOnly? dueDate, DateOnly today)
        {
            var start = dueDate ?? today;
            var from = start > today ? start : today;
            switch (recurrence)
            {
                case TaskRecurrence.Daily:
                    return from.AddDays(1);
                case TaskRecurrence.Weekdays:
                    var next = from.AddDays(1);
                    while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    {
                        next = next.AddDays(1);
                    }
                    return next;
                case TaskRecurrence.Weekly:
                    var weeks = Math.Max(1, (from.DayNumber - start.DayNumber) / 7 + 1);
                    return start.AddDays(7 * weeks);
                case TaskRecurrence.Monthly:
                case TaskRecurrence.Yearly:
                    var monthsPerStep = recurrence == TaskRecurrence.Monthly ? 1 : 12;
                    var monthsBehind = (from.Year - start.Year) * 12 + from.Month - start.Month;
                    // Start a step early in case the day of the month has not come yet
                    for (var step = Math.Max(1, monthsBehind / monthsPerStep - 1); ; step++)
                    {
                        var candidate = start.AddMonths(step * monthsPerStep);
                        if (candidate > from)
                        {
                            return candidate;
                        }
                    }
                default:
                    throw new ArgumentOutOfRangeException(nameof(recurrence), recurrence, "The task does not repeat.");
            }
        }
    }
}
