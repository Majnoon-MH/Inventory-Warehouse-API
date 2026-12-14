using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public sealed class IdempotencyRecord
{
    private IdempotencyRecord() { }

    public IdempotencyRecord(
        string idempotencyKey,
        string endpoint,
        string userId,
        string requestHash,
        TimeSpan retention)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("IdempotencyKey is required.");
        if (string.IsNullOrWhiteSpace(endpoint))
            throw new DomainException("Endpoint is required.");
        if (string.IsNullOrWhiteSpace(userId))
            throw new DomainException("UserId is required.");
        if (string.IsNullOrWhiteSpace(requestHash))
            throw new DomainException("RequestHash is required.");

        Id = Guid.NewGuid();
        IdempotencyKey = idempotencyKey.Trim();
        Endpoint = endpoint.Trim();
        UserId = userId.Trim();
        RequestHash = requestHash.Trim();
        CreatedAtUtc = DateTime.UtcNow;
        ExpiresAtUtc = CreatedAtUtc.Add(retention);
    }

    public Guid Id { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string Endpoint { get; private set; } = string.Empty;
    public string UserId { get; private set; } = string.Empty;
    public string RequestHash { get; private set; } = string.Empty;
    public int? StatusCode { get; private set; }
    public string? ResponseBody { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    public bool IsCompleted => StatusCode.HasValue;

    public void Complete(int statusCode, string responseBody)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }
}
