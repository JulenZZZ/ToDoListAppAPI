namespace ToDoListAppAPI.Repositories
{
    public interface ITaskRepository
    {
        Task<Models.Task?> GetByIdAsync(int id, string userId);
        Task<Models.Task> AddTaskAsyc(Models.Task task);
        Task<bool> DeleteTaskAsync(int id);
        Task<bool> UpdateTaskAsync(Models.Task task);
        Task<IEnumerable<Models.Task>> GetTasksByUserIdAsync(string? userId);
    }
}
