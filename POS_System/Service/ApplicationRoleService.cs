using Dapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;
using POS_System.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace POS_System.Service
{
    public class ApplicationRoleService : IApplicationRoleRepository
    {
        private readonly EntityConntext _context;
        private readonly DapperConnection _dapper;
        private readonly IPolicyRepositovy _policyManager;

        private readonly ILogger<ApplicationRoleService> _logger;

        public ApplicationRoleService(
            EntityConntext context,
            DapperConnection dapper,

            ILogger<ApplicationRoleService> logger, IPolicyRepositovy policy)
        {
            _context = context;
            _dapper = dapper;
            _policyManager = policy;
            _logger = logger;
        }

        public async Task<bool> create(ApplicationRole applicationRole)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _logger.LogInformation($"Creating role: {applicationRole.RoleName}");

                // Check for duplicate role name in ApplicationRoles
                var existingRole = await _context.ApplicationRoles
                    .FirstOrDefaultAsync(r => r.RoleName.ToLower() == applicationRole.RoleName.ToLower());

                if (existingRole != null)
                {
                    _logger.LogWarning($"Role '{applicationRole.RoleName}' already exists.");
                    await transaction.RollbackAsync();
                    return false;
                }

                // Generate a single GUID for both ApplicationRole and AspNetRole
                var roleId = Guid.NewGuid();
                var roleIdString = roleId.ToString();

                // Add to AspNetRoles first (Identity table)
                var aspNetRole = new IdentityRole
                {
                    Id = roleIdString,
                    Name = applicationRole.RoleName,
                    NormalizedName = applicationRole.RoleName.ToUpper(),
                    ConcurrencyStamp = Guid.NewGuid().ToString()
                };

                _context.Roles.Add(aspNetRole);
                var efResult1 = await _context.SaveChangesAsync() > 0;
                if (!efResult1)
                {
                    _logger.LogError($"Failed to create role in AspNetRoles: {applicationRole.RoleName}");
                    await transaction.RollbackAsync();
                    return false;
                }

                // Add to ApplicationRoles with the SAME Id
                applicationRole.RoleId = roleId;
                _context.ApplicationRoles.Add(applicationRole);
                var efResult2 = await _context.SaveChangesAsync() > 0;
                if (!efResult2)
                {
                    _logger.LogError($"Failed to create role in ApplicationRoles: {applicationRole.RoleName}");
                    await transaction.RollbackAsync();
                    return false;
                }

                // Create corresponding policy
                string policyName = $"{applicationRole.RoleName}Only";
                _logger.LogInformation($"Creating policy: {policyName}");

                _policyManager.AddPolicy(policyName, policyBuilder =>
                {
                    policyBuilder.RequireRole(applicationRole.RoleName);
                });

                await transaction.CommitAsync();
                _logger.LogInformation($"Role '{applicationRole.RoleName}' and policy '{policyName}' created successfully.");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error creating role '{applicationRole.RoleName}' or policy.");
                await transaction.RollbackAsync();
                throw;
            }
        }


        public async Task<bool> delete(ApplicationRole applicationRole)
        {
            var role = await _context.ApplicationRoles.FirstOrDefaultAsync(r => r.RoleId == applicationRole.RoleId);
            if (role == null || role.RoleName == "Admin") return false;

            // Do not delete a role that people still have
            var roleId = role.RoleId.ToString();
            if (await _context.UserRoles.AnyAsync(ur => ur.RoleId == roleId)) return false;

            var aspNetRole = await _context.Roles.FirstOrDefaultAsync(r => r.Id == roleId);
            if (aspNetRole != null) _context.Roles.Remove(aspNetRole);
            _context.ApplicationRoles.Remove(role);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<IEnumerable<ApplicationRole>> GetAllRolesAsync()
        {
            _logger.LogInformation("Retrieving all roles.");
            var sql = "SELECT * FROM ApplicationRoles";
            var role = await _dapper.Connection.QueryAsync<ApplicationRole>(sql);
            return role;
        }

        public async Task<ApplicationRole> GetRoleByIdAsync(Guid id)
        {
            _logger.LogInformation($"Retrieving role by ID: {id}");
            return await _context.ApplicationRoles.FirstOrDefaultAsync(x => x.RoleId == id);
        }

        public async Task<bool> update(ApplicationRole applicationRole)
        {
            var role = await _context.ApplicationRoles.FirstOrDefaultAsync(r => r.RoleId == applicationRole.RoleId);
            var newName = applicationRole.RoleName?.Trim();
            if (role == null || string.IsNullOrEmpty(newName)) return false;

            // The system checks the name "Admin", so it cannot be renamed or turned off
            if (role.RoleName == "Admin" && (newName != "Admin" || !applicationRole.IsActive)) return false;
            if (await _context.ApplicationRoles.AnyAsync(r => r.RoleId != role.RoleId && r.RoleName == newName)) return false;

            role.RoleName = newName;
            role.Description = applicationRole.Description;
            role.IsActive = applicationRole.IsActive;

            var roleId = role.RoleId.ToString();
            var aspNetRole = await _context.Roles.FirstOrDefaultAsync(r => r.Id == roleId);
            if (aspNetRole != null)
            {
                aspNetRole.Name = newName;
                aspNetRole.NormalizedName = newName.ToUpperInvariant();
            }
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
