using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Idempotency;

public interface IIdempotencyService
{
    Task<TResponse> ExecuteAsync<TResponse>(
        string? idempotencyKey,
        string endpoint,
        object requestPayload,
        Func<Task<TResponse>> action,
        CancellationToken ct);
}

public sealed class IdempotencyService : IIdempotencyService
{
    private static readonly TimeSpan DefaultRetention = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public IdempotencyService(IAppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<TResponse> ExecuteAsync<TResponse>(
        string? idempotencyKey,
        string endpoint,
        object requestPayload,
        Func<Task<TResponse>> action,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("The 'Idempotency-Key' header is required for this operation.");

        var key = idempotencyKey.Trim();
        if (key.Length > 100)
            throw new DomainException("The 'Idempotency-Key' header must not exceed 100 characters.");

        var userId = _currentUser.UserId;
        var requestHash = ComputeRequestHash(requestPayload);

        var existing = await _db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdempotencyKey == key && r.Endpoint == endpoint && r.UserId == userId, ct);

        if (existing is not null)
        {
            if (!string.Equals(existing.RequestHash, requestHash, StringComparison.OrdinalIgnoreCase))
                throw new ConflictException("Idempotency-Key was already used with a different request payload.");

            if (!existing.IsCompleted || string.IsNullOrWhiteSpace(existing.ResponseBody))
                throw new ConflictException("A request with this Idempotency-Key is currently being processed.");

            return JsonSerializer.Deserialize<TResponse>(existing.ResponseBody, SerializerOptions)
                ?? throw new ConflictException("Stored idempotent response could not be deserialized.");
        }

        var record = new IdempotencyRecord(key, endpoint, userId, requestHash, DefaultRetention);
        _db.IdempotencyRecords.Add(record);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Concurrent duplicate request detected for this Idempotency-Key.");
        }

        try
        {
            var result = await action();
            record.Complete(200, JsonSerializer.Serialize(result, SerializerOptions));
            await _db.SaveChangesAsync(ct);
            return result;
        }
        catch
        {
            // Remove incomplete in-flight record on business/validation failure so the client can fix and retry.
            _db.IdempotencyRecords.Remove(record);
            try { await _db.SaveChangesAsync(ct); } catch { /* ignore cleanup error */ }
            throw;
        }
    }

    public static string ComputeRequestHash(object payload)
    {
        var json = JsonSerializer.Serialize(payload, SerializerOptions);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }
}
