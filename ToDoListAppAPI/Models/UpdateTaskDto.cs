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

        /// <summary>Left out (null), the task keeps its priority: completing a task sends only the fields above.</summary>
        [EnumDataType(typeof(TaskPriority))]
        public TaskPriority? Priority { get; set; }

        /// <summary>The task's labels, replacing the ones it has. Left out (null), they stay as they are.</summary>
        [MaxLength(CreateTaskDto.MaxLabels)]
        public List<int>? LabelIds { get; set; }
    }
}
