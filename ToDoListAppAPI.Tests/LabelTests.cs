using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Tests;

/// <summary>Priorities and labels, through the whole API.</summary>
public class LabelTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public LabelTests(ApiFactory api) => _api = api;

    private Task<HttpClient> NewUser() => _api.RegisteredBrowser($"{Guid.NewGuid():N}@example.com");

    private static async Task<LabelResponse> CreateLabel(HttpClient browser, string name, string color = "blue")
    {
        var response = await browser.PostAsJsonAsync("/api/labels", new { name, color });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LabelResponse>())!;
    }

    private static async Task<TaskDto> CreateTask(HttpClient browser, object body)
    {
        var response = await browser.PostAsJsonAsync("/api/tasks", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TaskDto>())!;
    }

    private static async Task<TaskDto> OnlyTask(HttpClient browser) =>
        Assert.Single((await browser.GetFromJsonAsync<List<TaskDto>>("/api/tasks/user"))!);

    [Fact]
    public async System.Threading.Tasks.Task A_new_task_has_its_priority_and_labels()
    {
        var browser = await NewUser();
        var work = await CreateLabel(browser, "Work");

        await CreateTask(browser, new { title = "Report", description = "", priority = 3, labelIds = new[] { work.Id } });

        var task = await OnlyTask(browser);
        Assert.Equal(TaskPriority.High, task.Priority);
        Assert.Equal([work.Id], task.LabelIds);
    }

    [Fact]
    public async System.Threading.Tasks.Task Completing_a_task_without_sending_them_keeps_priority_and_labels()
    {
        var browser = await NewUser();
        var work = await CreateLabel(browser, "Work");
        var task = await CreateTask(browser, new { title = "Report", description = "", priority = 2, labelIds = new[] { work.Id } });

        // What the checkbox sends, and what app versions without labels send
        (await browser.PutAsJsonAsync($"/api/tasks/{task.Id}", new { title = "Report", description = "", completed = true })).EnsureSuccessStatusCode();

        var saved = await OnlyTask(browser);
        Assert.True(saved.Completed);
        Assert.Equal(TaskPriority.Medium, saved.Priority);
        Assert.Equal([work.Id], saved.LabelIds);
    }

    [Fact]
    public async System.Threading.Tasks.Task Editing_replaces_priority_and_labels()
    {
        var browser = await NewUser();
        var work = await CreateLabel(browser, "Work");
        var home = await CreateLabel(browser, "Home", "green");
        var task = await CreateTask(browser, new { title = "Report", description = "", priority = 3, labelIds = new[] { work.Id } });

        (await browser.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new { title = "Report", description = "", completed = false, priority = 0, labelIds = new[] { home.Id } })).EnsureSuccessStatusCode();
        Assert.Equal([home.Id], (await OnlyTask(browser)).LabelIds);

        (await browser.PutAsJsonAsync($"/api/tasks/{task.Id}",
            new { title = "Report", description = "", completed = false, labelIds = Array.Empty<int>() })).EnsureSuccessStatusCode();
        var saved = await OnlyTask(browser);
        Assert.Empty(saved.LabelIds);
        Assert.Equal(TaskPriority.None, saved.Priority);
    }

    [Fact]
    public async System.Threading.Tasks.Task Labels_are_private_to_their_owner()
    {
        var owner = await NewUser();
        var stranger = await NewUser();
        var work = await CreateLabel(owner, "Work");

        Assert.Empty((await stranger.GetFromJsonAsync<List<LabelResponse>>("/api/labels"))!);
        var useTheirs = await stranger.PostAsJsonAsync("/api/tasks", new { title = "Mine", description = "", labelIds = new[] { work.Id } });
        Assert.Equal(HttpStatusCode.BadRequest, useTheirs.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/labels/{work.Id}", new { name = "Mine", color = "red" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/labels/{work.Id}")).StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Names_are_unique_ignoring_case_and_colors_come_from_the_palette()
    {
        var browser = await NewUser();
        var work = await CreateLabel(browser, "Work");

        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsJsonAsync("/api/labels", new { name = " work ", color = "red" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsJsonAsync("/api/labels", new { name = "Home", color = "#ff0000" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsJsonAsync("/api/labels", new { name = "   ", color = "red" })).StatusCode);

        // Renaming to its own name in another case is fine
        var renamed = await browser.PutAsJsonAsync($"/api/labels/{work.Id}", new { name = "WORK", color = "purple" });
        Assert.Equal("WORK", (await renamed.Content.ReadFromJsonAsync<LabelResponse>())!.Name);
    }

    [Fact]
    public async System.Threading.Tasks.Task Deleting_a_label_takes_it_off_its_tasks()
    {
        var browser = await NewUser();
        var work = await CreateLabel(browser, "Work");
        await CreateTask(browser, new { title = "Report", description = "", labelIds = new[] { work.Id } });

        Assert.Equal(HttpStatusCode.NoContent, (await browser.DeleteAsync($"/api/labels/{work.Id}")).StatusCode);

        Assert.Empty((await OnlyTask(browser)).LabelIds);
        Assert.Empty((await browser.GetFromJsonAsync<List<LabelResponse>>("/api/labels"))!);
    }

    [Fact]
    public async System.Threading.Tasks.Task An_unknown_priority_is_refused()
    {
        var browser = await NewUser();

        var response = await browser.PostAsJsonAsync("/api/tasks", new { title = "Report", description = "", priority = 7 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Export_includes_labels_and_priorities()
    {
        var browser = await NewUser();
        var work = await CreateLabel(browser, "Work", "teal");
        await CreateTask(browser, new { title = "Report", description = "", priority = 1, labelIds = new[] { work.Id } });

        using var json = JsonDocument.Parse(await browser.GetStringAsync("/api/account/export"));

        var label = json.RootElement.GetProperty("labels")[0];
        Assert.Equal("Work", label.GetProperty("name").GetString());
        Assert.Equal("teal", label.GetProperty("color").GetString());
        var task = json.RootElement.GetProperty("tasks")[0];
        Assert.Equal("low", task.GetProperty("priority").GetString());
        Assert.Equal("Work", task.GetProperty("labels")[0].GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task A_demo_comes_with_labels_on_its_tasks()
    {
        var browser = _api.NewBrowser();
        (await browser.PostAsJsonAsync("/api/auth/demo", new { language = "en" })).EnsureSuccessStatusCode();

        var labels = (await browser.GetFromJsonAsync<List<LabelResponse>>("/api/labels"))!;
        var tasks = (await browser.GetFromJsonAsync<List<TaskDto>>("/api/tasks/user"))!;

        Assert.Equal(["Errands", "Personal", "Work"], labels.Select(l => l.Name));
        Assert.All(tasks, task => Assert.Single(task.LabelIds));
        Assert.Contains(tasks, task => task.Priority == TaskPriority.High);
    }
}
