using System.Security.Claims;
using FieldEvents.Domain.Users;

namespace FieldEvents.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static Actor ToActor(this ClaimsPrincipal user)
    {
        if (!Guid.TryParse(user.FindFirstValue("sub"), out var id)
            || !Enum.TryParse<UserRole>(user.FindFirstValue("role"), out var role))
        {
            throw new InvalidOperationException("The token has no valid 'sub' and 'role' claims.");
        }

        return new Actor(id, role);
    }
}
