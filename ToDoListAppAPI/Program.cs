using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Repositories;
using ToDoListAppAPI.Services;

namespace ToDoListAppAPI
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);


            var jwtSettings = builder.Configuration.GetSection("Jwt");
            var secretKey = jwtSettings["Key"];
            var issuer = jwtSettings["Issuer"];
            var audience = jwtSettings["Audience"];

            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseSqlServer(
                    builder.Configuration.GetConnectionString("DatabaseConnection"),
                    sqlOptions => {
                        sqlOptions.EnableRetryOnFailure();
                        sqlOptions.CommandTimeout(60);
                    }));

            builder.Services.AddIdentity<User, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // Five wrong passwords lock the account for five minutes
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();
            // Reset and verification links stay valid for three hours
            builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(3));

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = issuer,
                    ValidAudience = audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey!)),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
                options.Events = new JwtBearerEvents
                {
                    // The web sends the token in an HttpOnly cookie; an Authorization header still works for tools
                    OnMessageReceived = context =>
                    {
                        if (string.IsNullOrEmpty(context.Request.Headers.Authorization))
                        {
                            context.Token = context.Request.Cookies[SessionService.AccessCookie];
                        }
                        return System.Threading.Tasks.Task.CompletedTask;
                    }
                };
            });
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddScoped<SessionService>();
            builder.Services.AddScoped<DemoService>();
            builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
            builder.Services.AddHttpClient<IEmailService, ResendEmailService>();
            builder.Services.AddAppRateLimits(builder.Configuration);
            builder.Services.AddAuthorization();
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo { Title = "ToDoListAppAPI", Version = "v1" });

                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.ApiKey,
                    Scheme = "Bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Paste the JWT as: Bearer {token}"
                });

                options.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                new OpenApiSecurityScheme
                {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
                    },
                Array.Empty<string>()
                }
                    });
                });
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowFrontend", builder =>
                {
                    builder.WithOrigins(
                        "https://www.todolistapp.dev",
                        "https://todolistapp.dev",
                        "https://to-do-list-app-angular-frontend.vercel.app")
                    .AllowAnyMethod()
                    .AllowAnyHeader();
                });
            });
            builder.Services.AddScoped<ITaskRepository, TaskRepository>();
            // Default log providers (console included). Not cleared: on App Service a hosting extension adds the
            // provider that writes to "App Service logs", and clearing would remove it.
            var app = builder.Build();
            

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }
            app.UseHttpsRedirection();
            app.UseExceptionHandler("/error");
            app.UseCors("AllowFrontend");
            // Answers are personal: no proxy or browser may keep a copy
            app.Use(async (context, next) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                await next();
            });
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseRateLimiter();
            app.MapControllers();
            app.MapGet("/", () => "Hello World!");
            app.Map("/error", () => Results.Problem("Something went wrong"));
            app.MapGet("/ping-db", async (AppDbContext dbContext) =>
                // Says only whether the database answers; error details stay in the server log
                await dbContext.Database.CanConnectAsync()
                    ? Results.Ok("Database connection OK.")
                    : Results.Problem("The database is not reachable."));


            app.Run();
        }
    }
}
