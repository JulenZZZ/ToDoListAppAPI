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

            var today = DateOnly.FromDateTime(now);
            var position = 0;
            foreach (var (title, description, dueInDays, completed) in texts.Tasks)
            {
                _context.Tasks.Add(new TaskItem
                {
                    Title = title,
                    Description = description,
                    DueDate = dueInDays is int days ? today.AddDays(days) : null,
                    Completed = completed,
                    Position = position++,
                    UserId = user.Id
                });
            }
            await _context.SaveChangesAsync();
            return user;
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
            _context.RefreshTokens.RemoveRange(_context.RefreshTokens.Where(t => expired.Contains(t.UserId)));
            _context.Users.RemoveRange(_context.Users.Where(u => expired.Contains(u.Id)));
            await _context.SaveChangesAsync();
        }
    }

    internal record DemoTexts(string Name, (string Title, string Description, int? DueInDays, bool Completed)[] Tasks)
    {
        public static DemoTexts For(string? language) => language switch
        {
            "es" => new("Demo", [
                ("Renovar el pasaporte", "Pedir cita en la comisaría", -1, false),
                ("Comprar fruta", "Manzanas, plátanos y naranjas", 0, false),
                ("Preparar la presentación", "Diapositivas del jueves", 3, false),
                ("Llamar a la abuela", "", null, false),
                ("Pagar el alquiler", "", null, true)
            ]),
            "pl" => new("Demo", [
                ("Odnowić paszport", "Umówić wizytę w urzędzie", -1, false),
                ("Kupić owoce", "Jabłka, banany i pomarańcze", 0, false),
                ("Przygotować prezentację", "Slajdy na czwartek", 3, false),
                ("Zadzwonić do babci", "", null, false),
                ("Zapłacić czynsz", "", null, true)
            ]),
            _ => new("Demo", [
                ("Renew passport", "Book an appointment at the office", -1, false),
                ("Buy fruit", "Apples, bananas and oranges", 0, false),
                ("Prepare the presentation", "Slides for Thursday", 3, false),
                ("Call grandma", "", null, false),
                ("Pay rent", "", null, true)
            ])
        };
    }
}
