using Microsoft.AspNetCore.Identity;
using NewageLegal.Core.Models.Identity;

namespace NewageLegal.Web.Middleware
{
    /// <summary>
    /// Intercepts every authenticated request and forces the user to change their
    /// password before proceeding, when ApplicationUser.MustChangePassword is true.
    /// </summary>
    public class ForcePasswordChangeMiddleware
    {
        private readonly RequestDelegate _next;

        // Paths that are always allowed through — prevents redirect loops
        private static readonly HashSet<string> _allowedPaths = new(StringComparer.OrdinalIgnoreCase)
        {
            "/Account/ForceChangePassword",
            "/Account/Login",
            "/Account/Logout",
            "/Account/AccessDenied",
        };

        public ForcePasswordChangeMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, UserManager<ApplicationUser> userManager)
        {
            var path = context.Request.Path.Value ?? string.Empty;

            // Only act on authenticated users not already on an allowed path
            if (context.User.Identity?.IsAuthenticated == true
                && !_allowedPaths.Contains(path)
                && !path.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith("/css/", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith("/js/", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith("/img/", StringComparison.OrdinalIgnoreCase))
            {
                var user = await userManager.GetUserAsync(context.User);
                if (user != null && user.MustChangePassword)
                {
                    context.Response.Redirect("/Account/ForceChangePassword");
                    return;
                }
            }

            await _next(context);
        }
    }

    public static class ForcePasswordChangeMiddlewareExtensions
    {
        public static IApplicationBuilder UseForcePasswordChange(this IApplicationBuilder app)
            => app.UseMiddleware<ForcePasswordChangeMiddleware>();
    }
}
