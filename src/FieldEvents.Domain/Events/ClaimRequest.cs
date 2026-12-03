namespace FieldEvents.Domain.Events;

public enum ClaimRequestStatus
{
    Pending,
    Approved,
    Rejected,
    Expired
}

/// <summary>A technician's request for a New event, approved by a dispatcher. Skeleton level.</summary>
public sealed class ClaimRequest
{
    private ClaimRequest() { }

    public ClaimRequest(Guid id, Guid eventId, Guid technicianId, DateTimeOffset createdAt)
    {
        Id = id;
        EventId = eventId;
        TechnicianId = technicianId;
        CreatedAt = createdAt;
        Status = ClaimRequestStatus.Pending;
    }

    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public Guid TechnicianId { get; private set; }
    public ClaimRequestStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Guid? DecidedBy { get; private set; }
}
