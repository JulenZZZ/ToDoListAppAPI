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

        public TasksController(ITaskRepository taskRepository)
        {
            _taskRepository = taskRepository;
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
                Labels = labels,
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

            taskInDb.Title = taskDto.Title;
            taskInDb.Description = taskDto.Description;
            taskInDb.Completed = taskDto.Completed;
            taskInDb.DueDate = taskDto.DueDate;
            taskInDb.Priority = taskDto.Priority ?? taskInDb.Priority;

            var updated = await _taskRepository.UpdateTaskAsync(taskInDb);
            if (!updated)
            {
                return StatusCode(500, "Task couldnt update");
            }

            return Ok(TaskDto.From(taskInDb));
        }

        /// <summary>A label id that does not exist or belongs to someone else.</summary>
        private BadRequestObjectResult UnknownLabel() => BadRequest(new { code = "unknown_label" });
    }
}
