using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models.Auth;

namespace ToDoListAppAPI.Tests;

public class AccountSecurityTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public AccountSecurityTests(ApiFactory api) => _api = api;

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static string? RefreshCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(c => c.StartsWith("todo_refresh="))?.Split(';')[0]
            : null;

    [Fact]
    public async System.Threading.Tasks.Task Register_signs_in_with_httponly_cookies_and_no_token_in_the_body()
    {
        var browser = _api.NewBrowser();
        var email = NewEmail();

        var response = await browser.PostAsJsonAsync("/api/auth/register", new { name = " Ana ", email, password = "Secret123!" });

        response.EnsureSuccessStatusCode();
        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        Assert.Contains(cookies, c => c.StartsWith("todo_access=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("path=/api"));
        Assert.Contains(cookies, c => c.StartsWith("todo_refresh=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("path=/api/auth"));
        Assert.DoesNotContain("token", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        var me = await browser.GetFromJsonAsync<UserInfoDto>("/api/auth/me");
        Assert.Equal(new UserInfoDto("Ana", email, false), me);
        Assert.Contains(_api.Email.Sent, s => s.Kind == "verify" && s.To == email);
    }

    [Fact]
    public async System.Threading.Tasks.Task Five_wrong_passwords_lock_the_account()
    {
        var email = NewEmail();
        await _api.RegisteredBrowser(email);
        var browser = _api.NewBrowser();

        for (var i = 0; i < 4; i++)
        {
            var wrong = await browser.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong123!" });
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }
        var fifth = await browser.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong123!" });
        var right = await browser.PostAsJsonAsync("/api/auth/login", new { email, password = "Secret123!" });

        Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, right.StatusCode);
        Assert.Contains("locked_out", await right.Content.ReadAsStringAsync());
    }

    [Fact]
    public async System.Threading.Tasks.Task Refresh_rotates_the_token_and_a_used_one_is_refused()
    {
        var email = NewEmail();
        var browser = _api.NewBrowser();
        var login = await browser.PostAsJsonAsync("/api/auth/register", new { name = "Ana", email, password = "Secret123!" });
        var first = RefreshCookie(login);

        var refreshed = await browser.PostAsync("/api/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.NotEqual(first, RefreshCookie(refreshed));

        // Someone replaying the old cookie gets nothing
        var replay = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        replay.Headers.Add("Cookie", first);
        var thief = _api.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await thief.SendAsync(replay)).StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Logout_ends_the_session()
    {
        var browser = await _api.RegisteredBrowser(NewEmail());

        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsync("/api/auth/logout", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Changing_the_password_signs_out_other_sessions()
    {
        var email = NewEmail();
        var laptop = await _api.RegisteredBrowser(email);
        var phone = _api.NewBrowser();
        (await phone.PostAsJsonAsync("/api/auth/login", new { email, password = "Secret123!" })).EnsureSuccessStatusCode();

        var change = await laptop.PutAsJsonAsync("/api/account/password", new { currentPassword = "Secret123!", newPassword = "Better456!" });

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Name_can_be_changed()
    {
        var browser = await _api.RegisteredBrowser(NewEmail());

        var response = await browser.PutAsJsonAsync("/api/account/name", new { name = "  Julia " });

        Assert.Equal("Julia", (await response.Content.ReadFromJsonAsync<UserInfoDto>())!.Name);
        Assert.Equal("Julia", (await browser.GetFromJsonAsync<UserInfoDto>("/api/auth/me"))!.Name);
    }

    [Fact]
    public async System.Threading.Tasks.Task Export_contains_the_account_and_its_tasks()
    {
        var email = NewEmail();
        var browser = await _api.RegisteredBrowser(email);
        (await browser.PostAsJsonAsync("/api/tasks", new { title = "Renew passport", description = "", dueDate = "2026-12-24" })).EnsureSuccessStatusCode();

        var response = await browser.GetAsync("/api/account/export");

        Assert.Equal("todolistapp-data.json", response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(email, json.RootElement.GetProperty("account").GetProperty("email").GetString());
        Assert.Equal("Renew passport", json.RootElement.GetProperty("tasks")[0].GetProperty("title").GetString());
    }

    [Fact]
    public async System.Threading.Tasks.Task Deleting_the_account_needs_the_password_and_removes_everything()
    {
        var email = NewEmail();
        var browser = await _api.RegisteredBrowser(email);
        (await browser.PostAsJsonAsync("/api/tasks", new { title = "Secret plan", description = "" })).EnsureSuccessStatusCode();

        var wrong = await browser.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/account") { Content = JsonContent.Create(new { password = "Nope123!" }) });
        var right = await browser.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/account") { Content = JsonContent.Create(new { password = "Secret123!" }) });

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
        var login = await _api.NewBrowser().PostAsJsonAsync("/api/auth/login", new { email, password = "Secret123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task A_reset_link_sets_a_new_password_and_ends_old_sessions()
    {
        var email = NewEmail();
        var oldBrowser = await _api.RegisteredBrowser(email);

        var forgot = await _api.NewBrowser().PostAsJsonAsync("/api/auth/forgot-password", new { email, language = "es" });
        var unknown = await _api.NewBrowser().PostAsJsonAsync("/api/auth/forgot-password", new { email = NewEmail() });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);

        var mail = _api.Email.Sent.Single(s => s.Kind == "reset" && s.To == email);
        var reset = await _api.NewBrowser().PostAsJsonAsync("/api/auth/reset-password", new { userId = mail.UserId, token = mail.Token, newPassword = "Fresh789!" });
        var reused = await _api.NewBrowser().PostAsJsonAsync("/api/auth/reset-password", new { userId = mail.UserId, token = mail.Token, newPassword = "Again789!" });

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldBrowser.PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.NewBrowser().PostAsJsonAsync("/api/auth/login", new { email, password = "Fresh789!" })).StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task The_verification_link_confirms_the_email()
    {
        var email = NewEmail();
        var browser = await _api.RegisteredBrowser(email);
        var mail = _api.Email.Sent.Single(s => s.Kind == "verify" && s.To == email);

        var confirm = await _api.NewBrowser().PostAsJsonAsync("/api/auth/confirm-email", new { userId = mail.UserId, token = mail.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.True((await browser.GetFromJsonAsync<UserInfoDto>("/api/auth/me"))!.EmailConfirmed);
        var again = await browser.PostAsJsonAsync("/api/account/verification-email", new { language = "en" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }
}

public class DemoAccountTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;

    public DemoAccountTests(ApiFactory api) => _api = api;

    [Fact]
    public async System.Threading.Tasks.Task A_demo_gets_its_own_account_with_sample_tasks_in_its_language()
    {
        var browser = _api.NewBrowser();

        var response = await browser.PostAsJsonAsync("/api/auth/demo", new { language = "es" });

        response.EnsureSuccessStatusCode();
        var user = await response.Content.ReadFromJsonAsync<UserInfoDto>();
        Assert.True(user!.IsDemo);
        var tasks = await browser.GetFromJsonAsync<List<JsonElement>>("/api/tasks/user");
        Assert.Equal(5, tasks!.Count);
        Assert.Equal("Renovar el pasaporte", tasks[0].GetProperty("title").GetString());

        // Two visitors never share a demo
        var other = await _api.NewBrowser().PostAsJsonAsync("/api/auth/demo", new { });
        Assert.NotEqual(user.Email, (await other.Content.ReadFromJsonAsync<UserInfoDto>())!.Email);
    }

    [Fact]
    public async System.Threading.Tasks.Task A_demo_cannot_set_a_password_but_can_be_deleted_without_one()
    {
        var browser = _api.NewBrowser();
        (await browser.PostAsJsonAsync("/api/auth/demo", new { })).EnsureSuccessStatusCode();

        var change = await browser.PutAsJsonAsync("/api/account/password", new { currentPassword = "x", newPassword = "Better456!" });
        var delete = await browser.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/account") { Content = JsonContent.Create(new { password = "" }) });

        Assert.Equal(HttpStatusCode.Forbidden, change.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async System.Threading.Tasks.Task Expired_demos_are_removed_with_their_tasks()
    {
        var old = _api.NewBrowser();
        var oldUser = await (await old.PostAsJsonAsync("/api/auth/demo", new { })).Content.ReadFromJsonAsync<UserInfoDto>();
        using (var scope = _api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Single(u => u.Email == oldUser!.Email).DemoExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        (await _api.NewBrowser().PostAsJsonAsync("/api/auth/demo", new { })).EnsureSuccessStatusCode();

        using var check = _api.Services.CreateScope();
        var context = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(context.Users.Any(u => u.Email == oldUser!.Email));
        Assert.Equal(HttpStatusCode.Unauthorized, (await old.PostAsync("/api/auth/refresh", null)).StatusCode);
    }
}

public class RateLimitTests
{
    [Fact]
    public async System.Threading.Tasks.Task Too_many_login_attempts_from_one_address_get_429()
    {
        await using var api = new ApiFactory { AuthPerMinute = 3 };
        var browser = api.NewBrowser();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            var response = await browser.PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "Wrong123!" });
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async System.Threading.Tasks.Task Each_visitor_behind_the_proxy_has_its_own_limit()
    {
        await using var api = new ApiFactory { AuthPerMinute = 1 };
        var browser = api.NewBrowser();

        async Task<HttpStatusCode> LoginFrom(string forwardedFor)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = "nobody@example.com", password = "Wrong123!" })
            };
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            return (await browser.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFrom("203.0.113.5:50001, 10.0.0.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFrom("198.51.100.7:50002"));
        // Same visitor on another connection (another port): same limit
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFrom("203.0.113.5:50003"));
    }
}
