using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Controllers;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Repositories;
using TaskItem = ToDoListAppAPI.Models.Task;

namespace ToDoListAppAPI.Tests;

public class TaskOrderTests
{
    private const string Owner = "owner-id";
    private const string Other = "other-id";

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static TasksController ControllerFor(AppDbContext context, string userId) =>
        new(new TaskRepository(context))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "Test"))
                }
            }
        };

    private static async Task<List<string>> TitlesOf(TasksController controller)
    {
        var result = Assert.IsType<OkObjectResult>((await controller.GetUserTasks()).Result);
        return ((IEnumerable<TaskDto>)result.Value!).Select(t => t.Title).ToList();
    }

    [Fact]
    public async System.Threading.Tasks.Task New_tasks_come_first()
    {
        await using var context = NewContext();
        var controller = ControllerFor(context, Owner);

        await controller.InsertTask(new CreateTaskDto { Title = "First", Description = "" });
        await controller.InsertTask(new CreateTaskDto { Title = "Second", Description = "" });

        Assert.Equal(["Second", "First"], await TitlesOf(controller));
    }

    [Fact]
    public async System.Threading.Tasks.Task Saves_the_order_the_user_chose()
    {
        await using var context = NewContext();
        var controller = ControllerFor(context, Owner);
        await controller.InsertTask(new CreateTaskDto { Title = "A", Description = "" });
        await controller.InsertTask(new CreateTaskDto { Title = "B", Description = "" });
        await controller.InsertTask(new CreateTaskDto { Title = "C", Description = "" });
        var ids = context.Tasks.OrderBy(t => t.Title).Select(t => t.Id).ToList(); // A, B, C

        var result = await controller.ReorderTasks([ids[1], ids[0], ids[2]]);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(["B", "A", "C"], await TitlesOf(controller));
    }

    [Fact]
    public async System.Threading.Tasks.Task Cannot_reorder_other_users_tasks()
    {
        await using var context = NewContext();
        context.Tasks.Add(new TaskItem { Title = "Theirs", Description = "", UserId = Other, Position = 5 });
        await context.SaveChangesAsync();
        var theirs = context.Tasks.Single().Id;

        await ControllerFor(context, Owner).ReorderTasks([theirs]);

        Assert.Equal(5, context.Tasks.Single().Position);
    }
}
