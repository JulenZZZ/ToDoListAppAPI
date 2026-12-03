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
        public DbSet<RefreshToken> RefreshTokens { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<RefreshToken>(token =>
            {
                token.Property(t => t.TokenHash).HasMaxLength(64);
                token.HasIndex(t => t.TokenHash).IsUnique();
                token.HasIndex(t => t.UserId);
                // Deleting an account deletes its sessions
                token.HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
