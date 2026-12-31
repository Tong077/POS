using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ApplyPermissionController : Controller
    {
        private readonly IApplyPermissionRepository _permissionRepository;
        private readonly EntityConntext _context;

        public ApplyPermissionController(IApplyPermissionRepository permissionRepository, EntityConntext context)
        {
            _permissionRepository = permissionRepository;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var users = await _permissionRepository.GetUsersAsync();
            return View(this.ToPage(users, u => $"{u.Name} {string.Join(" ", u.PermissionNames)}"));
        }

        // id = the user. All permissions of one user are in one form
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var user = (await _permissionRepository.GetUsersAsync()).FirstOrDefault(u => u.UserID == id);
            if (user == null) return NotFound();
            ViewBag.Permissions = await _context.Permissions.OrderBy(p => p.PermissionId).ToListAsync();
            return View(user);
        }

        [HttpPost]
        public async Task<IActionResult> Edit(string id, List<int> permissionIds)
        {
            var old = await _permissionRepository.GetUserPermissionsAsync(id);
            if (await _permissionRepository.SetPermissionsAsync(id, permissionIds))
            {
                var user = await this.BeforeAsync<ApplicationUser>(u => u.Id == id);
                var now = await _permissionRepository.GetUserPermissionsAsync(id);
                this.Log($"Permissions of {user?.DisplayUsername} saved." + ActivityHelper.Changes(("Can", string.Join(", ", old.Order()), string.Join(", ", now.Order()))));
                this.ToastSuccess("The permissions were saved.");
            }
            else this.ToastError("The user was not found.");
            return RedirectToAction("Index");
        }
    }
}
