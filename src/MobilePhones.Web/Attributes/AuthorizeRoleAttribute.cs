using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MobilePhones.Web.Attributes;

/// <summary>Разграничение прав доступа по роли (seller / manager).</summary>
public class AuthorizeRoleAttribute : AuthorizeAttribute, IAuthorizationFilter
{
    private readonly string _role;

    public AuthorizeRoleAttribute(string role) => _role = role;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }
        if (user.FindFirst(ClaimTypes.Role)?.Value != _role)
            context.Result = new ForbidResult();
    }
}
