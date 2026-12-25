using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public interface IApplyPermissionRepository
    {
        Task<List<string>> GetUserPermissionsAsync(string userId);
        Task<bool> HasPermissionAsync(string userId, string permission);
        Task<List<UserPermissionDto>> GetUsersAsync();
        Task<bool> SetPermissionsAsync(string userId, List<int> permissionIds);
}
}
