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
        public DbSet<Label> Labels { get; set; }
        public DbSet<Subtask> Subtasks { get; set; }
        public DbSet<TaskCompletion> TaskCompletions { get; set; }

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

            builder.Entity<Label>(label =>
            {
                // Names are unique per user (the database collation ignores case)
                label.HasIndex(l => new { l.UserId, l.Name }).IsUnique();
                // Deleting an account deletes its labels, and with them their links to tasks
                label.HasOne<User>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
                label.HasMany(l => l.Tasks).WithMany(t => t.Labels).UsingEntity(join => join.ToTable("TaskLabels"));
            });

            builder.Entity<TaskCompletion>(completion =>
            {
                completion.HasIndex(c => new { c.UserId, c.CompletedOn });
                // Deleting an account deletes its history; deleting a task keeps it, without the task
                completion.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
                completion.HasOne(c => c.Task).WithMany().HasForeignKey(c => c.TaskId).OnDelete(DeleteBehavior.SetNull);
            });

            // Deleting a task deletes its checklist
            builder.Entity<Subtask>()
                .HasOne(s => s.Task).WithMany(t => t.Subtasks).HasForeignKey(s => s.TaskId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
