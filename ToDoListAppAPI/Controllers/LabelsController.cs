using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Controllers
{
    /// <summary>The signed-in user's labels. Tasks link to them through their labelIds.</summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class LabelsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public LabelsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<LabelResponse>>> GetLabels()
        {
            var userId = UserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var labels = await _context.Labels.Where(l => l.UserId == userId).OrderBy(l => l.Name).ToListAsync();
            return Ok(labels.Select(LabelResponse.From));
        }

        [HttpPost]
        public async Task<ActionResult<LabelResponse>> CreateLabel([FromBody] LabelDto model)
        {
            var userId = UserId();
            if (userId == null)
            {
                return Unauthorized();
            }
            if (Invalid(model, out var name) is { } invalid)
            {
                return invalid;
            }
            if (await _context.Labels.CountAsync(l => l.UserId == userId) >= Label.MaxPerUser)
            {
                return BadRequest(new { code = "too_many_labels" });
            }
            if (await NameTakenAsync(userId, name, exceptId: null))
            {
                return Conflict(new { code = "duplicate_label" });
            }

            var label = new Label { Name = name, Color = model.Color, UserId = userId };
            _context.Labels.Add(label);
            await _context.SaveChangesAsync();
            return Created($"/api/labels/{label.Id}", LabelResponse.From(label));
        }

        /// <summary>Renames or recolors a label; its tasks keep it.</summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<LabelResponse>> UpdateLabel(int id, [FromBody] LabelDto model)
        {
            var userId = UserId();
            if (userId == null)
            {
                return Unauthorized();
            }
            if (Invalid(model, out var name) is { } invalid)
            {
                return invalid;
            }

            var label = await _context.Labels.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
            if (label == null)
            {
                return NotFound();
            }
            if (await NameTakenAsync(userId, name, exceptId: id))
            {
                return Conflict(new { code = "duplicate_label" });
            }

            label.Name = name;
            label.Color = model.Color;
            await _context.SaveChangesAsync();
            return Ok(LabelResponse.From(label));
        }

        /// <summary>Deletes the label and takes it off its tasks; the tasks themselves stay.</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteLabel(int id)
        {
            var userId = UserId();
            if (userId == null)
            {
                return Unauthorized();
            }

            var label = await _context.Labels.Include(l => l.Tasks).FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
            if (label == null)
            {
                return NotFound();
            }

            label.Tasks.Clear();
            _context.Labels.Remove(label);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private string? UserId()
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return string.IsNullOrEmpty(id) ? null : id;
        }

        /// <summary>The trimmed name, and an error when the name is blank or the color is not one of the palette's.</summary>
        private BadRequestObjectResult? Invalid(LabelDto model, out string name)
        {
            name = model.Name.Trim();
            if (name.Length == 0)
            {
                return BadRequest(new { code = "label_name_required" });
            }
            if (!LabelColors.All.Contains(model.Color))
            {
                return BadRequest(new { code = "unknown_color" });
            }
            return null;
        }

        // Compared without case, as the database's unique index does
        private Task<bool> NameTakenAsync(string userId, string name, int? exceptId)
        {
            var lower = name.ToLower();
            return _context.Labels.AnyAsync(l => l.UserId == userId && l.Id != exceptId && l.Name.ToLower() == lower);
        }
    }
}
