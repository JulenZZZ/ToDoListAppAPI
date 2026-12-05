using System.ComponentModel.DataAnnotations;

namespace ToDoListAppAPI.Models
{
    /// <summary>A task as the API returns it.</summary>
    public record TaskDto(
        int Id,
        string Title,
        string Description,
        bool Completed,
        DateOnly? DueDate,
        int Position,
        TaskPriority Priority,
        TaskRecurrence Recurrence,
        IReadOnlyList<int> LabelIds,
        IReadOnlyList<SubtaskDto> Subtasks)
    {
        public static TaskDto From(Task task) => new(
            task.Id,
            task.Title,
            task.Description,
            task.Completed,
            task.DueDate,
            task.Position,
            task.Priority,
            task.Recurrence,
            task.Labels.Select(l => l.Id).Order().ToList(),
            task.Subtasks.OrderBy(s => s.Position).ThenBy(s => s.Id).Select(SubtaskDto.From).ToList());
    }

    public class CreateTaskDto
    {
        /// <summary>Labels one task can have.</summary>
        public const int MaxLabels = 10;

        [Required]
        [MaxLength(100)]
        public string Title { get; set; } = "";

        [Required(AllowEmptyStrings = true)]
        [MaxLength(400)]
        public string Description { get; set; } = "";

        public DateOnly? DueDate { get; set; }

        [EnumDataType(typeof(TaskPriority))]
        public TaskPriority Priority { get; set; }

        [EnumDataType(typeof(TaskRecurrence))]
        public TaskRecurrence Recurrence { get; set; }

        [MaxLength(MaxLabels)]
        public List<int> LabelIds { get; set; } = [];

        /// <summary>The checklist, first to last. Ids are ignored: every item is new.</summary>
        [MaxLength(Subtask.MaxPerTask)]
        public List<SubtaskInput> Subtasks { get; set; } = [];
    }

    /// <summary>Request body for a label: its name and one of <see cref="LabelColors.All"/>.</summary>
    public class LabelDto
    {
        [Required]
        [MaxLength(Label.MaxNameLength)]
        public string Name { get; set; } = "";

        [Required]
        public string Color { get; set; } = "";
    }

    public record LabelResponse(int Id, string Name, string Color)
    {
        public static LabelResponse From(Label label) => new(label.Id, label.Name, label.Color);
    }
}
