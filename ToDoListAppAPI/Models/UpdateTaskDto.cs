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

        /// <summary>Left out (null), the task keeps how often it repeats.</summary>
        [EnumDataType(typeof(TaskRecurrence))]
        public TaskRecurrence? Recurrence { get; set; }

        /// <summary>
        /// The user's own date, so a recurring task completed late at night moves from their today, not the server's.
        /// Only trusted within a day of the server's date; left out, the server's date is used.
        /// </summary>
        public DateOnly? Today { get; set; }

        /// <summary>
        /// Undoes the task's last completion, as Undo does for a recurring task (which never stays completed,
        /// so sending completed = false would not say it). Reopening a completed task undoes it by itself.
        /// </summary>
        public bool UndoCompletion { get; set; }

        /// <summary>
        /// The whole checklist, first to last: items without an id are added, items left out are removed.
        /// Left out (null), the checklist stays as it is.
        /// </summary>
        [MaxLength(Subtask.MaxPerTask)]
        public List<SubtaskInput>? Subtasks { get; set; }
    }
}
