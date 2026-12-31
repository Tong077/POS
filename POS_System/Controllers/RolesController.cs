using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class RolesController : Controller
    {
        private readonly IApplicationRoleRepository _roles;
        public RolesController(IApplicationRoleRepository roles)
        {
            _roles = roles;
        }

        public async Task<IActionResult> Index()
        {
            var roles = await _roles.GetAllRolesAsync();
            return View("Index", this.ToPage(roles.OrderBy(r => r.Id), r => $"{r.RoleName} {r.Description}"));
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View("Create", new ApplicationRole { IsActive = true });
        }

        [HttpPost]
        public async Task<IActionResult> Store(ApplicationRole role)
        {
            if (string.IsNullOrWhiteSpace(role.RoleName)) ModelState.AddModelError("RoleName", "Please enter the role name.");
            if (!ModelState.IsValid) return View("Create", role);

            role.Id = 0;
            role.RoleName = role.RoleName!.Trim();
            if (await _roles.create(role))
            {
                this.Log($"Role {role.RoleName} added.");
                this.ToastSuccess("The role was added.");
                return RedirectToAction("Index");
            }
            this.ToastError("A role with this name already exists.");
            return View("Create", role);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var role = await _roles.GetRoleByIdAsync(id);
            if (role == null) return NotFound();
            return View("Edit", role);
        }

        [HttpPost]
        public async Task<IActionResult> Update(ApplicationRole role)
        {
            if (!ModelState.IsValid) return View("Edit", role);
            var old = await this.BeforeAsync<ApplicationRole>(r => r.RoleId == role.RoleId);
            if (await _roles.update(role))
            {
                this.Log($"Role {old?.RoleName} changed." + ActivityHelper.Changes(("Name", old?.RoleName, role.RoleName), ("Description", old?.Description, role.Description)));
                this.ToastSuccess("The role was updated.");
                return RedirectToAction("Index");
            }
            this.ToastError("The role was not saved. The name may already exist, or it is the Admin role.");
            return View("Edit", role);
        }

        [HttpGet]
        public async Task<IActionResult> Delete(Guid id)
        {
            var role = await _roles.GetRoleByIdAsync(id);
            if (role == null) return NotFound();
            return View("Delete", role);
        }

        [HttpPost]
        public async Task<IActionResult> Destroy(ApplicationRole role)
        {
            var old = await this.BeforeAsync<ApplicationRole>(r => r.RoleId == role.RoleId);
            if (await _roles.delete(role))
            {
                this.Log($"Role {old?.RoleName} deleted.");
                this.ToastSuccess("The role was deleted.");
            }
            else this.ToastWarning("This role is still used by people (or it is Admin), so it cannot be deleted.");
            return RedirectToAction("Index");
        }
    }
}
