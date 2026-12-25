
using Dapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Build.Framework;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;
using POS_System.Models.DTO;
using static Dapper.SqlMapper;

namespace POS_System.Service
{
    public class ApplyPermissionService : IApplyPermissionRepository
    {
        private readonly EntityConntext _context;
        private readonly DapperConnection _dapper;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHttpContextAccessor _httpContextAccessor;
        public ApplyPermissionService(EntityConntext context, DapperConnection dapperConnection, UserManager<ApplicationUser> userManager, IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _dapper = dapperConnection;
            _userManager = userManager;
            _httpContextAccessor = httpContextAccessor;
        }

        // Every user with their permissions, also users who have nothing yet
        public async Task<List<UserPermissionDto>> GetUsersAsync()
        {
            var admins = (await _userManager.GetUsersInRoleAsync("Admin")).Select(u => u.Id).ToHashSet();
            var given = (await _context.RolePermissions.AsNoTracking().Include(r => r.Permission)
                .Where(r => r.UserID != null && r.Permission != null).OrderBy(r => r.PermissionId).ToListAsync())
                .ToLookup(r => r.UserID);
            var users = await _userManager.Users.AsNoTracking().ToListAsync();
            return users.Select(u => new UserPermissionDto
            {
                UserID = u.Id,
                Name = u.DisplayUsername ?? u.Email ?? "User",
                ImagePath = u.ImagePath,
                IsAdmin = admins.Contains(u.Id),
                PermissionIds = given[u.Id].Select(r => r.PermissionId).Distinct().ToList(),
                PermissionNames = given[u.Id].Select(r => r.Permission!.Name ?? "").Distinct().ToList()
            }).OrderBy(u => u.IsAdmin).ThenBy(u => u.Name).ToList();
        }

        // Gives the user exactly these permissions and takes away the others
        public async Task<bool> SetPermissionsAsync(string userId, List<int> permissionIds)
        {
            if (await _userManager.FindByIdAsync(userId) == null) return false;

            var wanted = await _context.Permissions.Where(p => permissionIds.Contains(p.PermissionId)).Select(p => p.PermissionId).ToListAsync();
            var current = await _context.RolePermissions.Where(r => r.UserID == userId).ToListAsync();

            _context.RolePermissions.RemoveRange(current.Where(r => !wanted.Contains(r.PermissionId)));
            foreach (var permissionId in wanted.Except(current.Select(r => r.PermissionId)))
                _context.RolePermissions.Add(new RolePermission { UserID = userId, PermissionId = permissionId });
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<string>> GetUserPermissionsAsync(string userId)
        {
            return await _context.RolePermissions
                .Where(rp => rp.UserID == userId)
                .Join(_context.Permissions,
                    rp => rp.PermissionId,
                    p => p.PermissionId,
                    (rp, p) => p.Name)
                .ToListAsync();
        }


        public async Task<bool> HasPermissionAsync(string userId, string permission)
        {
            var result = await _context.RolePermissions
                .Join(_context.Permissions,
                    rp => rp.PermissionId,
                    p => p.PermissionId,
                    (rp, p) => new { rp.UserID, p.Name })
                .AnyAsync(x => x.UserID == userId && x.Name == permission);
            return result;
        }


    }
}

