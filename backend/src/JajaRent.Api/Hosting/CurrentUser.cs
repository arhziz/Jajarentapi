using System.Security.Claims;
using JajaRent.Application;
using JajaRent.Domain;

namespace JajaRent.Api.Hosting;

public sealed class CurrentUser(IHttpContextAccessor context) : ICurrentUser
{
    public Guid Id =>
        Guid.TryParse(context.HttpContext?.User.FindFirstValue("sub"), out var id)
            ? id
            : throw new ApiException(401, "Authentication required.");
    public bool IsAdmin => context.HttpContext?.User.IsInRole(Roles.Admin) == true;
}
