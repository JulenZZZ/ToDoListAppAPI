using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace ToDoListAppAPI.Models
{
    public class Task
    {
        public int Id { get; set; }
        [Required]
        [MaxLength(100)]
        public string Title { get; set; }
        // An empty description is valid; only null is rejected (no database change needed)
        [Required(AllowEmptyStrings = true)]
        [MaxLength(400)]
        public string Description { get; set; }
        public bool Completed { get; set; } = false;
        public string? UserId { get; set; }

        [JsonIgnore]
        [ValidateNever]
        [ForeignKey("UserId")]
        public User? User { get; set; }
    }
}
