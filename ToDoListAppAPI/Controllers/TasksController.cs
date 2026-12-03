using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using ToDoListAppAPI.Models;
using ToDoListAppAPI.Repositories;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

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

        [HttpGet("user")]
        [Authorize]
        public async Task<IActionResult> GetUserTasks()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("Cannot obtain user from token");
            }

            var tasks = await _taskRepository.GetTasksByUserIdAsync(userId);
            return Ok(tasks);
        }

        [HttpGet("{id}")]
        [Authorize]
        public async Task<IActionResult> GetTaskById(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var TaskById = await _taskRepository.GetByIdAsync(id,userId);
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
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User ID not found in token");
            }
            task.Completed = false;
            task.UserId = userId;

            await _taskRepository.AddTaskAsyc(task);

            return CreatedAtAction(nameof(GetTaskById), new { id = task.Id }, task);


        }
        [HttpDelete("{id}")]
        [Authorize]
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
        [Authorize]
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
        [Authorize]
        public async Task<ActionResult> UpdateTask(int id,[FromBody] UpdateTaskDto taskDto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            Console.WriteLine($"ID recibido: {id}");
            Console.WriteLine($"UserId autenticado: {userId}");

            var taskInDb = await _taskRepository.GetByIdAsync(id,userId);
            /*if (id != taskInDb.Id)
            {
                return BadRequest("ID mismatch");

            }

            if (ModelState.IsValid == false)
            {
                return BadRequest();
            }*/
            
            

            if (taskInDb == null)
            {
                Console.WriteLine("Tarea no encontrada");   
                return NotFound();
            }
            Console.WriteLine($"Tarea encontrada: {taskInDb.Title} - UserId: {taskInDb.UserId}");


            if (taskInDb.UserId != userId)
            {
                return Forbid("You cannot updated others tasks");
            }

            //task.UserId = userId;

            // Map fields from DTO
            taskInDb.Title = taskDto.Title;
            taskInDb.Description = taskDto.Description;
            taskInDb.Completed = taskDto.Completed;
            taskInDb.DueDate = taskDto.DueDate;

            var updated = await _taskRepository.UpdateTaskAsync(taskInDb);
            if (!updated)
            {
                return StatusCode(500, "Task couldnt update");
            }
            //Console.WriteLine("Task user: ", taskDto.User);

            return Ok(taskInDb);
        }
    }
}
