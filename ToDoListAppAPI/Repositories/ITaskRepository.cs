namespace ToDoListAppAPI.Repositories
{
    public interface ITaskRepository
    {
        Task<IEnumerable<Models.Task>> GetAllTasks();
        Task<Models.Task?> GetByIdAsync(int id);
        Task<Models.Task> AddTaskAsyc(Models.Task task);
        Task<bool> DeleteTaskAsync(int id);
        Task<bool> UpdateTaskAsync(Models.Task task);
        Task<IEnumerable<Models.Task>> GetTasksByUserIdAsync(string? userId);
    }
}
