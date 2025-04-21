using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Repositories;

namespace ToDoListAppAPI.Controllers
{
    [Microsoft.AspNetCore.Mvc.Route("api/[Controller]")]
    [ApiController]
    [Authorize]
    public class TasksController : Controller
    {
        private readonly ITaskRepository _taskRepository;

        public TasksController(ITaskRepository taskRepository)
        {
            _taskRepository = taskRepository;
        }

        [HttpGet]
        public async Task<IActionResult> GetUserTasks()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var tasks = await _taskRepository.GetTasksByUserIdAsync(userId);
            return Ok(tasks);
        }

        [HttpGet("{id}")]
        [Authorize]
        public async Task<IActionResult> GetTaskById(int id)
        {
            var TaskById = await _taskRepository.GetByIdAsync(id);
            if (TaskById == null)
            {
                return NotFound();
            }

            return Ok(TaskById);

        }
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<Models.Task>> InsertTask(Models.Task task)
        {
            if (ModelState.IsValid == false)
            {
                return BadRequest();
            }

            //asing UserId to task
            task.UserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            await _taskRepository.AddTaskAsyc(task);
            return CreatedAtAction(nameof(GetTaskById), new { id = task.Id }, task);


        }
        [HttpDelete("{id}")]
        [Authorize]
        public async Task<ActionResult> DeleteTaskById(int id)
        {
            await _taskRepository.DeleteTaskAsync(id);
            return NoContent();
        }

        [HttpPut("{id}")]
        [Authorize]
        public async Task<ActionResult<Models.Task>> UpdateTask(int id, Models.Task task)
        {
            if (id != task.Id)
            {
                return BadRequest();
            }

            if (ModelState.IsValid == false)
            {
                return BadRequest();
            }

            await _taskRepository.UpdateTaskAsync(task);

            return NoContent();
        }
    }
}
