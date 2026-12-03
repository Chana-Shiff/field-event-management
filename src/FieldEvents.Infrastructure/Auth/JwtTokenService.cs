using FieldEvents.Application.Auth;
using FieldEvents.Domain.Users;

namespace FieldEvents.Infrastructure.Auth;

/// <summary>Skeleton: token issuing arrives with the login screen (step 6a).</summary>
public sealed class JwtTokenService : ITokenService
{
    public AccessToken Issue(User user) => throw new NotImplementedException("Step 6a: login.");
}
