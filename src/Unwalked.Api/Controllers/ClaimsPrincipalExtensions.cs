using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Unwalked.Api.Controllers;

internal static class ClaimsPrincipalExtensions
{
    public static Guid UserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
