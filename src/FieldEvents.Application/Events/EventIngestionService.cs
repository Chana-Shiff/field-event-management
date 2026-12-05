using FieldEvents.Application.Abstractions;
using FieldEvents.Application.Common;
using FieldEvents.Application.Notifications;
using FieldEvents.Contracts;
using FieldEvents.Domain.Abstractions;
using FieldEvents.Domain.Events;
using Microsoft.Extensions.Logging;

namespace FieldEvents.Application.Events;

/// <summary>
/// The idempotent receiver of ADR-04. Delivery from the Agent is at-least-once, so the same message may
/// arrive again; the unique index on IngestionKey is what finally guarantees a single event.
/// </summary>
public sealed class EventIngestionService(
    IEventRepository events,
    IUnitOfWork unitOfWork,
    INotificationDispatcher notifications,
    IClock clock,
    ILogger<EventIngestionService> logger) : IEventIngestionService
{
    public async Task<IngestionResult> IngestAsync(IncomingEventDto incoming, CancellationToken ct)
    {
        var data = ToNewEventData(incoming);

        // The common case of a repeat. The race between two concurrent deliveries is handled below.
        if (await events.FindByIngestionKeyAsync(data.IngestionKey, ct) is { } existing)
        {
            return new IngestionResult(existing.Id, IsDuplicate: true);
        }

        var created = Event.CreateFromIngestion(data, clock);
        events.Add(created);
        try
        {
            // One SaveChanges is one transaction: the event and its first history record.
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DuplicateKeyException)
        {
            var winner = await events.FindByIngestionKeyAsync(data.IngestionKey, ct);
            if (winner is null)
            {
                throw;
            }

            // The same id means our own insert did commit and was retried after a lost acknowledgement.
            if (winner.Id != created.Id)
            {
                return new IngestionResult(winner.Id, IsDuplicate: true);
            }
        }

        logger.LogInformation("Event {EventId} created from source {SourceId}.", created.Id, created.SourceId);
        await NotifyAsync(created);
        return new IngestionResult(created.Id, IsDuplicate: false);
    }

    private async Task NotifyAsync(Event created)
    {
        var message = new NotificationMessage(
            NotificationTypes.EventCreated, created.Id, "אירוע חדש", created.Title, $"/dispatcher?eventId={created.Id}");
        try
        {
            // Not the request token: the event is committed, so a caller that hangs up must not cancel the hint.
            await notifications.DispatchAsync(
                new NotificationRecipients([], IncludeDispatchers: true), message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // A notification is a hint. Failing the request would make the Agent retry and get 200 anyway.
            logger.LogWarning(ex, "Event {EventId} was saved but the notification failed.", created.Id);
        }
    }

    /// <summary>The server validates again: it does not rely on the Agent to protect its columns.</summary>
    private static NewEventData ToNewEventData(IncomingEventDto incoming)
    {
        var priority = IngestionPriority.Normalize(incoming.Priority)
            ?? throw new DomainValidationException("Unknown priority.");

        Limit(incoming.IngestionKey, IngestionLimits.IngestionKeyMaxLength, nameof(incoming.IngestionKey));
        Limit(incoming.SourceId, IngestionLimits.SourceIdMaxLength, nameof(incoming.SourceId));
        Limit(incoming.Title, IngestionLimits.TitleMaxLength, nameof(incoming.Title));
        Limit(incoming.Description, IngestionLimits.DescriptionMaxLength, nameof(incoming.Description));
        Limit(incoming.Location, IngestionLimits.LocationMaxLength, nameof(incoming.Location));

        if (incoming.OccurredAt == default)
        {
            throw new DomainValidationException("OccurredAt is required.");
        }

        return new NewEventData(incoming.IngestionKey, incoming.SourceId, incoming.Title, incoming.Description,
            incoming.Location, Enum.Parse<EventPriority>(priority), incoming.OccurredAt);
    }

    private static void Limit(string? value, int maxLength, string field)
    {
        if (value?.Length > maxLength)
        {
            throw new DomainValidationException($"{field} is limited to {maxLength} characters.");
        }
    }
}
