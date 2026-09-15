using CampusPulse.API;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Keep API logging self-contained. The Windows Event Log provider can require
// elevated machine permissions and must not prevent the API from starting.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

// Register the database context using SQLite
builder.Services.AddDbContext<CampusPulseDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=campuspulse.db"));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Development clients on the local network use HTTP because the ASP.NET
// development certificate is not trusted by physical Android devices.
// Keep HTTPS redirection enabled for non-development environments.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// Map your API controllers[cite: 3]
app.MapControllers();

// Automatically create the database and missing tables on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CampusPulseDbContext>();
    await db.Database.EnsureCreatedAsync();

    // EnsureCreated does not add tables to a database that already exists.
    // Create the reports schema explicitly so older CampusPulse databases can
    // be upgraded without deleting their users, posts, or other existing data.
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "Reports" (
            "ReportId" INTEGER NOT NULL CONSTRAINT "PK_Reports" PRIMARY KEY AUTOINCREMENT,
            "ReportedByUserId" INTEGER NOT NULL,
            "TargetType" TEXT NOT NULL,
            "TargetId" INTEGER NOT NULL,
            "Reason" TEXT NOT NULL,
            "Status" TEXT NOT NULL,
            "CreatedDate" TEXT NOT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS "IX_Reports_ReportedByUserId_TargetType_TargetId_Status"
        ON "Reports" ("ReportedByUserId", "TargetType", "TargetId", "Status");
        """);

    // Older builds seeded report cards without a reporter. They are not real user reports.
    var invalidSeedReports = await db.Reports
        .Where(report => report.ReportedByUserId <= 0)
        .ToListAsync();
    if (invalidSeedReports.Count > 0)
    {
        db.Reports.RemoveRange(invalidSeedReports);
        await db.SaveChangesAsync();
    }
}

app.Run();
