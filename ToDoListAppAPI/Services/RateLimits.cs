using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace ToDoListAppAPI.Services
{
    /// <summary>Limits per client IP on the endpoints attackers would hammer: login, register and password reset.</summary>
    public static class RateLimits
    {
        public const string Auth = "auth";
        public const string Refresh = "refresh";

        public static IServiceCollection AddAppRateLimits(this IServiceCollection services, IConfiguration configuration)
        {
            var authPerMinute = configuration.GetValue("RateLimits:AuthPerMinute", 10);
            var refreshPerMinute = configuration.GetValue("RateLimits:RefreshPerMinute", 30);

            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, token) =>
                {
                    context.HttpContext.Response.Headers.RetryAfter = "60";
                    await context.HttpContext.Response.WriteAsJsonAsync(new { code = "too_many_requests" }, token);
                };
                options.AddPolicy(Auth, context => PerClient(context, authPerMinute));
                options.AddPolicy(Refresh, context => PerClient(context, refreshPerMinute));
            });
        }

        private static RateLimitPartition<string> PerClient(HttpContext context, int perMinute) =>
            RateLimitPartition.GetFixedWindowLimiter(ClientIp(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = perMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });

        /// <summary>
        /// The visitor's address. Behind the Vercel proxy the connection comes from Vercel, which passes the
        /// visitor in X-Real-IP or first in X-Forwarded-For (Azure adds the port). A forged header only dodges
        /// this limit; the account lockout still applies.
        /// </summary>
        public static string ClientIp(HttpContext context)
        {
            var realIp = context.Request.Headers["X-Real-IP"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(realIp))
            {
                return realIp.Trim();
            }
            var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim();
            if (!string.IsNullOrEmpty(forwarded))
            {
                return WithoutPort(forwarded);
            }
            return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }

        private static string WithoutPort(string address)
        {
            if (address.StartsWith('['))
            {
                var end = address.IndexOf(']');
                return end > 0 ? address[1..end] : address;
            }
            // IPv4 with a port has one colon; a bare IPv6 address has several
            return address.Count(c => c == ':') == 1 ? address[..address.IndexOf(':')] : address;
        }
    }
}
