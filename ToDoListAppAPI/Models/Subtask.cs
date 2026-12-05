using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ToDoListAppAPI.Models
{
    /// <summary>One item of a task's checklist.</summary>
    public class Subtask
    {
        public const int MaxTitleLength = 200;
        /// <summary>Items one checklist can have.</summary>
        public const int MaxPerTask = 50;

        public int Id { get; set; }

        [Required]
        [MaxLength(MaxTitleLength)]
        public string Title { get; set; } = "";

        public bool Completed { get; set; }

        /// <summary>Place in the checklist: lower comes first.</summary>
        public int Position { get; set; }

        public int TaskId { get; set; }

        [JsonIgnore]
        public Task? Task { get; set; }
    }

    public record SubtaskDto(int Id, string Title, bool Completed)
    {
        public static SubtaskDto From(Subtask subtask) => new(subtask.Id, subtask.Title, subtask.Completed);
    }

    /// <summary>A checklist item sent with a task. Without an id it is new; with one, it is an item the task already has.</summary>
    public class SubtaskInput
    {
        public int? Id { get; set; }

        [Required]
        [MaxLength(Subtask.MaxTitleLength)]
        public string Title { get; set; } = "";

        public bool Completed { get; set; }
    }

    /// <summary>Ticks or unticks one checklist item.</summary>
    public class SubtaskStateDto
    {
        public bool Completed { get; set; }
    }
}
