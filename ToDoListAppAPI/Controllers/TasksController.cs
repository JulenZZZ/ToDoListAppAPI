using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Repositories;

namespace ToDoListAppAPI.Controllers
{
    [Route("api/[Controller]")]
    [ApiController]
    [Authorize]
    public class TasksController : Controller
    {
        private readonly ITaskRepository _taskRepository;
        private readonly TimeProvider _time;

        public TasksController(ITaskRepository taskRepository, TimeProvider? time = null)
        {
            _taskRepository = taskRepository;
            _time = time ?? TimeProvider.System;
        }

        [HttpGet("user")]
        public async Task<ActionResult<IEnumerable<TaskDto>>> GetUserTasks()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("Cannot obtain user from token");
            }

            var tasks = await _taskRepository.GetTasksByUserIdAsync(userId);
            return Ok(tasks.Select(TaskDto.From));
        }

        /// <summary>Completions per week for the last weeks, and streaks of days with something completed.</summary>
        /// <param name="today">The user's date (see <see cref="UpdateTaskDto.Today"/>).</param>
        [HttpGet("stats")]
        public async Task<ActionResult<CompletionStats>> GetStats([FromQuery] DateOnly? today)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }

            var days = await _taskRepository.GetCompletionDaysAsync(userId);
            return Ok(CompletionStats.From(days, Today(today)));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<TaskDto>> GetTaskById(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }

            var task = await _taskRepository.GetByIdAsync(id, userId);
            return task == null ? NotFound() : Ok(TaskDto.From(task));
        }

        [HttpPost]
        public async Task<ActionResult<TaskDto>> InsertTask([FromBody] CreateTaskDto taskDto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }

            var labels = await _taskRepository.FindLabelsAsync(userId, taskDto.LabelIds);
            if (labels == null)
            {
                return UnknownLabel();
            }

            var task = new Models.Task
            {
                Title = taskDto.Title,
                Description = taskDto.Description,
                DueDate = taskDto.DueDate,
                Priority = taskDto.Priority,
                Recurrence = taskDto.Recurrence,
                Labels = labels,
                Subtasks = taskDto.Subtasks
                    .Select((item, index) => new Subtask { Title = item.Title.Trim(), Completed = item.Completed, Position = index })
                    .ToList(),
                Completed = false,
                UserId = userId
            };
            await _taskRepository.AddTaskAsyc(task);

            return CreatedAtAction(nameof(GetTaskById), new { id = task.Id }, TaskDto.From(task));
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> DeleteTaskById(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }

            // 404 for both a missing task and another user's task, so ids of others' tasks are not revealed
            var result = await _taskRepository.DeleteTaskAsync(id, userId);
            return result ? Ok(new { message = "Task deleted" }) : NotFound();
        }

        /// <summary>Saves the order of the user's tasks: the body lists their ids, first to last.</summary>
        [HttpPut("order")]
        public async Task<ActionResult> ReorderTasks([FromBody] List<int> taskIds)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }
            if (taskIds == null || taskIds.Count > 1000)
            {
                return BadRequest();
            }

            await _taskRepository.ReorderAsync(userId, taskIds);
            return NoContent();
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<TaskDto>> UpdateTask(int id, [FromBody] UpdateTaskDto taskDto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }

            // Only the owner's task is found, so another user's task gives 404 too
            var taskInDb = await _taskRepository.GetByIdAsync(id, userId);
            if (taskInDb == null)
            {
                return NotFound();
            }

            if (taskDto.Subtasks != null && !ReplaceChecklist(taskInDb, taskDto.Subtasks))
            {
                return BadRequest(new { code = "unknown_subtask" });
            }

            if (taskDto.LabelIds != null)
            {
                var labels = await _taskRepository.FindLabelsAsync(userId, taskDto.LabelIds);
                if (labels == null)
                {
                    return UnknownLabel();
                }
                taskInDb.Labels.Clear();
                taskInDb.Labels.AddRange(labels);
            }

            var completing = taskDto.Completed && !taskInDb.Completed;
            var reopening = !taskDto.Completed && taskInDb.Completed;
            taskInDb.Title = taskDto.Title;
            taskInDb.Description = taskDto.Description;
            taskInDb.Completed = taskDto.Completed;
            taskInDb.DueDate = taskDto.DueDate;
            taskInDb.Priority = taskDto.Priority ?? taskInDb.Priority;
            taskInDb.Recurrence = taskDto.Recurrence ?? taskInDb.Recurrence;

            var today = Today(taskDto.Today);
            if (completing)
            {
                _taskRepository.AddCompletion(new TaskCompletion
                {
                    UserId = userId,
                    TaskId = taskInDb.Id,
                    CompletedOn = today,
                    CompletedAt = _time.GetUtcNow().UtcDateTime
                });
            }
            else if (reopening || taskDto.UndoCompletion)
            {
                await _taskRepository.RemoveLastCompletionAsync(taskInDb.Id);
            }

            // A recurring task is never done for good: it stays pending, on its next date, with its checklist cleared
            if (completing && taskInDb.Recurrence != TaskRecurrence.None)
            {
                taskInDb.Completed = false;
                taskInDb.DueDate = Recurrences.Next(taskInDb.Recurrence, taskInDb.DueDate, today);
                taskInDb.Subtasks.ForEach(s => s.Completed = false);
            }

            var updated = await _taskRepository.UpdateTaskAsync(taskInDb);
            if (!updated)
            {
                return StatusCode(500, "Task couldnt update");
            }

            return Ok(TaskDto.From(taskInDb));
        }

        /// <summary>Ticks or unticks one item of the user's task, without sending the whole task.</summary>
        [HttpPut("{taskId}/subtasks/{subtaskId}")]
        public async Task<ActionResult<SubtaskDto>> SetSubtaskState(int taskId, int subtaskId, [FromBody] SubtaskStateDto state)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }

            var task = await _taskRepository.GetByIdAsync(taskId, userId);
            var subtask = task?.Subtasks.FirstOrDefault(s => s.Id == subtaskId);
            if (subtask == null)
            {
                return NotFound();
            }

            subtask.Completed = state.Completed;
            await _taskRepository.SaveChangesAsync();
            return Ok(SubtaskDto.From(subtask));
        }

        /// <summary>
        /// Makes the task's checklist match the list sent: keeps and updates the items it names by id,
        /// adds the ones without an id and removes the rest. False if an id is not one of the task's items.
        /// </summary>
        private static bool ReplaceChecklist(Models.Task task, IReadOnlyList<SubtaskInput> items)
        {
            var current = task.Subtasks.ToDictionary(s => s.Id);
            if (items.Any(item => item.Id is int id && !current.ContainsKey(id)))
            {
                return false;
            }

            var kept = items.Where(item => item.Id != null).Select(item => item.Id!.Value).ToHashSet();
            task.Subtasks.RemoveAll(s => !kept.Contains(s.Id));
            foreach (var (item, index) in items.Select((item, index) => (item, index)))
            {
                var subtask = item.Id is int id ? current[id] : new Subtask();
                subtask.Title = item.Title.Trim();
                subtask.Completed = item.Completed;
                subtask.Position = index;
                if (item.Id == null)
                {
                    task.Subtasks.Add(subtask);
                }
            }
            return true;
        }

        /// <summary>The user's date if it is within a day of the server's (time zones differ by less), else the server's.</summary>
        private DateOnly Today(DateOnly? userToday)
        {
            var serverToday = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
            return userToday is DateOnly day && Math.Abs(day.DayNumber - serverToday.DayNumber) <= 1 ? day : serverToday;
        }

        /// <summary>A label id that does not exist or belongs to someone else.</summary>
        private BadRequestObjectResult UnknownLabel() => BadRequest(new { code = "unknown_label" });
    }
}
