using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Data;
using ToDoListAppAPI.Models;
using TaskItem = ToDoListAppAPI.Models.Task;

namespace ToDoListAppAPI.Services
{
    /// <summary>
    /// Demo accounts: each visitor who tries the app gets their own throwaway account with sample tasks,
    /// so nobody sees or spoils anyone else's. They are deleted a day later.
    /// </summary>
    public class DemoService
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

        private readonly UserManager<User> _userManager;
        private readonly AppDbContext _context;
        private readonly TimeProvider _time;

        public DemoService(UserManager<User> userManager, AppDbContext context, TimeProvider time)
        {
            _userManager = userManager;
            _context = context;
            _time = time;
        }

        public async Task<User> CreateAsync(string? language)
        {
            await DeleteExpiredAsync();

            var now = _time.GetUtcNow().UtcDateTime;
            var texts = DemoTexts.For(language);
            var email = $"demo-{Guid.NewGuid():N}@demo.todolistapp";
            var user = new User { UserName = email, Email = email, Name = texts.Name, DemoExpiresAt = now + Lifetime };
            // Nobody knows this password: the demo is reached only through its session
            var result = await _userManager.CreateAsync(user, $"{Guid.NewGuid():N}aA1!");
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("The demo account could not be created.");
            }

            var labels = texts.Labels.Select(l => new Label { Name = l.Name, Color = l.Color, UserId = user.Id }).ToList();
            _context.Labels.AddRange(labels);

            var today = DateOnly.FromDateTime(now);
            var position = 0;
            foreach (var (title, description, dueInDays, completed, priority, label) in texts.Tasks)
            {
                var checklist = position == DemoTexts.ChecklistTask ? texts.Checklist : [];
                _context.Tasks.Add(new TaskItem
                {
                    Title = title,
                    Description = description,
                    DueDate = dueInDays is int days ? today.AddDays(days) : null,
                    Completed = completed,
                    Priority = priority,
                    Recurrence = position == DemoTexts.WeeklyTask ? TaskRecurrence.Weekly : TaskRecurrence.None,
                    Labels = [labels[label]],
                    Subtasks = checklist.Select((item, index) => new Subtask { Title = item.Title, Completed = item.Done, Position = index }).ToList(),
                    Position = position++,
                    UserId = user.Id
                });
            }
            AddHistory(user.Id, today, now);
            await _context.SaveChangesAsync();
            return user;
        }

        /// <summary>
        /// Some weeks of past completions, so the statistics have something to show: more on weekdays,
        /// busier and quieter weeks, and a streak running up to yesterday.
        /// </summary>
        private void AddHistory(string userId, DateOnly today, DateTime now)
        {
            int[] perWeekday = [2, 2, 1, 2, 1, 1, 0]; // Monday to Sunday
            double[] weekPace = [1.2, 1.5, 0.6, 1, 0.3, 1.3, 0.8, 0.5]; // last week first
            const int streak = 12;
            for (var daysAgo = 1; daysAgo <= weekPace.Length * 7; daysAgo++)
            {
                var day = today.AddDays(-daysAgo);
                var count = (int)Math.Round(perWeekday[((int)day.DayOfWeek + 6) % 7] * weekPace[(daysAgo - 1) / 7]);
                if (daysAgo <= streak)
                {
                    count = Math.Max(1, count);
                }
                else if (daysAgo == streak + 1)
                {
                    count = 0; // where the streak starts
                }
                for (var i = 0; i < count; i++)
                {
                    _context.TaskCompletions.Add(new TaskCompletion { UserId = userId, CompletedOn = day, CompletedAt = now.AddDays(-daysAgo) });
                }
            }
        }

        /// <summary>Removes demo accounts past their day, with their tasks (sessions go with the user).</summary>
        public async System.Threading.Tasks.Task DeleteExpiredAsync()
        {
            var now = _time.GetUtcNow().UtcDateTime;
            var expired = await _context.Users.Where(u => u.DemoExpiresAt != null && u.DemoExpiresAt < now).Select(u => u.Id).ToListAsync();
            if (expired.Count == 0)
            {
                return;
            }
            _context.Tasks.RemoveRange(_context.Tasks.Where(t => t.UserId != null && expired.Contains(t.UserId)));
            _context.Labels.RemoveRange(_context.Labels.Where(l => expired.Contains(l.UserId)));
            _context.TaskCompletions.RemoveRange(_context.TaskCompletions.Where(c => expired.Contains(c.UserId)));
            _context.RefreshTokens.RemoveRange(_context.RefreshTokens.Where(t => expired.Contains(t.UserId)));
            _context.Users.RemoveRange(_context.Users.Where(u => expired.Contains(u.Id)));
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Sample data in the visitor's language. Each task names its label by its index in Labels;
    /// the checklist belongs to the task at <see cref="ChecklistTask"/>, and the one at <see cref="WeeklyTask"/> repeats.
    /// </summary>
    internal record DemoTexts(
        string Name,
        (string Name, string Color)[] Labels,
        (string Title, string Description, int? DueInDays, bool Completed, TaskPriority Priority, int Label)[] Tasks,
        (string Title, bool Done)[] Checklist)
    {
        /// <summary>The presentation.</summary>
        public const int ChecklistTask = 2;
        /// <summary>The call to grandma, every week.</summary>
        public const int WeeklyTask = 3;

        private const TaskPriority None = TaskPriority.None, Low = TaskPriority.Low, Medium = TaskPriority.Medium, High = TaskPriority.High;

        public static DemoTexts For(string? language) => language switch
        {
            "es" => new("Demo", [("Personal", "green"), ("Trabajo", "blue"), ("Recados", "orange")], [
                ("Renovar el pasaporte", "Pedir cita en la comisaría", -1, false, High, 2),
                ("Comprar fruta", "Manzanas, plátanos y naranjas", 0, false, Low, 2),
                ("Preparar la presentación", "Diapositivas del jueves", 3, false, Medium, 1),
                ("Llamar a la abuela", "", 2, false, None, 0),
                ("Pagar el alquiler", "", null, true, High, 0)
            ], [("Escribir el guion", true), ("Hacer las diapositivas", false), ("Ensayar", false)]),
            "pl" => new("Demo", [("Osobiste", "green"), ("Praca", "blue"), ("Sprawy", "orange")], [
                ("Odnowić paszport", "Umówić wizytę w urzędzie", -1, false, High, 2),
                ("Kupić owoce", "Jabłka, banany i pomarańcze", 0, false, Low, 2),
                ("Przygotować prezentację", "Slajdy na czwartek", 3, false, Medium, 1),
                ("Zadzwonić do babci", "", 2, false, None, 0),
                ("Zapłacić czynsz", "", null, true, High, 0)
            ], [("Napisać scenariusz", true), ("Zrobić slajdy", false), ("Przećwiczyć", false)]),
            _ => new("Demo", [("Personal", "green"), ("Work", "blue"), ("Errands", "orange")], [
                ("Renew passport", "Book an appointment at the office", -1, false, High, 2),
                ("Buy fruit", "Apples, bananas and oranges", 0, false, Low, 2),
                ("Prepare the presentation", "Slides for Thursday", 3, false, Medium, 1),
                ("Call grandma", "", 2, false, None, 0),
                ("Pay rent", "", null, true, High, 0)
            ], [("Write the outline", true), ("Make the slides", false), ("Rehearse", false)])
        };
    }
}
