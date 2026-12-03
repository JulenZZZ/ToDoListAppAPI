using System.ComponentModel.DataAnnotations;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Models.Auth
{
    /// <summary>What the frontend needs to know about the signed-in user.</summary>
    public record UserInfoDto(string Name, string Email, bool EmailConfirmed, bool IsDemo = false)
    {
        public static UserInfoDto From(User user) => new(user.Name, user.Email ?? "", user.EmailConfirmed, user.DemoExpiresAt != null);
    }

    public class DemoDto
    {
        /// <summary>Language of the sample tasks: en, es or pl.</summary>
        public string? Language { get; set; }
    }

    public record ServerFeaturesDto(bool Email);

    public class ForgotPasswordDto
    {
        [Required, EmailAddress]
        public string Email { get; set; } = "";

        /// <summary>Language of the email: en, es or pl.</summary>
        public string? Language { get; set; }
    }

    public class ResetPasswordDto
    {
        [Required]
        public string UserId { get; set; } = "";

        [Required]
        public string Token { get; set; } = "";

        [Required, MinLength(6)]
        public string NewPassword { get; set; } = "";
    }

    public class ConfirmEmailDto
    {
        [Required]
        public string UserId { get; set; } = "";

        [Required]
        public string Token { get; set; } = "";
    }

    public class UpdateNameDto
    {
        [Required, MaxLength(50)]
        public string Name { get; set; } = "";
    }

    public class ChangePasswordDto
    {
        [Required]
        public string CurrentPassword { get; set; } = "";

        [Required, MinLength(6)]
        public string NewPassword { get; set; } = "";
    }

    public class DeleteAccountDto
    {
        /// <summary>Required for real accounts; demo accounts have no password anyone knows.</summary>
        public string Password { get; set; } = "";
    }

    public class LanguageDto
    {
        public string? Language { get; set; }
    }
}
