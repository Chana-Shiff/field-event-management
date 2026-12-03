namespace FieldEvents.Domain.Events;

public sealed class EventComment
{
    private EventComment() { }

    public EventComment(Guid id, Guid eventId, Guid authorUserId, string text, DateTimeOffset createdAt)
    {
        Id = id;
        EventId = eventId;
        AuthorUserId = authorUserId;
        Text = text;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public Guid AuthorUserId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
}
