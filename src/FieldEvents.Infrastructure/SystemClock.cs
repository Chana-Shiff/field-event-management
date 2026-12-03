using FieldEvents.Domain.Abstractions;

namespace FieldEvents.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
