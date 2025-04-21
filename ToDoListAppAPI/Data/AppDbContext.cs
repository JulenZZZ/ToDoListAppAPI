using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ToDoListAppAPI.Models;

namespace ToDoListAppAPI.Data
{
    public class AppDbContext : IdentityDbContext<User>
    {
        
        public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
        {
            
        }
        
        public DbSet<Models.Task> Tasks { get; set; }
    }
}
