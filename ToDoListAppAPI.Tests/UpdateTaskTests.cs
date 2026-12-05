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

public class UpdateTaskTests
{
    private const string Owner = "owner-id";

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

    private static async Task<TaskItem> AddTask(AppDbContext context, DateOnly? dueDate = null)
    {
        var task = new TaskItem { Title = "Pay rent", Description = "", UserId = Owner, DueDate = dueDate };
        context.Tasks.Add(task);
        await context.SaveChangesAsync();
        return task;
    }

    [Fact]
    public async System.Threading.Tasks.Task Sets_and_clears_the_due_date()
    {
        await using var context = NewContext();
        var task = await AddTask(context);
        var controller = ControllerFor(context, Owner);

        await controller.UpdateTask(task.Id, new UpdateTaskDto { Title = "Pay rent", Description = "", DueDate = new DateOnly(2026, 12, 5) });
        Assert.Equal(new DateOnly(2026, 12, 5), context.Tasks.Single().DueDate);

        await controller.UpdateTask(task.Id, new UpdateTaskDto { Title = "Pay rent", Description = "", DueDate = null });
        Assert.Null(context.Tasks.Single().DueDate);
    }

    [Fact]
    public async System.Threading.Tasks.Task Saving_without_changes_succeeds()
    {
        await using var context = NewContext();
        var task = await AddTask(context, new DateOnly(2026, 12, 5));

        var result = await ControllerFor(context, Owner).UpdateTask(
            task.Id, new UpdateTaskDto { Title = "Pay rent", Description = "", DueDate = new DateOnly(2026, 12, 5) });

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async System.Threading.Tasks.Task New_task_keeps_its_due_date()
    {
        await using var context = NewContext();
        var task = new CreateTaskDto { Title = "Dentist", Description = "", DueDate = new DateOnly(2026, 12, 10) };

        var result = await ControllerFor(context, Owner).InsertTask(task);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(new DateOnly(2026, 12, 10), context.Tasks.Single().DueDate);
    }
}
