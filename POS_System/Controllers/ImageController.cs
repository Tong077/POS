using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Helpers;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class ImageController : Controller
    {
        private const long MaxUpload = 105 * 1024 * 1024; // 20 pictures of 5MB
        private readonly IImageRepository _image;
        public ImageController(IImageRepository image)
        {
            _image = image;
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index() => View("Index", await _image.GetAllAsync());

        // Uploaded pictures can be selected in the product form
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [RequestSizeLimit(MaxUpload)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUpload)]
        public async Task<IActionResult> Upload(List<IFormFile> files)
        {
            int saved = 0;
            string? lastError = files.Count == 0 ? "Please choose a picture." : null;
            foreach (var file in files.Take(20))
            {
                var (_, error) = await _image.UploadAsync(file, ImageFolder.Products);
                if (error == null) saved++;
                else lastError = $"{file.FileName}: {error}";
            }
            if (files.Count > 20) lastError = $"Only 20 at one time: {files.Count - 20} not saved.";
            if (saved > 0) this.Log($"{saved} picture(s) uploaded.");
            if (lastError != null) this.ToastWarning(saved > 0 ? $"{saved} saved. {lastError}" : lastError);
            else this.ToastSuccess($"{saved} picture(s) saved.");
            return RedirectToAction("Index");
        }

        // The Pictures page sends every picture alone, so one bad picture does not stop the others
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UploadOne(IFormFile? file)
        {
            if (file == null || file.Length == 0) return Json(new { success = false, message = "This file is empty." });
            var (fileName, error) = await _image.UploadAsync(file, ImageFolder.Products);
            if (error == null) this.Log($"Picture uploaded: {file.FileName}");
            return Json(new { success = error == null, message = error, fileName });
        }

        // Each value is "folder/file name"
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Remove(List<string> selected)
        {
            int deleted = 0;
            foreach (var parts in selected.Select(s => s.Split('/', 2)).Where(p => p.Length == 2 && ImageFolder.All.Contains(p[0])))
                if (await _image.DeleteAsync(parts[1], parts[0])) deleted++;

            if (deleted > 0) this.Log($"{deleted} picture(s) deleted.", important: true);
            if (deleted == selected.Count && deleted > 0) this.ToastSuccess($"{deleted} picture(s) deleted.");
            else if (selected.Count == 0) this.ToastWarning("Please select a picture first.");
            else this.ToastWarning($"{deleted} deleted. {selected.Count - deleted} not deleted because it is still used or not found.");
            return RedirectToAction("Index");
        }

        // For "Choose from library" in the product form
        [HttpGet]
        public async Task<IActionResult> GetProductImages() =>
            Json((await _image.GetAllAsync(ImageFolder.Products)).Select(i => new { i.FileName, i.Url, i.UsedBy }));
    }
}
