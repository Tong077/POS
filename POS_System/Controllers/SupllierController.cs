using Microsoft.AspNetCore.Authorization;
using POS_System.Helpers;
using Microsoft.AspNetCore.Mvc;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class SupllierController : Controller
    {
        private readonly ISupplierRepository _supplierRepository;
        private readonly IProductRepository _product;
        public SupllierController(ISupplierRepository supplierRepository, IProductRepository product)
        {
            _product = product;
            _supplierRepository = supplierRepository;
        }
        public async Task<IActionResult> Index()
        {
            var result = await _supplierRepository.GetAll();
            ViewBag.Counts = (await _product.GetAll()).GroupBy(p => p.Supplier?.SupplierId ?? p.SupplierId ?? 0).ToDictionary(g => g.Key, g => g.Count());
            return View("Index", this.ToPage(result.OrderBy(s => s.SupplierName), s => $"{s.SupplierName} {s.Phone} {s.Email} {s.Address}"));
        }

        [Authorize(Policy = "Create")]
        public ActionResult Create(int? count = 1)
        {
            
            var suppliers = Enumerable.Range(0, count!.Value).Select(_ => new Supplier()).ToList();
            return View(suppliers);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Store(List<Supplier> suppliers)
        {
            if (suppliers == null || !suppliers.Any())
            {
                ModelState.AddModelError("", "Please enter at least one valid supplier.");

                return View("Create", suppliers);
            }

           
            var validSuppliers = suppliers
                .Where(s => !string.IsNullOrWhiteSpace(s.SupplierName))
                .ToList();

            if (!validSuppliers.Any())
            {
                ModelState.AddModelError("", "Please enter at least one valid supplier.");
                return View("Create", suppliers);
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var supplier in validSuppliers)
            {
                supplier.SupplierName = supplier.SupplierName.Trim();
                if (names.Add(supplier.SupplierName) && !await _supplierRepository.NameExists(supplier.SupplierName)) continue;
                ModelState.AddModelError("", $"The supplier \"{supplier.SupplierName}\" already exists.");
                return View("Create", validSuppliers);
            }

            var result = await _supplierRepository.Addrang(validSuppliers);
            if (result)
            {
                this.ToastSuccess("The supplier was added.");
                return RedirectToAction("Index");
            }

            ModelState.AddModelError("", "Failed to create suppliers. Please try again.");
            return View("Create", suppliers);
        }
        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int SupplierId)
        {
            var sup = await _supplierRepository.GetById(SupplierId);
            if (sup == null) return NotFound();
            return View("Edit", sup);
        }
        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(Supplier supplier)
        {
            if (!ModelState.IsValid)
            {
                return View("Edit", supplier);
            }
            supplier.SupplierName = supplier.SupplierName.Trim();
            if (await _supplierRepository.NameExists(supplier.SupplierName, supplier.SupplierId))
            {
                ModelState.AddModelError("SupplierName", "Another supplier already uses this name.");
                return View("Edit", supplier);
            }
            var result = await _supplierRepository.Update(supplier);
            if (result)
            {
                this.ToastSuccess("The supplier was updated.");
                return RedirectToAction("Index");
            }
            return View("Edit", supplier);
        }
        [HttpGet]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Delete(int SupplierId)
        {
            var result = await _supplierRepository.GetById(SupplierId);
            if (result == null) return NotFound();
            return View("Delete", result);
        }
        [HttpPost]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Destroy(Supplier supplier)
        {
            if (!ModelState.IsValid)
            {
                return View("Delete", supplier);
            }
            var result = await _supplierRepository.Delete(supplier);
            if (result)
            {
                this.ToastSuccess("The supplier was deleted.");
                return RedirectToAction("Index");
            }
            this.ToastWarning("This supplier is used by other records, so it cannot be deleted.");
            return RedirectToAction("Index");
        }


    }
}
