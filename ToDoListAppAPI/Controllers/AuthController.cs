using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Models.Auth;
using ToDoListAppAPI.Services;

namespace ToDoListAppAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly SessionService _sessions;
        private readonly IEmailService _email;
        private readonly ILogger<AuthController> _logger;
        private readonly DemoService _demo;

        public AuthController(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            SessionService sessions,
            IEmailService email,
            ILogger<AuthController> logger,
            DemoService demo)
        {
            _demo = demo;
            _userManager = userManager;
            _signInManager = signInManager;
            _sessions = sessions;
            _email = email;
            _logger = logger;
        }

        /// <summary>What this server can do, so the web can hide options that are not available.</summary>
        [HttpGet("features")]
        public ServerFeaturesDto Features() => new(_email.Enabled);

        /// <summary>Creates the account and signs the user in.</summary>
        [HttpPost("register")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<ActionResult<UserInfoDto>> Register([FromBody] RegisterDto model)
        {
            var user = new User { UserName = model.Email, Email = model.Email, Name = model.Name.Trim() };
            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            await SendVerificationAsync(user, model.Language);
            await _sessions.SignInAsync(user, Response);
            return Info(user);
        }

        [HttpPost("login")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<ActionResult<UserInfoDto>> Login([FromBody] LoginDto model)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                return Unauthorized(new { code = "invalid_credentials" });
            }

            // Five wrong passwords lock the account for a few minutes
            var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);
            if (result.IsLockedOut)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new { code = "locked_out" });
            }
            if (!result.Succeeded)
            {
                return Unauthorized(new { code = "invalid_credentials" });
            }

            await _sessions.SignInAsync(user, Response);
            return Info(user);
        }

        /// <summary>Signs in to a new demo account with sample tasks, deleted after a day.</summary>
        [HttpPost("demo")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<ActionResult<UserInfoDto>> Demo([FromBody] DemoDto? model)
        {
            var user = await _demo.CreateAsync(model?.Language);
            await _sessions.SignInAsync(user, Response);
            return Info(user);
        }

        /// <summary>Renews the session with the refresh cookie. 401 when it is missing, used or expired.</summary>
        [HttpPost("refresh")]
        [EnableRateLimiting(RateLimits.Refresh)]
        public async Task<ActionResult<UserInfoDto>> Refresh()
        {
            var user = await _sessions.RefreshAsync(Request.Cookies[SessionService.RefreshCookie], Response);
            if (user == null)
            {
                _sessions.ClearCookies(Response);
                return Unauthorized();
            }
            return Info(user);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            await _sessions.SignOutAsync(Request.Cookies[SessionService.RefreshCookie], Response);
            return NoContent();
        }

        [HttpGet("me")]
        [Authorize]
        public async Task<ActionResult<UserInfoDto>> Me()
        {
            var user = await _userManager.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "");
            return user == null ? Unauthorized() : Info(user);
        }

        /// <summary>Emails a reset link. Always answers the same, so it does not reveal which emails have accounts.</summary>
        [HttpPost("forgot-password")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto model)
        {
            if (!_email.Enabled)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "email_disabled" });
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user != null)
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                try
                {
                    await _email.SendPasswordResetAsync(user.Email!, user.Name, user.Id, token, model.Language);
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e, "Password reset email failed");
                }
            }
            return Accepted();
        }

        [HttpPost("reset-password")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto model)
        {
            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null)
            {
                return BadRequest(new[] { new { code = "InvalidToken", description = "Invalid token." } });
            }

            var result = await _userManager.ResetPasswordAsync(user, model.Token, model.NewPassword);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            // Whoever had the old password loses access, and a lockout no longer applies
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            await _sessions.RevokeAllAsync(user.Id);
            return NoContent();
        }

        [HttpPost("confirm-email")]
        [EnableRateLimiting(RateLimits.Auth)]
        public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailDto model)
        {
            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null)
            {
                return BadRequest(new[] { new { code = "InvalidToken", description = "Invalid token." } });
            }

            var result = await _userManager.ConfirmEmailAsync(user, model.Token);
            return result.Succeeded ? NoContent() : BadRequest(result.Errors);
        }

        private async System.Threading.Tasks.Task SendVerificationAsync(User user, string? language)
        {
            if (!_email.Enabled)
            {
                return;
            }
            try
            {
                var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                await _email.SendVerificationAsync(user.Email!, user.Name, user.Id, token, language);
            }
            catch (Exception e)
            {
                // The account works without it; the user can ask for the email again from the profile
                _logger.LogWarning(e, "Verification email failed");
            }
        }

        private static UserInfoDto Info(User user) => UserInfoDto.From(user);
    }
}
