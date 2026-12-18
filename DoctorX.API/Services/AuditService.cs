using DoctorX.Data.Context;
using DoctorX.Data.Entities;

namespace DoctorX.API.Services;

public sealed class AuditService
{
    private readonly DoctorXDbContext _db;

    public AuditService(DoctorXDbContext db)
    {
        _db = db;
    }

    public async Task LogAsync(Guid? actorUserId, string action, string entityType, string entityId, string outcome, CancellationToken ct = default)
    {
        _db.AuditLogs.Add(new AuditLogEntity
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Outcome = outcome,
            Timestamp = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync(ct);
    }
}
