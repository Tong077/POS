using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Service;

namespace POS_System.Controllers
{
    // Only Admin: the files have costs and customer phone numbers
    [Authorize(Roles = "Admin")]
    public class ExportController : Controller
    {
        private readonly IExportRepository _export;
        public ExportController(IExportRepository export)
        {
            _export = export;
        }

        // Example: /Export/Excel/products
        [HttpGet]
        public async Task<IActionResult> Excel(string id)
        {
            var file = await _export.CreateAsync(id);
            if (file == null) return NotFound();
            return File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{id}-{DateTime.Now:yyyy-MM-dd}.xlsx");
        }
    }
}
