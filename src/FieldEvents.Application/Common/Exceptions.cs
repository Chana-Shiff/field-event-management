namespace FieldEvents.Application.Common;

public sealed class ConcurrencyConflictException(Exception inner)
    : Exception("The record was changed by another operation.", inner);

public sealed class DuplicateKeyException(Exception inner)
    : Exception("A record with the same unique key already exists.", inner);

/// <summary>Also used for another technician's event, so its existence is not revealed (ADR-05).</summary>
public sealed class NotFoundException(string message) : Exception(message);
