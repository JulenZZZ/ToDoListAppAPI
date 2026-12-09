namespace ToDoListAppAPI.Repositories
{
    public interface ITaskRepository
    {
        Task<Models.Task?> GetByIdAsync(int id, string userId);
        Task<Models.Task> AddTaskAsyc(Models.Task task);
        /// <summary>Deletes the task only if it belongs to the user. False when not found or not theirs.</summary>
        Task<bool> DeleteTaskAsync(int id, string userId);
        Task<bool> UpdateTaskAsync(Models.Task task);
        /// <summary>Records that the user completed the task; saved with the task.</summary>
        void AddCompletion(Models.TaskCompletion completion);
        /// <summary>Forgets the task's most recent completion, if it has one; saved with the task.</summary>
        System.Threading.Tasks.Task RemoveLastCompletionAsync(int taskId);
        /// <summary>The day of each of the user's completions.</summary>
        Task<List<DateOnly>> GetCompletionDaysAsync(string userId);
        /// <summary>Saves changes made to tasks loaded from this repository, such as their checklist items.</summary>
        System.Threading.Tasks.Task SaveChangesAsync();
        /// <summary>The user's labels with these ids, or null if any is missing or belongs to someone else.</summary>
        Task<List<Models.Label>?> FindLabelsAsync(string userId, IEnumerable<int> labelIds);
        Task<IEnumerable<Models.Task>> GetTasksByUserIdAsync(string? userId);
        /// <summary>Saves the user's order: each listed task gets its index as position. Ids of other users are ignored.</summary>
        System.Threading.Tasks.Task ReorderAsync(string userId, IReadOnlyList<int> taskIds);
    }
}
