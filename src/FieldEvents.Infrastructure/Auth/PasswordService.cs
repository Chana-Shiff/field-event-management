using FieldEvents.Application.Auth;
using FieldEvents.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace FieldEvents.Infrastructure.Auth;

/// <summary>The framework's PBKDF2 hasher (ADR-05).</summary>
public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
