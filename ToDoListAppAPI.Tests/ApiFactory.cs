using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Services;

namespace ToDoListAppAPI.Tests;

/// <summary>The whole API in memory: real Identity, cookies and rate limits, an in-memory database and no real email.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _database = Guid.NewGuid().ToString();
    public int AuthPerMinute { get; init; } = 1000;
    public FakeEmailService Email { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "test-signing-key-that-is-long-enough-for-hmac-sha256");
        builder.UseSetting("Jwt:Issuer", "ToDoListAppAPI");
        builder.UseSetting("Jwt:Audience", "ToDoListApp");
        builder.UseSetting("ConnectionStrings:DatabaseConnection", "not-used");
        builder.UseSetting("RateLimits:AuthPerMinute", AuthPerMinute.ToString());
        builder.ConfigureServices(services =>
        {
            var sqlServer = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                d.ServiceType == typeof(DbContextOptions) ||
                (d.ServiceType.IsGenericType && d.ServiceType.Name.StartsWith("IDbContextOptionsConfiguration"))).ToList();
            foreach (var descriptor in sqlServer)
            {
                services.Remove(descriptor);
            }
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_database));
            services.AddSingleton<IEmailService>(Email);
        });
    }

    /// <summary>A browser-like client: HTTPS (the cookies are Secure) and its own cookie jar.</summary>
    public HttpClient NewBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });

    public async Task<HttpClient> RegisteredBrowser(string email, string password = "Secret123!")
    {
        var browser = NewBrowser();
        var response = await browser.PostAsJsonAsync("/api/auth/register", new { name = "Ana", email, password });
        response.EnsureSuccessStatusCode();
        return browser;
    }
}

public class FakeEmailService : IEmailService
{
    public bool Enabled => true;
    public List<(string Kind, string To, string UserId, string Token)> Sent { get; } = [];

    public System.Threading.Tasks.Task SendVerificationAsync(string to, string name, string userId, string token, string? language)
    {
        lock (Sent) Sent.Add(("verify", to, userId, token));
        return System.Threading.Tasks.Task.CompletedTask;
    }

    public System.Threading.Tasks.Task SendPasswordResetAsync(string to, string name, string userId, string token, string? language)
    {
        lock (Sent) Sent.Add(("reset", to, userId, token));
        return System.Threading.Tasks.Task.CompletedTask;
    }
}
