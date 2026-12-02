using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var ticket = modelBuilder.Entity<Ticket>();

        ticket.Property(t => t.Title).HasMaxLength(120).IsRequired();
        ticket.Property(t => t.Description).HasMaxLength(4000);
        ticket.Property(t => t.Status).HasMaxLength(20).IsRequired();
        ticket.Property(t => t.Priority).HasMaxLength(20).IsRequired();
        ticket.Property(t => t.CreatedAt).IsRequired();
        ticket.Property(t => t.UpdatedAt).IsRequired();
        ticket.HasIndex(t => t.Status);

        ticket.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_Tickets_Status",
                "[Status] IN ('open', 'in_progress', 'closed')");
            table.HasCheckConstraint(
                "CK_Tickets_Priority",
                "[Priority] IN ('low', 'medium', 'high')");
        });

        var user = modelBuilder.Entity<User>();
        user.Property(item => item.Email).HasMaxLength(256).IsRequired();
        user.HasIndex(item => item.Email).IsUnique();
        user.Property(item => item.PasswordHash).HasMaxLength(500).IsRequired();
        user.Property(item => item.CreatedAt).IsRequired();
    }

    public override int SaveChanges()
    {
        StampTimestamps();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void StampTimestamps()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<Ticket>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}
