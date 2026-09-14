using CampusPulse.API;
using CampusPulse.API.Controllers;
using CampusPulse.Shared.Contracts;
using CampusPulse.Shared.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusPulse.Tests;

public class UsersControllerTests
{
    [Fact]
    public async Task RegisterThenLogin_UsesOneServerSideHashAndReturnsNoPasswordHash()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<CampusPulseDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var database = new CampusPulseDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var controller = new UsersController(database);

        const string password = "SecurePassword123!";
        var registerResult = await controller.Register(new RegisterRequest
        {
            DisplayName = "New Student",
            Email = " New.Student@Campus.ac.nz ",
            Password = password
        });

        var createdResult = Assert.IsType<CreatedAtActionResult>(registerResult.Result);
        var registeredUser = Assert.IsType<UserResponse>(createdResult.Value);
        Assert.Equal("new.student@campus.ac.nz", registeredUser.Email);
        Assert.DoesNotContain(
            registeredUser.GetType().GetProperties(),
            property => property.Name.Contains("Password", StringComparison.OrdinalIgnoreCase));

        var storedUser = await database.Users.SingleAsync(
            user => user.Email == "new.student@campus.ac.nz");
        Assert.StartsWith("$pbkdf2-sha256$", storedUser.PasswordHash);
        Assert.True(PasswordHasher.VerifyPassword(password, storedUser.PasswordHash));

        var loginResult = await controller.Login(new LoginRequest
        {
            Email = "NEW.STUDENT@CAMPUS.AC.NZ",
            Password = password
        });

        var okResult = Assert.IsType<OkObjectResult>(loginResult.Result);
        var loggedInUser = Assert.IsType<UserResponse>(okResult.Value);
        Assert.Equal(registeredUser.UserId, loggedInUser.UserId);

        var usersResult = await controller.GetUsers();
        var usersOkResult = Assert.IsType<OkObjectResult>(usersResult.Result);
        var returnedUsers = Assert.IsAssignableFrom<IEnumerable<UserResponse>>(usersOkResult.Value);
        Assert.Contains(returnedUsers, user => user.UserId == registeredUser.UserId);

        var changePasswordResult = await controller.ChangePassword(
            registeredUser.UserId,
            new ChangePasswordRequest
            {
                CurrentPassword = password,
                NewPassword = "ReplacementPassword456!"
            });
        Assert.IsType<NoContentResult>(changePasswordResult);

        var oldPasswordResult = await controller.Login(new LoginRequest
        {
            Email = registeredUser.Email,
            Password = password
        });
        Assert.IsType<UnauthorizedObjectResult>(oldPasswordResult.Result);

        var newPasswordResult = await controller.Login(new LoginRequest
        {
            Email = registeredUser.Email,
            Password = "ReplacementPassword456!"
        });
        Assert.IsType<OkObjectResult>(newPasswordResult.Result);
    }

    [Fact]
    public async Task Login_WithLegacySeedHash_UpgradesTheStoredHash()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<CampusPulseDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var database = new CampusPulseDbContext(options);
        await database.Database.EnsureCreatedAsync();
        var controller = new UsersController(database);
        var seededAdmin = await database.Users.SingleAsync(user => user.Email == "admin@campus.ac.nz");
        Assert.DoesNotContain("$pbkdf2-sha256$", seededAdmin.PasswordHash);

        var loginResult = await controller.Login(new LoginRequest
        {
            Email = seededAdmin.Email,
            Password = "Admin123!"
        });

        Assert.IsType<OkObjectResult>(loginResult.Result);
        Assert.StartsWith("$pbkdf2-sha256$", seededAdmin.PasswordHash);
        Assert.True(PasswordHasher.VerifyPassword("Admin123!", seededAdmin.PasswordHash));
    }
}
