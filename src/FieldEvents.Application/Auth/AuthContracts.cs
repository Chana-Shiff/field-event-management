using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Auth;

public sealed record LoginRequest(string UserName, string Password);

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string DisplayName, UserRole Role);

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessToken Issue(User user);
}

public interface IAuthService
{
    /// <returns>Null when the credentials are wrong.</returns>
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct);
}

public sealed class AuthService : IAuthService
{
    public Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct) =>
        throw new NotImplementedException("Step 6a: login.");
}
