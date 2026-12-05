using System.Net;
using System.Net.Http.Json;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Tests;

/// <summary>Task checklists, through the whole API.</summary>
public class SubtaskTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public SubtaskTests(ApiFactory api) => _api = api;

    private Task<HttpClient> NewUser() => _api.RegisteredBrowser($"{Guid.NewGuid():N}@example.com");

    private static async Task<TaskDto> CreateTask(HttpClient browser, object body)
    {
        var response = await browser.PostAsJsonAsync("/api/tasks", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TaskDto>())!;
    }

    private static async Task<TaskDto> OnlyTask(HttpClient browser) =>
        Assert.Single((await browser.GetFromJsonAsync<List<TaskDto>>("/api/tasks/user"))!);

    private static string[] Titles(TaskDto task) => task.Subtasks.Select(s => s.Title).ToArray();

    private static Task<HttpResponseMessage> Put(HttpClient browser, TaskDto task, object? subtasks) =>
        browser.PutAsJsonAsync($"/api/tasks/{task.Id}", new { title = task.Title, description = "", completed = false, subtasks });

    [Fact]
    public async System.Threading.Tasks.Task A_new_task_keeps_its_checklist_in_order()
    {
        var browser = await NewUser();
        await CreateTask(browser, new
        {
            title = "Trip",
            description = "",
            subtasks = new[] { new { title = " Tickets ", completed = true }, new { title = "Hotel", completed = false } }
        });

        var task = await OnlyTask(browser);
        Assert.Equal(["Tickets", "Hotel"], Titles(task));
        Assert.Equal([true, false], task.Subtasks.Select(s => s.Completed));
    }

    [Fact]
    public async System.Threading.Tasks.Task Saving_the_checklist_adds_updates_reorders_and_removes_items()
    {
        var browser = await NewUser();
        var created = await CreateTask(browser, new
        {
            title = "Trip",
            description = "",
            subtasks = new[] { new { title = "Tickets" }, new { title = "Hotel" }, new { title = "Visa" } }
        });
        var (tickets, hotel) = (created.Subtasks[0], created.Subtasks[1]);

        (await Put(browser, created, new object[]
        {
            new { id = hotel.Id, title = "Book hotel", completed = true },
            new { title = "Pack" },
            new { id = tickets.Id, title = "Tickets", completed = false }
        })).EnsureSuccessStatusCode();

        var task = await OnlyTask(browser);
        Assert.Equal(["Book hotel", "Pack", "Tickets"], Titles(task));
        Assert.Equal(hotel.Id, task.Subtasks[0].Id);
        Assert.True(task.Subtasks[0].Completed);
    }

    [Fact]
    public async System.Threading.Tasks.Task Saving_without_a_checklist_keeps_it()
    {
        var browser = await NewUser();
        var created = await CreateTask(browser, new { title = "Trip", description = "", subtasks = new[] { new { title = "Tickets" } } });

        // What the task checkbox and older app versions send
        (await Put(browser, created, subtasks: null)).EnsureSuccessStatusCode();

        Assert.Equal(["Tickets"], Titles(await OnlyTask(browser)));
    }

    [Fact]
    public async System.Threading.Tasks.Task One_item_can_be_ticked_on_its_own()
    {
        var browser = await NewUser();
        var created = await CreateTask(browser, new { title = "Trip", description = "", subtasks = new[] { new { title = "Tickets" }, new { title = "Hotel" } } });
        var hotel = created.Subtasks[1];

        var response = await browser.PutAsJsonAsync($"/api/tasks/{created.Id}/subtasks/{hotel.Id}", new { completed = true });

        response.EnsureSuccessStatusCode();
        Assert.True((await response.Content.ReadFromJsonAsync<SubtaskDto>())!.Completed);
        Assert.Equal([false, true], (await OnlyTask(browser)).Subtasks.Select(s => s.Completed));
    }

    [Fact]
    public async System.Threading.Tasks.Task Another_users_items_cannot_be_ticked_or_taken()
    {
        var owner = await NewUser();
        var created = await CreateTask(owner, new { title = "Trip", description = "", subtasks = new[] { new { title = "Tickets" } } });
        var tickets = created.Subtasks[0];
        var stranger = await NewUser();
        var mine = await CreateTask(stranger, new { title = "Mine", description = "" });

        var tick = await stranger.PutAsJsonAsync($"/api/tasks/{created.Id}/subtasks/{tickets.Id}", new { completed = true });
        var take = await Put(stranger, mine, new[] { new { id = tickets.Id, title = "Mine now" } });

        Assert.Equal(HttpStatusCode.NotFound, tick.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, take.StatusCode);
        Assert.Contains("unknown_subtask", await take.Content.ReadAsStringAsync());
        var kept = await OnlyTask(owner);
        Assert.Equal(["Tickets"], Titles(kept));
        Assert.False(kept.Subtasks[0].Completed);
    }

    [Fact]
    public async System.Threading.Tasks.Task Blank_items_and_too_many_items_are_rejected()
    {
        var browser = await NewUser();

        var blank = await browser.PostAsJsonAsync("/api/tasks", new { title = "Trip", description = "", subtasks = new[] { new { title = "   " } } });
        var tooMany = await browser.PostAsJsonAsync("/api/tasks", new
        {
            title = "Trip",
            description = "",
            subtasks = Enumerable.Range(0, Subtask.MaxPerTask + 1).Select(i => new { title = $"Item {i}" })
        });

        // [Required] treats a title of only spaces as missing
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Deleting_a_task_deletes_its_checklist()
    {
        var browser = await NewUser();
        var created = await CreateTask(browser, new { title = "Trip", description = "", subtasks = new[] { new { title = "Tickets" } } });

        (await browser.DeleteAsync($"/api/tasks/{created.Id}")).EnsureSuccessStatusCode();

        var tick = await browser.PutAsJsonAsync($"/api/tasks/{created.Id}/subtasks/{created.Subtasks[0].Id}", new { completed = true });
        Assert.Equal(HttpStatusCode.NotFound, tick.StatusCode);
    }
}
