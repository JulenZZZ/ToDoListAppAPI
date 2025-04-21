
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Data;

namespace ToDoListAppAPI.Repositories
{
    public class TaskRepository : ITaskRepository
    {
        private readonly AppDbContext _context;

        public TaskRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Models.Task> AddTaskAsyc(Models.Task task)
        {
            await _context.Tasks.AddAsync(task);
            await _context.SaveChangesAsync();

            return task;
        }

        public async Task<bool> DeleteTaskAsync(int id)
        {
            var taskInDb = await _context.Tasks.FindAsync(id);

            if (taskInDb == null)
            {
                throw new KeyNotFoundException($"Task with ID: {id} not found");
            }

            _context.Tasks.Remove(taskInDb);
            return await _context.SaveChangesAsync() > 0;


        }

        public async Task<IEnumerable<Models.Task>> GetAllTasks()
        {
            return await _context.Tasks.ToListAsync();
        }

        public async Task<Models.Task?> GetByIdAsync(int id)
        {
            return await _context.Tasks.FindAsync(id);
        }

        public async Task<IEnumerable<Models.Task>> GetTasksByUserIdAsync(string? userId)
        {
            return await _context.Tasks.Where(t => t.UserId == userId)
            .ToListAsync();
        }

        public async Task<bool> UpdateTaskAsync(Models.Task task)
        {
            _context.Tasks.Update(task);
            return await _context.SaveChangesAsync() > 0;

        }
    }
}
