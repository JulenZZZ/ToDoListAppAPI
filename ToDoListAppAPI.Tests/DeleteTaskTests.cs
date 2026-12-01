using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Controllers;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Repositories;
using TaskItem = ToDoListAppAPI.Models.Task;

namespace ToDoListAppAPI.Tests;

public class DeleteTaskTests
{
    private const string Owner = "owner-id";
    private const string OtherUser = "other-user-id";

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static async Task<int> AddTaskOwnedBy(AppDbContext context, string userId)
    {
        var task = new TaskItem { Title = "Buy milk", Description = "", UserId = userId };
        context.Tasks.Add(task);
        await context.SaveChangesAsync();
        return task.Id;
    }

    private static TasksController ControllerFor(AppDbContext context, string? userId)
    {
        var claims = userId is null ? [] : new[] { new Claim(ClaimTypes.NameIdentifier, userId) };
        return new TasksController(new TaskRepository(context))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) }
            }
        };
    }

    [Fact]
    public async Task Owner_can_delete_their_task()
    {
        await using var context = NewContext();
        var id = await AddTaskOwnedBy(context, Owner);

        var result = await ControllerFor(context, Owner).DeleteTaskById(id);

        Assert.IsType<OkObjectResult>(result);
        Assert.Empty(context.Tasks);
    }

    [Fact]
    public async Task Another_user_cannot_delete_the_task()
    {
        await using var context = NewContext();
        var id = await AddTaskOwnedBy(context, Owner);

        var result = await ControllerFor(context, OtherUser).DeleteTaskById(id);

        Assert.IsType<NotFoundResult>(result);
        Assert.Single(context.Tasks);
    }

    [Fact]
    public async Task Missing_task_returns_404_instead_of_an_error()
    {
        await using var context = NewContext();

        var result = await ControllerFor(context, Owner).DeleteTaskById(12345);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Token_without_user_id_is_rejected()
    {
        await using var context = NewContext();
        var id = await AddTaskOwnedBy(context, Owner);

        var result = await ControllerFor(context, null).DeleteTaskById(id);

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Single(context.Tasks);
    }

    [Fact]
    public async Task Repository_does_not_delete_another_users_task()
    {
        await using var context = NewContext();
        var id = await AddTaskOwnedBy(context, Owner);

        var deleted = await new TaskRepository(context).DeleteTaskAsync(id, OtherUser);

        Assert.False(deleted);
        Assert.Single(context.Tasks);
    }
}
