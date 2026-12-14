using Inventory.Application.Abstractions;
using Inventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.IntegrationTests;

public sealed class TestCurrentUserService : ICurrentUserService
{
    public string UserId { get; set; } = "test-admin";
    public bool IsAuthenticated { get; set; } = true;
    public HashSet<string> Roles { get; } = ["Administrator"];
    public bool IsInRole(string role) => Roles.Contains(role);
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(SqlServerTestHelper.GetConnectionString()))
        {
            Skip = "Requires SQL Server: set TEST_SQLSERVER_CONNECTION to execute.";
        }
    }
}

public static class SqlServerTestHelper
{
    public static string? GetConnectionString()
        => Environment.GetEnvironmentVariable("TEST_SQLSERVER_CONNECTION");

    public static async Task<AppDbContext> CreateCleanDbContextAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
        return db;
    }
}
