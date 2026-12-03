using System.ComponentModel.DataAnnotations;

namespace ToDoListAppAPI.Models
{
    public class UpdateTaskDto
    {
        [Required]
        [MaxLength(100)]
        public string Title { get; set; }

        // An empty description is valid; only null is rejected (no database change needed)
        [Required(AllowEmptyStrings = true)]
        [MaxLength(400)]
        public string Description { get; set; }

        public bool Completed { get; set; }

        public DateOnly? DueDate { get; set; }
    }
}
