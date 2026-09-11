using CampusPulse.API.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API;

public class CampusPulseDbContext : DbContext
{
    public CampusPulseDbContext(DbContextOptions<CampusPulseDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<UserInterest> UserInterests => Set<UserInterest>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Reaction> Reactions => Set<Reaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserInterest>()
            .HasIndex(ui => new { ui.UserId, ui.CategoryId })
            .IsUnique();
    }
}