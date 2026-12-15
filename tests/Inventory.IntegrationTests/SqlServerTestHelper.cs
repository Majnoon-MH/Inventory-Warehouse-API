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
    private static readonly SemaphoreSlim MigrationLock = new(1, 1);
    private static bool _migrated;

    public static string? GetConnectionString()
        => Environment.GetEnvironmentVariable("TEST_SQLSERVER_CONNECTION");

    public static async Task<AppDbContext> CreateCleanDbContextAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        var db = new AppDbContext(options);

        if (!_migrated)
        {
            await MigrationLock.WaitAsync();
            try
            {
                if (!_migrated)
                {
                    await db.Database.MigrateAsync();
                    _migrated = true;
                }
            }
            finally
            {
                MigrationLock.Release();
            }
        }

        return db;
    }
}
