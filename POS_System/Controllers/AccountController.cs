using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;
using POS_System.Service;

namespace POS_System.Controllers
{
    // Only Admin manages users. Login, Logout and Profile are open below.
    [Authorize]
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EntityConntext _context;
        private readonly IApplicationRoleRepository _roles;
        private readonly IImageRepository _image;

        public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager,
            EntityConntext context, IApplicationRoleRepository roles, IImageRepository image)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
            _roles = roles;
            _image = image;
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users.ToListAsync();
            var userViewModels = new List<UserViewModel>();
            foreach (var user in users)
            {
                userViewModels.Add(await ToViewModel(user));
            }
            return View(this.ToPage(userViewModels.OrderBy(u => u.DisplayUsername), u => $"{u.DisplayUsername} {u.Email} {string.Join(" ", u.Roles)}"));
        }

        // New database: the first person to register becomes Admin. After that only Admin can add users.
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Register()
        {
            var firstUser = !await _userManager.Users.AnyAsync();
            if (!firstUser && !User.IsInRole("Admin")) return RedirectToAction("Login");
            return await RegisterView(new RegisterDTO(), firstUser);
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Register(RegisterDTO model)
        {
            var firstUser = !await _userManager.Users.AnyAsync();
            if (!firstUser && !User.IsInRole("Admin")) return Forbid();

            if (firstUser)
            {
                if (!await _context.ApplicationRoles.AnyAsync(r => r.RoleName == "Admin"))
                    await _roles.create(new ApplicationRole { RoleName = "Admin", Description = "Full access", IsActive = true });
                model.SelectedRole = "Admin";
            }

            var role = await FindRole(model.SelectedRole);
            if (role == null) ModelState.AddModelError("SelectedRole", "Please select a role.");
            if (!ModelState.IsValid) return await RegisterView(model, firstUser);

            var user = new ApplicationUser
            {
                UserName = Guid.NewGuid().ToString(),
                Email = model.Email,
                DisplayUsername = model.Username?.Trim()
            };
            if (!await SaveImage(user, model.Image)) return await RegisterView(model, firstUser);

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                await _image.DeleteAsync(user.ImagePath, ImageFolder.Users);
                AddErrors(result);
                return await RegisterView(model, firstUser);
            }

            await _userManager.AddToRoleAsync(user, role!.RoleName!);
            this.Log($"User {user.DisplayUsername} added with the role {role.RoleName}.", userId: firstUser ? user.Id : null);
            if (firstUser)
            {
                this.ToastSuccess("Your admin account is ready. Please log in.");
                return RedirectToAction("Login");
            }
            if (role.RoleName == "Admin")
            {
                this.ToastSuccess($"{user.DisplayUsername} was added.");
                return RedirectToAction("Index");
            }
            this.ToastSuccess($"{user.DisplayUsername} was added. Now choose what they can do.");
            return RedirectToAction("Edit", "ApplyPermission", new { id = user.Id });
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(string ID)
        {
            var user = string.IsNullOrEmpty(ID) ? null : await _userManager.FindByIdAsync(ID);
            if (user == null) return NotFound();
            return await EditView("Edit", await ToEditModel(user));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public Task<IActionResult> Update(EditUserDTO model) => SaveUser(model, "Edit", canChangeRole: true);

        [HttpGet]
        public async Task<IActionResult> Profile(string? id)
        {
            // Other people's profiles are only for Admin
            var myId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(id)) id = myId;
            if (id != myId && !User.IsInRole("Admin")) return Forbid();

            var user = await _userManager.FindByIdAsync(id!);
            if (user == null) return NotFound();
            return await EditView("Profile", await ToEditModel(user));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateProFile(EditUserDTO model)
        {
            var isAdmin = User.IsInRole("Admin");
            if (model.Id != _userManager.GetUserId(User) && !isAdmin) return Forbid();
            return await SaveUser(model, "Profile", canChangeRole: isAdmin);
        }

        private async Task<IActionResult> SaveUser(EditUserDTO model, string view, bool canChangeRole)
        {
            var user = string.IsNullOrEmpty(model.Id) ? null : await _userManager.FindByIdAsync(model.Id);
            if (user == null) return NotFound();
            model.CurrentImagePath = user.ImagePath;

            if (string.IsNullOrWhiteSpace(model.DisplayUsername)) ModelState.AddModelError("DisplayUsername", "Please enter the username.");
            if (string.IsNullOrWhiteSpace(model.Email)) ModelState.AddModelError("Email", "Please enter the email.");

            var currentRoles = await _userManager.GetRolesAsync(user);
            var role = canChangeRole ? await FindRole(model.SelectedRole) : null;
            if (canChangeRole)
            {
                if (role == null) ModelState.AddModelError("SelectedRole", "Please select a role.");
                else if (role.RoleName != "Admin" && await IsLastAdmin(user)) ModelState.AddModelError("SelectedRole", "This is the last Admin. Add another Admin first.");
            }
            else
            {
                model.SelectedRole = currentRoles.FirstOrDefault();
            }
            if (!ModelState.IsValid) return await EditView(view, model);

            var (oldName, oldEmail) = (user.DisplayUsername, user.Email);
            var oldImage = user.ImagePath;
            if (model.RemoveImage) user.ImagePath = null;
            if (!await SaveImage(user, model.Image)) return await EditView(view, model);

            user.UserName = model.DisplayUsername!.Trim();
            user.DisplayUsername = user.UserName;
            user.Email = model.Email!.Trim();
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                if (user.ImagePath != oldImage) await _image.DeleteAsync(user.ImagePath, ImageFolder.Users);
                AddErrors(result);
                return await EditView(view, model);
            }
            if (user.ImagePath != oldImage) await _image.DeleteAsync(oldImage, ImageFolder.Users);

            if (role != null && !(currentRoles.Count == 1 && currentRoles[0] == role.RoleName))
            {
                await _userManager.RemoveFromRolesAsync(user, currentRoles);
                await _userManager.AddToRoleAsync(user, role.RoleName!);
                await _userManager.UpdateSecurityStampAsync(user); // the old login stops working
            }

            if (user.Id == _userManager.GetUserId(User)) await _signInManager.RefreshSignInAsync(user);

            this.Log($"User {oldName} changed." + ActivityHelper.Changes(("Name", oldName, user.DisplayUsername), ("Email", oldEmail, user.Email),
                ("Role", string.Join(", ", currentRoles), role?.RoleName ?? string.Join(", ", currentRoles))) + (user.ImagePath != oldImage ? " Picture changed." : ""));
            this.ToastSuccess("Changes were saved.");
            return view == "Profile" ? RedirectToAction("Profile", new { id = user.Id }) : RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(string Id)
        {
            var user = string.IsNullOrEmpty(Id) ? null : await _userManager.FindByIdAsync(Id);
            if (user == null) return NotFound();
            return View(await ToViewModel(user));
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteConfirmed(string Id)
        {
            var user = string.IsNullOrEmpty(Id) ? null : await _userManager.FindByIdAsync(Id);
            if (user == null) return NotFound();

            if (user.Id == _userManager.GetUserId(User))
                this.ToastWarning("You cannot delete your own account.");
            else if (await IsLastAdmin(user))
                this.ToastWarning("You cannot delete the last Admin.");
            else if (await _context.sales.AnyAsync(s => s.UserId == user.Id))
                this.ToastWarning("This user has sales, so the account cannot be deleted. Remove their permissions instead.");
            else
            {
                await _context.RolePermissions.Where(p => p.UserID == user.Id).ExecuteDeleteAsync();
                var result = await _userManager.DeleteAsync(user);
                if (result.Succeeded)
                {
                    await _image.DeleteAsync(user.ImagePath, ImageFolder.Users);
                    this.Log($"User {user.DisplayUsername} deleted.");
                    this.ToastSuccess("The user was deleted.");
                }
                else this.ToastError("The user was not deleted. Please try again.");
            }
            return RedirectToAction("Index");
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
            if (!await _userManager.Users.AnyAsync()) return RedirectToAction("Register");
            return View(new LoginDTO { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Login(LoginDTO model)
        {
            if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrEmpty(model.Password))
            {
                this.ToastWarning("Please enter your email and password.");
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user == null)
            {
                this.ToastError("Invalid email or password.");
                return View(model);
            }

            var wasLocked = await _userManager.IsLockedOutAsync(user); // more tries while locked are not written again
            var result = await _signInManager.PasswordSignInAsync(user, model.Password, isPersistent: false, lockoutOnFailure: true);
            if (result.IsLockedOut)
            {
                if (!wasLocked) this.Log("5 wrong passwords. The login is locked for 10 minutes.", important: true, area: "Login", userId: user.Id);
                this.ToastError("Too many wrong passwords. Please wait 10 minutes.");
                return View(model);
            }
            if (!result.Succeeded)
            {
                this.Log("Wrong password.", important: true, area: "Login", userId: user.Id);
                this.ToastError("Invalid email or password.");
                return View(model);
            }

            this.Log("Logged in.", area: "Login", userId: user.Id);
            this.ToastSuccess($"Welcome back, {user.DisplayUsername ?? user.Email}!");
            return Url.IsLocalUrl(model.ReturnUrl) ? Redirect(model.ReturnUrl!) : RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            HttpContext.Session.Clear();
            if (User.Identity?.IsAuthenticated == true) this.Log("Logged out.", area: "Login");
            this.ToastSuccess("You are logged out. See you soon!");
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        public IActionResult AccessDenied() => View();

        // ---------- helpers ----------

        private async Task<ApplicationRole?> FindRole(string? name) =>
            string.IsNullOrEmpty(name) ? null : await _context.ApplicationRoles.FirstOrDefaultAsync(r => r.IsActive && r.RoleName == name);

        private async Task<bool> IsLastAdmin(ApplicationUser user)
        {
            var admins = await _userManager.GetUsersInRoleAsync("Admin");
            return admins.Count == 1 && admins[0].Id == user.Id;
        }

        private async Task<bool> SaveImage(ApplicationUser user, IFormFile? image)
        {
            if (image == null || image.Length == 0) return true;
            var (fileName, error) = await _image.UploadAsync(image, ImageFolder.Users);
            if (error != null)
            {
                ModelState.AddModelError("Image", error);
                return false;
            }
            user.ImagePath = _image.GetUrl(fileName, ImageFolder.Users);
            return true;
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
        }

        private async Task<SelectList> RoleList(string? selected) =>
            new(await _context.ApplicationRoles.Where(r => r.IsActive).ToListAsync(), "RoleName", "RoleName", selected);

        private async Task<IActionResult> RegisterView(RegisterDTO model, bool firstUser)
        {
            ViewBag.Roles = await RoleList(model.SelectedRole);
            ViewBag.FirstUser = firstUser;
            return View("Register", model);
        }

        private async Task<IActionResult> EditView(string view, EditUserDTO model)
        {
            ViewBag.Roles = await RoleList(model.SelectedRole);
            return View(view, model);
        }

        private async Task<EditUserDTO> ToEditModel(ApplicationUser user) => new()
        {
            Id = user.Id,
            Username = user.UserName,
            DisplayUsername = user.DisplayUsername,
            Email = user.Email,
            SelectedRole = (await _userManager.GetRolesAsync(user)).FirstOrDefault(),
            CurrentImagePath = user.ImagePath
        };

        private async Task<UserViewModel> ToViewModel(ApplicationUser user) => new()
        {
            Id = user.Id,
            Username = user.DisplayUsername ?? user.UserName ?? "",
            DisplayUsername = user.DisplayUsername ?? user.Email,
            Email = user.Email ?? "",
            Roles = (await _userManager.GetRolesAsync(user)).ToList(),
            ImagePath = user.ImagePath ?? ""
        };
    }
}
