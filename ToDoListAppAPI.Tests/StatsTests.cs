using System.Net.Http.Json;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Tests;

/// <summary>Weeks and streaks from the days tasks were completed.</summary>
public class CompletionStatsRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 9); // a Wednesday

    private static CompletionStats Stats(params int[] daysAgo) =>
        CompletionStats.From(daysAgo.Select(d => Today.AddDays(-d)).ToList(), Today);

    [Fact]
    public void Counts_the_last_twelve_weeks_from_monday_with_this_week_last()
    {
        var stats = Stats(0, 0, 2, 3, 9, 100);

        Assert.Equal(CompletionStats.WeeksShown, stats.Weeks.Count);
        Assert.Equal(new DateOnly(2026, 12, 7), stats.Weeks[^1].Start);
        Assert.Equal(3, stats.Weeks[^1].Count); // Wednesday twice and Monday
        Assert.Equal(2, stats.Weeks[^2].Count); // last Sunday and the Monday before
        Assert.Equal(6, stats.TotalCompleted); // the old one counts in the total only
    }

    [Fact]
    public void The_streak_runs_up_to_today_or_still_yesterday()
    {
        Assert.Equal(3, Stats(0, 1, 2, 4).CurrentStreak);
        Assert.Equal(2, Stats(1, 2, 4).CurrentStreak);
        Assert.Equal(0, Stats(2, 3).CurrentStreak);
    }

    [Fact]
    public void The_longest_streak_is_the_longest_run_of_days_ever()
    {
        var stats = Stats(0, 10, 11, 12, 13, 20, 21);

        Assert.Equal(1, stats.CurrentStreak);
        Assert.Equal(4, stats.LongestStreak);
    }

    [Fact]
    public void Nothing_completed_yet()
    {
        var stats = Stats();

        Assert.Equal((0, 0, 0), (stats.TotalCompleted, stats.CurrentStreak, stats.LongestStreak));
        Assert.All(stats.Weeks, week => Assert.Equal(0, week.Count));
    }
}

/// <summary>Completions recorded through the whole API.</summary>
public class StatsTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public StatsTests(ApiFactory api) => _api = api;

    private static readonly DateOnly ServerToday = DateOnly.FromDateTime(DateTime.UtcNow);

    private Task<HttpClient> NewUser() => _api.RegisteredBrowser($"{Guid.NewGuid():N}@example.com");

    private static async Task<TaskDto> Create(HttpClient browser, object body)
    {
        var response = await browser.PostAsJsonAsync("/api/tasks", body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TaskDto>())!;
    }

    private static async System.Threading.Tasks.Task Put(HttpClient browser, TaskDto task, bool completed, bool undo = false) =>
        (await browser.PutAsJsonAsync($"/api/tasks/{task.Id}", new
        {
            title = task.Title,
            description = "",
            completed,
            dueDate = task.DueDate,
            today = ServerToday,
            undoCompletion = undo
        })).EnsureSuccessStatusCode();

    private static async Task<CompletionStats> Stats(HttpClient browser) =>
        (await browser.GetFromJsonAsync<CompletionStats>($"/api/tasks/stats?today={ServerToday:yyyy-MM-dd}"))!;

    [Fact]
    public async System.Threading.Tasks.Task Completing_counts_and_reopening_takes_it_back()
    {
        var browser = await NewUser();
        var task = await Create(browser, new { title = "Pay rent", description = "" });

        await Put(browser, task, completed: true);
        var done = await Stats(browser);
        Assert.Equal((1, 1), (done.TotalCompleted, done.CurrentStreak));
        Assert.Equal(1, done.Weeks[^1].Count);

        await Put(browser, task, completed: false);
        Assert.Equal(0, (await Stats(browser)).TotalCompleted);
    }

    [Fact]
    public async System.Threading.Tasks.Task Each_time_a_recurring_task_is_done_counts_and_undo_takes_one_back()
    {
        var browser = await NewUser();
        var task = await Create(browser, new { title = "Gym", description = "", dueDate = ServerToday, recurrence = TaskRecurrence.Daily });

        await Put(browser, task, completed: true);
        await Put(browser, task, completed: true);
        Assert.Equal(2, (await Stats(browser)).TotalCompleted);

        // Undo sends the task back as pending, which it already is
        await Put(browser, task, completed: false, undo: true);
        Assert.Equal(1, (await Stats(browser)).TotalCompleted);
    }

    [Fact]
    public async System.Threading.Tasks.Task Saving_a_completed_task_again_does_not_count_twice()
    {
        var browser = await NewUser();
        var task = await Create(browser, new { title = "Pay rent", description = "" });

        await Put(browser, task, completed: true);
        await Put(browser, task, completed: true);

        Assert.Equal(1, (await Stats(browser)).TotalCompleted);
    }

    [Fact]
    public async System.Threading.Tasks.Task The_history_stays_when_the_task_is_deleted_and_is_only_the_users()
    {
        var browser = await NewUser();
        var task = await Create(browser, new { title = "Pay rent", description = "" });
        await Put(browser, task, completed: true);

        (await browser.DeleteAsync($"/api/tasks/{task.Id}")).EnsureSuccessStatusCode();

        Assert.Equal(1, (await Stats(browser)).TotalCompleted);
        Assert.Equal(0, (await Stats(await NewUser())).TotalCompleted);
    }
}
