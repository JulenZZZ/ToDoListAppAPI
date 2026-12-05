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
        /// <summary>Optional deadline (a calendar date, no time zone).</summary>
        public DateOnly? DueDate { get; set; }
        /// <summary>Place in the user's own order: lower comes first. Set by the API, not by clients.</summary>
        public int Position { get; set; }
        public TaskPriority Priority { get; set; } = TaskPriority.None;
        public TaskRecurrence Recurrence { get; set; } = TaskRecurrence.None;
        public string? UserId { get; set; }

        [JsonIgnore]
        [ValidateNever]
        [ForeignKey("UserId")]
        public User? User { get; set; }

        [JsonIgnore]
        [ValidateNever]
        public List<Label> Labels { get; set; } = [];

        /// <summary>The task's checklist, in no particular order: sort by Position.</summary>
        [JsonIgnore]
        [ValidateNever]
        public List<Subtask> Subtasks { get; set; } = [];
    }
}
