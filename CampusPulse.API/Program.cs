using CampusPulse.API;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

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

app.UseHttpsRedirection();

// Map your API controllers[cite: 3]
app.MapControllers();

// Automatically create the database and missing tables on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CampusPulseDbContext>();
    db.Database.EnsureCreated();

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
