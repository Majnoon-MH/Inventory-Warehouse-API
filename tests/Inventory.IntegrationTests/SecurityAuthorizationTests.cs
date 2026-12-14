using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Inventory.Application.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Inventory.IntegrationTests;

public sealed class SecurityAuthorizationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SecurityAuthorizationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("GET", "/api/products")]
    [InlineData("GET", "/api/warehouses")]
    [InlineData("GET", "/api/inventory/stock")]
    [InlineData("GET", "/api/transfers")]
    [InlineData("GET", "/api/reports/low-stock")]
    [InlineData("GET", "/api/warehouse-access")]
    public async Task ProtectedEndpoints_WithoutToken_Return401Unauthorized(string method, string path)
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ViewerRole_AttemptingStockIn_Returns403Forbidden()
    {
        var client = CreateAuthenticatedClient("viewer-1", Roles.Viewer);

        var response = await client.PostAsJsonAsync("/api/inventory/stock-in", new
        {
            warehouseId = Guid.NewGuid(),
            productId = Guid.NewGuid(),
            quantity = 10m,
            reason = "unauthorized"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task InventoryOperator_AttemptingAdjustment_Returns403Forbidden()
    {
        var client = CreateAuthenticatedClient("operator-1", Roles.InventoryOperator);

        var response = await client.PostAsJsonAsync("/api/inventory/adjustments", new
        {
            warehouseId = Guid.NewGuid(),
            productId = Guid.NewGuid(),
            quantityDelta = -5m,
            reason = "not allowed for operator"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task WarehouseManager_AttemptingAdminOnlyWarehouseCreation_Returns403Forbidden()
    {
        var client = CreateAuthenticatedClient("manager-1", Roles.WarehouseManager);

        var response = await client.PostAsJsonAsync("/api/warehouses", new
        {
            code = "WH-99",
            name = "Unauthorized WH",
            addressLine1 = "123 St",
            city = "Tehran",
            country = "IR"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private HttpClient CreateAuthenticatedClient(string userId, params string[] roles)
    {
        var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            });
        });

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId);
        client.DefaultRequestHeaders.Add("X-Test-Roles", string.Join(",", roles));
        return client;
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "TestScheme";

        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder) : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var userId = Request.Headers["X-Test-UserId"].FirstOrDefault() ?? "test-user";
            var rolesHeader = Request.Headers["X-Test-Roles"].FirstOrDefault() ?? string.Empty;

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId),
                new("sub", userId)
            };

            foreach (var role in rolesHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                claims.Add(new Claim(ClaimTypes.Role, role));

            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
