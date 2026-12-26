using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using POS_System.Models;

namespace POS_System.Service
{
    // One object per request, so the database is asked only once
    public class CurrentUserService : ICurrentUserRepository
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IApplyPermissionRepository _permission;
        private ApplicationUser? _user;
        private List<string>? _permissions;

        public CurrentUserService(IHttpContextAccessor httpContextAccessor, UserManager<ApplicationUser> userManager, IApplyPermissionRepository permission)
        {
            _httpContextAccessor = httpContextAccessor;
            _userManager = userManager;
            _permission = permission;
        }

        private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;
        public string? Id => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        public bool IsAdmin => Principal?.IsInRole("Admin") == true;

        public async Task<ApplicationUser?> GetAsync()
        {
            if (Id == null) return null;
            return _user ??= await _userManager.FindByIdAsync(Id);
        }

        public async Task<bool> CanAsync(string permission)
        {
            if (Id == null) return false;
            if (IsAdmin) return true;
            _permissions ??= await _permission.GetUserPermissionsAsync(Id);
            return _permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
        }
    }
}
