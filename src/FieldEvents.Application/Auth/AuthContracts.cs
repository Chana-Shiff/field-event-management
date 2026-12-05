using FieldEvents.Application.Abstractions;
using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Auth;

public sealed record LoginRequest(string UserName, string Password);

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string DisplayName, UserRole Role);

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>Password hashing is a framework concern, so it sits behind a port.</summary>
public interface IPasswordService
{
    string Hash(User user, string password);
    bool Verify(User user, string password);
}

public interface ITokenService
{
    AccessToken Issue(User user);
}

public interface IAuthService
{
    /// <returns>Null when the credentials are wrong.</returns>
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct);
}

public sealed class AuthService(IUserRepository users, IPasswordService passwords, ITokenService tokens)
    : IAuthService
{
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByUserNameAsync(request.UserName, ct);
        if (user is null || !passwords.Verify(user, request.Password))
        {
            return null;
        }

        var token = tokens.Issue(user);
        return new LoginResponse(token.Value, token.ExpiresAt, user.DisplayName, user.Role);
    }
}
