using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ToDoListAppAPI.Models
{
    /// <summary>A label the user made, such as "Work" in blue. A task can have several.</summary>
    public class Label
    {
        public const int MaxNameLength = 30;
        /// <summary>Labels one account can have.</summary>
        public const int MaxPerUser = 50;

        public int Id { get; set; }

        [Required]
        [MaxLength(MaxNameLength)]
        public string Name { get; set; } = "";

        /// <summary>One of <see cref="LabelColors.All"/>; the app turns it into the actual shade.</summary>
        [Required]
        [MaxLength(20)]
        public string Color { get; set; } = "";

        public string UserId { get; set; } = "";

        [JsonIgnore]
        public List<Task> Tasks { get; set; } = [];
    }

    public static class LabelColors
    {
        public static readonly string[] All = ["red", "orange", "yellow", "green", "teal", "blue", "purple", "pink", "gray"];
    }

    /// <summary>How urgent a task is. Sent as a number, 0 to 3.</summary>
    public enum TaskPriority
    {
        None = 0,
        Low = 1,
        Medium = 2,
        High = 3
    }
}
