using Microsoft.AspNetCore.Authorization;
using POS_System.Helpers;
using Microsoft.AspNetCore.Mvc;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class PermissionController : Controller
    {
        private readonly IPermissionRepository _permision;
        public PermissionController(IPermissionRepository permision)
        {
            _permision = permision;
        }
        public async Task<IActionResult> Index()
        {
            var permissions = await _permision.GetAllPermissionsAsync();
            return View("Index", this.ToPage(permissions.OrderBy(p => p.PermissionId), p => p.Name));
        }
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            return View("Create");
        }
        [HttpPost]
        public async Task<IActionResult> Store(Permission permission)
        {
            if (!ModelState.IsValid)
            {
                this.ToastError("Please check the form and try again.");
                return View("Create", permission);
            }
            var result = await _permision.AddPermissionAsync(permission);
            if (result)
            {
                this.Log($"Permission name {permission.Name} added.");
                this.ToastSuccess("The permission was added.");
                return RedirectToAction("Index");
            }

            this.ToastError("Please enter a name that is not used yet.");
            return View("Create", permission);
        }
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var permission = await _permision.GetPermissionByIdAsync(id);

            return View("Edit", permission);
        }
        [HttpPost]
        public async Task<IActionResult> Update(Permission permission)
        {
            if (!ModelState.IsValid)
            {
                this.ToastError("Please check the form and try again.");
                return View("Edit", permission);
            }
            var old = await this.BeforeAsync<Permission>(p => p.PermissionId == permission.PermissionId);
            var result = await _permision.UpdatePermissionAsync(permission);
            if (result)
            {
                this.Log($"Permission name changed: {old?.Name} → {permission.Name}.");
                this.ToastSuccess("The permission was updated.");
                return RedirectToAction("Index");
            }

            this.ToastError("Please enter a name that is not used yet.");
            return View("Edit", permission);
        }
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var permission = await _permision.GetPermissionByIdAsync(id);

            return View("Delete", permission);
        }
        [HttpPost]
        public async Task<IActionResult> Destoy(Permission permission)
        {
            if (!ModelState.IsValid)
            {
                this.ToastError("Please check the form and try again.");
                return View("Delete", permission);
            }
            var old = await this.BeforeAsync<Permission>(p => p.PermissionId == permission.PermissionId);
            var result = await _permision.DeletePermissionAsync(permission);
            if (result)
            {
                this.Log($"Permission name {old?.Name} deleted.");
                this.ToastSuccess("The permission was deleted.");
                return RedirectToAction("Index");
            }

            return View("Delete", permission);
        }
    }
}
