using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Models.Auth;
using ToDoListAppAPI.Services;

namespace ToDoListAppAPI.Controllers
{
    /// <summary>The signed-in user's own account.</summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AccountController : ControllerBase
    {
        private readonly UserManager<User> _userManager;
        private readonly SessionService _sessions;
        private readonly IEmailService _email;
        private readonly AppDbContext _context;

        public AccountController(UserManager<User> userManager, SessionService sessions, IEmailService email, AppDbContext context)
        {
            _userManager = userManager;
            _sessions = sessions;
            _email = email;
            _context = context;
        }

        [HttpPut("name")]
        public async Task<ActionResult<UserInfoDto>> UpdateName([FromBody] UpdateNameDto model)
        {
            var user = await CurrentUserAsync();
            if (user == null)
            {
                return Unauthorized();
            }

            var name = model.Name.Trim();
            if (name.Length == 0)
            {
                return BadRequest();
            }
            user.Name = name;
            var result = await _userManager.UpdateAsync(user);
            return result.Succeeded ? Info(user) : BadRequest(result.Errors);
        }

        /// <summary>Changes the password and signs out every other session.</summary>
        [HttpPut("password")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto model)
        {
            var user = await CurrentUserAsync();
            if (user == null)
            {
                return Unauthorized();
            }

            if (user.DemoExpiresAt != null)
            {
                return DemoOnly();
            }

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            await _sessions.RevokeAllAsync(user.Id);
            await _sessions.SignInAsync(user, Response);
            return NoContent();
        }

        [HttpPost("verification-email")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<IActionResult> SendVerificationEmail([FromBody] LanguageDto model)
        {
            var user = await CurrentUserAsync();
            if (user == null)
            {
                return Unauthorized();
            }
            if (user.DemoExpiresAt != null)
            {
                return DemoOnly();
            }
            if (user.EmailConfirmed)
            {
                return Conflict(new { code = "already_confirmed" });
            }
            if (!_email.Enabled)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "email_disabled" });
            }

            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            await _email.SendVerificationAsync(user.Email!, user.Name, user.Id, token, model.Language);
            return Accepted();
        }

        /// <summary>Everything stored about the user, as a JSON file.</summary>
        [HttpGet("export")]
        public async Task<IActionResult> Export()
        {
            var user = await CurrentUserAsync();
            if (user == null)
            {
                return Unauthorized();
            }

            var stored = await _context.Tasks
                .Where(t => t.UserId == user.Id)
                .Include(t => t.Labels)
                .Include(t => t.Subtasks)
                .AsSplitQuery()
                .OrderBy(t => t.Position).ThenByDescending(t => t.Id)
                .ToListAsync();
            var tasks = stored.Select(t => new
            {
                t.Title,
                t.Description,
                t.Completed,
                t.DueDate,
                Priority = t.Priority.ToString().ToLowerInvariant(),
                Repeats = t.Recurrence.ToString().ToLowerInvariant(),
                Labels = t.Labels.Select(l => l.Name).Order().ToList(),
                Checklist = t.Subtasks.OrderBy(s => s.Position).ThenBy(s => s.Id).Select(s => new { s.Title, s.Completed }).ToList()
            });
            var labels = await _context.Labels
                .Where(l => l.UserId == user.Id)
                .OrderBy(l => l.Name)
                .Select(l => new { l.Name, l.Color })
                .ToListAsync();
            var completions = await _context.TaskCompletions
                .Where(c => c.UserId == user.Id)
                .OrderBy(c => c.CompletedAt)
                .Select(c => new { c.CompletedOn, Task = c.Task == null ? null : c.Task.Title })
                .ToListAsync();
            var data = new
            {
                exportedAt = DateTime.UtcNow,
                account = new { user.Name, user.Email, user.EmailConfirmed },
                labels,
                tasks,
                completions
            };
            var json = JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
            return File(json, "application/json", "todolistapp-data.json");
        }

        /// <summary>Deletes the account, its tasks and its sessions. Needs the password.</summary>
        [HttpDelete]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountDto model)
        {
            var user = await CurrentUserAsync();
            if (user == null)
            {
                return Unauthorized();
            }
            if (user.DemoExpiresAt == null && !await _userManager.CheckPasswordAsync(user, model.Password))
            {
                return BadRequest(new[] { new { code = "PasswordMismatch", description = "Incorrect password." } });
            }

            _context.Tasks.RemoveRange(_context.Tasks.Where(t => t.UserId == user.Id));
            _context.Labels.RemoveRange(_context.Labels.Where(l => l.UserId == user.Id));
            _context.TaskCompletions.RemoveRange(_context.TaskCompletions.Where(c => c.UserId == user.Id));
            _context.RefreshTokens.RemoveRange(_context.RefreshTokens.Where(t => t.UserId == user.Id));
            await _context.SaveChangesAsync();
            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            _sessions.ClearCookies(Response);
            return NoContent();
        }

        /// <summary>Demo accounts have no password anyone knows and no real email.</summary>
        private ObjectResult DemoOnly() => StatusCode(StatusCodes.Status403Forbidden, new { code = "demo_account" });

        private async Task<User?> CurrentUserAsync() =>
            await _userManager.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");

        private static UserInfoDto Info(User user) => UserInfoDto.From(user);
    }
}
