using System.Security.Cryptography;
using System.Text;
using CampusPulse.API.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusPulse.API;

/* 
Run: (Copy and paste into powershell/terminal, both lines at once
cd CampusPulse.API
dotnet run
*/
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
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventRegistration> EventRegistrations => Set<EventRegistration>();
    public DbSet<Report> Reports => Set<Report>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserInterest>()
            .HasIndex(ui => new { ui.UserId, ui.CategoryId })
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasIndex(user => user.Email)
            .IsUnique();

        // Seed default users so login works immediately[cite: 10]
        modelBuilder.Entity<User>().HasData(
            new User
            {
                UserId = 1,
                DisplayName = "Admin",
                Email = "admin@campus.ac.nz",
                PasswordHash = HashLegacyPassword("Admin123!"),
                Role = "Admin",
                IsActive = true,
                IsRestricted = false,
                CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new User
            {
                UserId = 2,
                DisplayName = "Student",
                Email = "student@campus.ac.nz",
                PasswordHash = HashLegacyPassword("Student123!"),
                Role = "Student",
                IsActive = true,
                IsRestricted = false,
                CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new User
            {
                UserId = 3,
                DisplayName = "Student2",
                Email = "student2@campus.ac.nz",
                PasswordHash = HashLegacyPassword("Student123!"),
                Role = "Student",
                IsActive = true,
                IsRestricted = false,
                CreatedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );

        // Seed Categories[cite: 10]
        modelBuilder.Entity<Category>().HasData(
            new Category { CategoryId = 1, Name = "Announcements" },
            new Category { CategoryId = 2, Name = "Events" },
            new Category { CategoryId = 3, Name = "General" },
            new Category { CategoryId = 4, Name = "Clubs" }
        );

        // Seed Mass Posts[cite: 10]
        modelBuilder.Entity<Post>().HasData(
            new Post { PostId = 1, UserId = 1, Title = "Library Hours Extension for Exams", Content = "The main campus library will remain open 24/7 starting next Monday through the end of the exam period.", CategoryId = 1, Category = "Announcements", CreatedDate = new DateTime(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 2, UserId = 1, Title = "Campus Parking Maintenance Notice", Content = "Lot B will be closed for resurfacing this weekend. Please park in Lot C or D.", CategoryId = 1, Category = "Announcements", CreatedDate = new DateTime(2026, 9, 2, 9, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 3, UserId = 1, Title = "Scholarship Applications Open", Content = "Applications for the 2027 International & Domestic Excellence scholarships are now open on the student portal.", CategoryId = 1, Category = "Announcements", CreatedDate = new DateTime(2026, 9, 3, 10, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 4, UserId = 1, Title = "IT Service Desk System Upgrade", Content = "Student Wi-Fi and portal services will experience a brief 30-minute outage tonight at midnight.", CategoryId = 1, Category = "Announcements", CreatedDate = new DateTime(2026, 9, 4, 11, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 5, UserId = 1, Title = "New Campus Cafe Opening", Content = "The organic espresso bar in Building 4 is officially open with a 20% student discount this week.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 5, 12, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 6, UserId = 1, Title = "Career Fair Employer List Released", Content = "Over 40 tech and engineering firms are confirmed for the upcoming career fair next month.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 6, 13, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 7, UserId = 1, Title = "Health & Wellness Workshop Series", Content = "Join our free mental health and stress management workshops every Tuesday at the Student Center.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 7, 14, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 8, UserId = 1, Title = "Campus Sustainability Initiative", Content = "Help us reach our zero-waste goal by utilizing the new compost bins installed across all quads.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 8, 15, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 9, UserId = 1, Title = "Shuttle Bus Schedule Change", Content = "Evening shuttle routes have been updated to accommodate late-night study groups.", CategoryId = 1, Category = "Announcements", CreatedDate = new DateTime(2026, 9, 9, 16, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 10, UserId = 1, Title = "End of Term Celebration Announcement", Content = "Mark your calendars for the annual end-of-term festival coming up next month!", CategoryId = 1, Category = "Announcements", CreatedDate = new DateTime(2026, 9, 10, 17, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 11, UserId = 2, Title = "Looking for .NET MAUI Study Group", Content = "Anyone want to collaborate on the upcoming mobile application assignment? DM me!", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 2, 10, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 12, UserId = 2, Title = "Lost Calculator near Lecture Hall A", Content = "Left my graphing calculator on desk 14. If found, please drop it at the lost and found.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 3, 11, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 13, UserId = 2, Title = "Python vs C# Debate Club", Content = "We are hosting an informal coding debate session this Thursday evening in room 204.", CategoryId = 4, Category = "Clubs", CreatedDate = new DateTime(2026, 9, 4, 12, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 14, UserId = 2, Title = "Textbook for Sale: Algorithms 4th Edition", Content = "Selling my gently used data structures book for half price. Perfect condition.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 5, 13, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 15, UserId = 2, Title = "Board Game Night This Friday", Content = "Catan and Smash Bros tournament in the student lounge starting at 5 PM. All welcome!", CategoryId = 4, Category = "Clubs", CreatedDate = new DateTime(2026, 9, 6, 14, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 16, UserId = 3, Title = "Frontend Devs Needed for Hackathon", Content = "Looking for a React/MAUI developer to join our team for the weekend hackathon.", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 7, 15, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 17, UserId = 3, Title = "Best Coffee Spot on Campus?", Content = "Aside from the main cafeteria, where is your go-to spot for an iced latte between classes?", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 8, 16, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 18, UserId = 3, Title = "Photography Club Photowalk", Content = "Meet us outside the library at 2 PM Saturday for a campus photowalk session.", CategoryId = 4, Category = "Clubs", CreatedDate = new DateTime(2026, 9, 9, 17, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 19, UserId = 3, Title = "Any Gym Partners at CityFitness?", Content = "Looking for someone to lift with around 6 AM on weekdays. Hit me up!", CategoryId = 3, Category = "General", CreatedDate = new DateTime(2026, 9, 10, 8, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 20, UserId = 3, Title = "Band Practice Space Available", Content = "Our student band has a practice garage booked on Tuesdays if anyone wants to jam.", CategoryId = 4, Category = "Clubs", CreatedDate = new DateTime(2026, 9, 11, 9, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 21, UserId = 1, Title = "Campus Welcome BBQ 2026", Content = "Join us at the main quad this Friday for free food, music, and club sign-ups!", CategoryId = 2, Category = "Events", CreatedDate = new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 22, UserId = 1, Title = "Annual Tech Hackathon Kickoff", Content = "48 hours of coding, prizes, and free pizza in the innovation hub starting next Friday night.", CategoryId = 2, Category = "Events", CreatedDate = new DateTime(2026, 9, 3, 10, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 23, UserId = 2, Title = "Open Mic Night & Talent Showcase", Content = "Show off your musical, comedy, or poetic talents at the student hub stage this Saturday.", CategoryId = 2, Category = "Events", CreatedDate = new DateTime(2026, 9, 5, 10, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 24, UserId = 2, Title = "Intramural Basketball Tournament", Content = "Sign up your team of 5 for the inter-faculty basketball championship next week.", CategoryId = 2, Category = "Events", CreatedDate = new DateTime(2026, 9, 7, 10, 0, 0, DateTimeKind.Utc) },
            new Post { PostId = 25, UserId = 3, Title = "Game Development Showcase", Content = "Check out playable 2D and 3D games built by software development students using Unity.", CategoryId = 2, Category = "Events", CreatedDate = new DateTime(2026, 9, 9, 10, 0, 0, DateTimeKind.Utc) }
        );

        // Seed Events[cite: 10]
        modelBuilder.Entity<Event>().HasData(
            new Event
            {
                EventId = 1,
                Title = "Campus Welcome BBQ 2026",
                Description = "Join us at the main quad this Friday for free food, music, and club sign-ups!",
                Location = "Main Quad",
                EventDate = new DateTime(2026, 9, 18, 12, 0, 0, DateTimeKind.Utc),
                CreatedDate = new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc)
            },
            new Event
            {
                EventId = 2,
                Title = "Annual Tech Hackathon Kickoff",
                Description = "48 hours of coding, prizes, and free pizza in the innovation hub.",
                Location = "Innovation Hub Room 101",
                EventDate = new DateTime(2026, 9, 25, 18, 0, 0, DateTimeKind.Utc),
                CreatedDate = new DateTime(2026, 9, 3, 10, 0, 0, DateTimeKind.Utc)
            },
            new Event
            {
                EventId = 3,
                Title = "Open Mic Night & Talent Showcase",
                Description = "Show off your musical, comedy, or poetic talents at the student hub stage.",
                Location = "Student Hub Stage",
                EventDate = new DateTime(2026, 9, 28, 17, 0, 0, DateTimeKind.Utc),
                CreatedDate = new DateTime(2026, 9, 5, 10, 0, 0, DateTimeKind.Utc)
            }
        );

        // Seed Reports
        modelBuilder.Entity<Report>().HasData(
            new Report
            {
                ReportId = 1,
                TargetType = "Post",
                TargetId = 11,
                Reason = "Spam or misleading",
                Status = "Pending",
                CreatedDate = new DateTime(2026, 9, 12, 0, 0, 0, DateTimeKind.Utc)
            },
            new Report
            {
                ReportId = 2,
                TargetType = "Post",
                TargetId = 12,
                Reason = "Inappropriate content",
                Status = "Resolved",
                CreatedDate = new DateTime(2026, 9, 13, 0, 0, 0, DateTimeKind.Utc)
            }
        );
    }

    private static string HashLegacyPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }
}
