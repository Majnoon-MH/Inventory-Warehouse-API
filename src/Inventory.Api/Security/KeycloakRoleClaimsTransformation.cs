using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace Inventory.Api.Security;

/// <summary>
/// Maps Keycloak JWT realm_access.roles and resource_access.&lt;client&gt;.roles claims
/// into standard ClaimTypes.Role claims for ASP.NET Core RBAC policies.
/// </summary>
public sealed class KeycloakRoleClaimsTransformation : IClaimsTransformation
{
    private readonly string _clientId;

    public KeycloakRoleClaimsTransformation(IConfiguration configuration)
    {
        _clientId = configuration["Keycloak:ClientId"] ?? "inventory-api";
    }

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
            return Task.FromResult(principal);

        var existingRoles = identity.FindAll(ClaimTypes.Role)
            .Select(c => c.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ExtractRolesFromRealmAccess(identity, existingRoles);
        ExtractRolesFromResourceAccess(identity, existingRoles);

        return Task.FromResult(principal);
    }

    private static void ExtractRolesFromRealmAccess(ClaimsIdentity identity, HashSet<string> existingRoles)
    {
        var realmAccessClaim = identity.FindFirst("realm_access")?.Value;
        if (string.IsNullOrWhiteSpace(realmAccessClaim))
            return;

        try
        {
            using var doc = JsonDocument.Parse(realmAccessClaim);
            if (doc.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in roles.EnumerateArray())
                {
                    var value = role.GetString();
                    if (!string.IsNullOrWhiteSpace(value) && existingRoles.Add(value))
                        identity.AddClaim(new Claim(ClaimTypes.Role, value));
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed claim; fail closed (no roles granted).
        }
    }

    private void ExtractRolesFromResourceAccess(ClaimsIdentity identity, HashSet<string> existingRoles)
    {
        var resourceAccessClaim = identity.FindFirst("resource_access")?.Value;
        if (string.IsNullOrWhiteSpace(resourceAccessClaim))
            return;

        try
        {
            using var doc = JsonDocument.Parse(resourceAccessClaim);
            if (doc.RootElement.TryGetProperty(_clientId, out var clientObj)
                && clientObj.TryGetProperty("roles", out var roles)
                && roles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in roles.EnumerateArray())
                {
                    var value = role.GetString();
                    if (!string.IsNullOrWhiteSpace(value) && existingRoles.Add(value))
                        identity.AddClaim(new Claim(ClaimTypes.Role, value));
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed claim; fail closed (no roles granted).
        }
    }
}
