using System.ComponentModel.DataAnnotations;

namespace ToDoListAppAPI.Models
{
    public class UpdateTaskDto
    {
        [Required]
        [MaxLength(100)]
        public string Title { get; set; }

        [MaxLength(400)]
        public string Description { get; set; }

        public bool Completed { get; set; }
    }
}
