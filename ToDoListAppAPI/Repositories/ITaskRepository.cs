namespace ToDoListAppAPI.Repositories
{
    public interface ITaskRepository
    {
        Task<Models.Task?> GetByIdAsync(int id, string userId);
        Task<Models.Task> AddTaskAsyc(Models.Task task);
        /// <summary>Deletes the task only if it belongs to the user. False when not found or not theirs.</summary>
        Task<bool> DeleteTaskAsync(int id, string userId);
        Task<bool> UpdateTaskAsync(Models.Task task);
        Task<IEnumerable<Models.Task>> GetTasksByUserIdAsync(string? userId);
    }
}
