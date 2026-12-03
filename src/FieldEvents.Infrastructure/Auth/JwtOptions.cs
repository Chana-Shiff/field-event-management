namespace FieldEvents.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "FieldEvents";
    public string Audience { get; set; } = "FieldEvents.Web";
    /// <summary>At least 32 bytes. From user secrets or environment, never from a committed file.</summary>
    public string SigningKey { get; set; } = string.Empty;
    public int LifetimeMinutes { get; set; } = 60;
}
