using System.Net.Http.Json;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Tests;

/// <summary>When a recurring task comes back.</summary>
public class RecurrenceRuleTests
{
    private static DateOnly D(string iso) => DateOnly.Parse(iso);

    [Theory]
    // Done on time: one step on
    [InlineData(TaskRecurrence.Daily, "2026-12-05", "2026-12-05", "2026-12-06")]
    [InlineData(TaskRecurrence.Weekly, "2026-12-07", "2026-12-07", "2026-12-14")]
    [InlineData(TaskRecurrence.Monthly, "2026-12-05", "2026-12-05", "2027-01-05")]
    [InlineData(TaskRecurrence.Yearly, "2026-12-05", "2026-12-05", "2027-12-05")]
    // Done early: still one step after the due date
    [InlineData(TaskRecurrence.Daily, "2026-12-10", "2026-12-05", "2026-12-11")]
    [InlineData(TaskRecurrence.Weekly, "2026-12-14", "2026-12-05", "2026-12-21")]
    // Done late: the first date after today, on the same weekday or day of the month
    [InlineData(TaskRecurrence.Daily, "2026-11-01", "2026-12-05", "2026-12-06")]
    [InlineData(TaskRecurrence.Weekly, "2026-11-02", "2026-12-05", "2026-12-07")]
    [InlineData(TaskRecurrence.Weekly, "2026-11-28", "2026-12-05", "2026-12-12")]
    [InlineData(TaskRecurrence.Monthly, "2026-10-20", "2026-12-05", "2026-12-20")]
    [InlineData(TaskRecurrence.Monthly, "2026-10-03", "2026-12-05", "2027-01-03")]
    [InlineData(TaskRecurrence.Yearly, "2024-02-29", "2026-12-05", "2027-02-28")]
    // The end of the month is kept, not worn down by short months
    [InlineData(TaskRecurrence.Monthly, "2027-01-31", "2027-01-31", "2027-02-28")]
    [InlineData(TaskRecurrence.Monthly, "2027-01-31", "2027-02-28", "2027-03-31")]
    // Weekdays skip the weekend (2026-12-04 is a Friday)
    [InlineData(TaskRecurrence.Weekdays, "2026-12-04", "2026-12-04", "2026-12-07")]
    [InlineData(TaskRecurrence.Weekdays, "2026-12-07", "2026-12-07", "2026-12-08")]
    public void Next_date(TaskRecurrence recurrence, string due, string today, string expected) =>
        Assert.Equal(D(expected), Recurrences.Next(recurrence, D(due), D(today)));

    [Fact]
    public void Without_a_due_date_it_counts_from_today() =>
        Assert.Equal(D("2026-12-12"), Recurrences.Next(TaskRecurrence.Weekly, null, D("2026-12-05")));
}

/// <summary>Completing recurring tasks, through the whole API.</summary>
public class RecurringTaskTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public RecurringTaskTests(ApiFactory api) => _api = api;

    private static readonly DateOnly ServerToday = DateOnly.FromDateTime(DateTime.UtcNow);

    private Task<HttpClient> NewUser() => _api.RegisteredBrowser($"{Guid.NewGuid():N}@example.com");

    private static async Task<TaskDto> Create(HttpClient browser, object body)
    {
        var response = await browser.PostAsJsonAsync("/api/tasks", body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TaskDto>())!;
    }

    private static async Task<TaskDto> Complete(HttpClient browser, TaskDto task, DateOnly? today = null)
    {
        var response = await browser.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new { title = task.Title, description = "", completed = true, dueDate = task.DueDate, today });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TaskDto>())!;
    }

    [Fact]
    public async System.Threading.Tasks.Task Completing_a_recurring_task_moves_it_to_its_next_date_and_clears_its_checklist()
    {
        var browser = await NewUser();
        var task = await Create(browser, new
        {
            title = "Water plants",
            description = "",
            dueDate = ServerToday,
            recurrence = TaskRecurrence.Weekly,
            subtasks = new[] { new { title = "Balcony", completed = true } }
        });

        var next = await Complete(browser, task, ServerToday);

        Assert.False(next.Completed);
        Assert.Equal(ServerToday.AddDays(7), next.DueDate);
        Assert.Equal(TaskRecurrence.Weekly, next.Recurrence);
        Assert.False(Assert.Single(next.Subtasks).Completed);
    }

    [Fact]
    public async System.Threading.Tasks.Task A_task_that_does_not_repeat_is_simply_completed()
    {
        var browser = await NewUser();
        var task = await Create(browser, new { title = "Pay rent", description = "", dueDate = ServerToday });

        var done = await Complete(browser, task);

        Assert.True(done.Completed);
        Assert.Equal(ServerToday, done.DueDate);
    }

    [Fact]
    public async System.Threading.Tasks.Task The_users_date_counts_only_within_a_day_of_the_servers()
    {
        var browser = await NewUser();
        var overdue = ServerToday.AddDays(-10);
        var near = await Create(browser, new { title = "Near", description = "", dueDate = overdue, recurrence = TaskRecurrence.Daily });
        var far = await Create(browser, new { title = "Far", description = "", dueDate = overdue, recurrence = TaskRecurrence.Daily });

        // Just past midnight for a user ahead of UTC
        Assert.Equal(ServerToday.AddDays(2), (await Complete(browser, near, ServerToday.AddDays(1))).DueDate);
        // A date far off is ignored
        Assert.Equal(ServerToday.AddDays(1), (await Complete(browser, far, ServerToday.AddDays(30))).DueDate);
    }

    [Fact]
    public async System.Threading.Tasks.Task Saving_without_a_recurrence_keeps_it()
    {
        var browser = await NewUser();
        var task = await Create(browser, new { title = "Gym", description = "", recurrence = TaskRecurrence.Weekdays });

        var response = await browser.PutAsJsonAsync($"/api/tasks/{task.Id}", new { title = "Gym!", description = "", completed = false });
        var saved = (await response.Content.ReadFromJsonAsync<TaskDto>())!;

        Assert.Equal(TaskRecurrence.Weekdays, saved.Recurrence);
    }
}
