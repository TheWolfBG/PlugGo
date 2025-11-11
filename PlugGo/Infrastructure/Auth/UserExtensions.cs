using System.Security.Claims;

namespace PlugGo.Infrastructure.Auth
{
    public static class UserExtensions
    {
        public static string GetUserId(this ClaimsPrincipal u) => u.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        public static string GetDisplayName(this ClaimsPrincipal u) => u.Identity?.Name ?? u.FindFirstValue("name") ?? "Потребител";
    }
}
