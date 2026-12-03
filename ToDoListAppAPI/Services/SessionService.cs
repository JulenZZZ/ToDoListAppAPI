using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Services
{
    /// <summary>
    /// Sessions live in two HttpOnly cookies that page scripts cannot read:
    /// a short access token (JWT) sent to every /api call, and a refresh token sent only to /api/auth,
    /// which is replaced each time it is used.
    /// </summary>
    public class SessionService
    {
        public const string AccessCookie = "todo_access";
        public const string RefreshCookie = "todo_refresh";
        public static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(14);

        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly TimeProvider _time;

        public SessionService(AppDbContext context, IConfiguration configuration, TimeProvider time)
        {
            _context = context;
            _configuration = configuration;
            _time = time;
        }

        private DateTime Now => _time.GetUtcNow().UtcDateTime;

        /// <summary>Starts a new session for the user and writes both cookies.</summary>
        public async System.Threading.Tasks.Task SignInAsync(User user, HttpResponse response)
        {
            var refresh = await CreateRefreshTokenAsync(user.Id);
            WriteCookies(response, CreateAccessToken(user), refresh);
        }

        /// <summary>
        /// Swaps a valid refresh token for a new one and a new access token.
        /// Returns the user, or null when the token is unknown, expired or already used.
        /// </summary>
        public async Task<User?> RefreshAsync(string? refreshToken, HttpResponse response)
        {
            if (string.IsNullOrEmpty(refreshToken))
            {
                return null;
            }

            var hash = Hash(refreshToken);
            var stored = await _context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
            if (stored == null || !stored.IsActive(Now))
            {
                return null;
            }

            var user = await _context.Users.FindAsync(stored.UserId);
            if (user == null)
            {
                return null;
            }

            stored.RevokedAt = Now;
            var replacement = await CreateRefreshTokenAsync(user.Id);
            WriteCookies(response, CreateAccessToken(user), replacement);
            return user;
        }

        /// <summary>Ends this session: revokes its refresh token and clears the cookies.</summary>
        public async System.Threading.Tasks.Task SignOutAsync(string? refreshToken, HttpResponse response)
        {
            if (!string.IsNullOrEmpty(refreshToken))
            {
                var hash = Hash(refreshToken);
                var stored = await _context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
                if (stored != null && stored.RevokedAt == null)
                {
                    stored.RevokedAt = Now;
                    await _context.SaveChangesAsync();
                }
            }
            ClearCookies(response);
        }

        /// <summary>Ends every session of the user, for example after a password change.</summary>
        public async System.Threading.Tasks.Task RevokeAllAsync(string userId)
        {
            var now = Now;
            var active = await _context.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ToListAsync();
            active.ForEach(t => t.RevokedAt = now);
            // Expired and revoked tokens are no longer useful
            _context.RefreshTokens.RemoveRange(
                await _context.RefreshTokens.Where(t => t.UserId == userId && t.ExpiresAt < now).ToListAsync());
            await _context.SaveChangesAsync();
        }

        public void ClearCookies(HttpResponse response)
        {
            response.Cookies.Delete(AccessCookie, CookieOptions("/api", null));
            response.Cookies.Delete(RefreshCookie, CookieOptions("/api/auth", null));
        }

        public string CreateAccessToken(User user)
        {
            var jwt = _configuration.GetSection("Jwt");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!));
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(JwtRegisteredClaimNames.Email, user.Email ?? ""),
                new Claim("name", user.Name ?? ""),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };
            var token = new JwtSecurityToken(
                issuer: jwt["Issuer"],
                audience: jwt["Audience"],
                claims: claims,
                notBefore: Now,
                expires: Now.Add(AccessLifetime),
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private async Task<string> CreateRefreshTokenAsync(string userId)
        {
            var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
            _context.RefreshTokens.Add(new RefreshToken
            {
                UserId = userId,
                TokenHash = Hash(token),
                CreatedAt = Now,
                ExpiresAt = Now.Add(RefreshLifetime)
            });
            await _context.SaveChangesAsync();
            return token;
        }

        private void WriteCookies(HttpResponse response, string accessToken, string refreshToken)
        {
            response.Cookies.Append(AccessCookie, accessToken, CookieOptions("/api", Now.Add(AccessLifetime)));
            response.Cookies.Append(RefreshCookie, refreshToken, CookieOptions("/api/auth", Now.Add(RefreshLifetime)));
        }

        private static CookieOptions CookieOptions(string path, DateTime? expires) => new()
        {
            HttpOnly = true,
            Secure = true,
            // The web reaches the API through its own domain, so the cookies are never sent from other sites
            SameSite = SameSiteMode.Strict,
            Path = path,
            Expires = expires,
            IsEssential = true
        };

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
