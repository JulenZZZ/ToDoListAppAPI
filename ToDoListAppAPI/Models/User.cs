using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace ToDoListAppAPI.Models
{
    public class User: IdentityUser
    {
        [Required]
        [MaxLength(50)]
        public string Name { get; set; }

        /// <summary>Set only on demo accounts: when they are deleted. Null for real accounts.</summary>
        public DateTime? DemoExpiresAt { get; set; }


    }
}
