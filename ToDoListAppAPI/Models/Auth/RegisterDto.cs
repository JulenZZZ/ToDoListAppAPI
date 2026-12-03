using System.ComponentModel.DataAnnotations;

namespace ToDoListAppAPI.Models.Auth
{
    public class RegisterDto
    {
        [Required, MaxLength(50)]
        public string Name { get; set; }

        [Required, EmailAddress]
        public string Email { get; set; }

        [Required, MinLength(6)]
        public string Password { get; set; }

        /// <summary>Language of the welcome email: en, es or pl.</summary>
        public string? Language { get; set; }
    }
}
