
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
            // A new task goes first in the user's order
            var first = await _context.Tasks.Where(t => t.UserId == task.UserId).MinAsync(t => (int?)t.Position);
            task.Position = (first ?? 0) - 1;
            await _context.Tasks.AddAsync(task);
            await _context.SaveChangesAsync();

            return task;
        }

        public async Task<bool> DeleteTaskAsync(int id, string userId)
        {
            // Only the owner's task matches, so another user's task looks the same as a missing one
            var taskInDb = await _context.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

            if (taskInDb == null)
            {
                return false;
            }

            _context.Tasks.Remove(taskInDb);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<Models.Task?> GetByIdAsync(int id, string userId)
        {
            return await _context.Tasks
                .Include(t => t.Labels)
                .Include(t => t.Subtasks)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);
        }

        public async Task<IEnumerable<Models.Task>> GetTasksByUserIdAsync(string? userId)
        {
            // The user's order; among equal positions, newest first
            return await _context.Tasks.Where(t => t.UserId == userId)
                .Include(t => t.Labels)
                .Include(t => t.Subtasks)
                .AsSplitQuery()
                .OrderBy(t => t.Position)
                .ThenByDescending(t => t.Id)
                .ToListAsync();
        }

        public async System.Threading.Tasks.Task ReorderAsync(string userId, IReadOnlyList<int> taskIds)
        {
            var positions = taskIds.Distinct().Select((id, index) => (id, index)).ToDictionary(p => p.id, p => p.index);
            var tasks = await _context.Tasks
                .Where(t => t.UserId == userId && positions.Keys.Contains(t.Id))
                .ToListAsync();
            foreach (var task in tasks)
            {
                task.Position = positions[task.Id];
            }
            await _context.SaveChangesAsync();
        }

        public System.Threading.Tasks.Task SaveChangesAsync() => _context.SaveChangesAsync();

        public void AddCompletion(Models.TaskCompletion completion) => _context.TaskCompletions.Add(completion);

        public async System.Threading.Tasks.Task RemoveLastCompletionAsync(int taskId)
        {
            var last = await _context.TaskCompletions
                .Where(c => c.TaskId == taskId)
                .OrderByDescending(c => c.CompletedAt).ThenByDescending(c => c.Id)
                .FirstOrDefaultAsync();
            if (last != null)
            {
                _context.TaskCompletions.Remove(last);
            }
        }

        public Task<List<DateOnly>> GetCompletionDaysAsync(string userId) =>
            _context.TaskCompletions.Where(c => c.UserId == userId).Select(c => c.CompletedOn).ToListAsync();

        public async Task<List<Models.Label>?> FindLabelsAsync(string userId, IEnumerable<int> labelIds)
        {
            var ids = labelIds.Distinct().ToList();
            var labels = await _context.Labels.Where(l => l.UserId == userId && ids.Contains(l.Id)).ToListAsync();
            return labels.Count == ids.Count ? labels : null;
        }

        public async Task<bool> UpdateTaskAsync(Models.Task task)
        {
            try { 
                var existingTask = await _context.Tasks.FindAsync(task.Id);

                if (existingTask == null)
                {
                    throw new KeyNotFoundException($"Task with ID: {task.Id} not found.");
                }
                //updating each allowed field to avoid error with EF instance tracking
                existingTask.Title = task.Title;
                existingTask.Description = task.Description;
                existingTask.Completed = task.Completed;
                existingTask.DueDate = task.DueDate;
                existingTask.Priority = task.Priority;
                existingTask.Recurrence = task.Recurrence;
                existingTask.UserId = task.UserId;

                // Saving a task without changes writes no rows, and that is still a success
                await _context.SaveChangesAsync();
                return true;
            }
            catch(Exception e)
            {
                Console.WriteLine("ERROR UPDATING: ", e.Message);
                throw;
            }

        }
    }
}
