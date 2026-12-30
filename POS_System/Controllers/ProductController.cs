using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class ProductController : Controller
    {
        private readonly IProductRepository _product;
        private readonly ICateogyRepository _cateogy;
        private readonly ISupplierRepository _supplier;
        private readonly IImageRepository _image;
        private readonly IInventoryRepository _inventory;
        private readonly ICurrencyRepository _currency;
        private readonly ISettingRepository _setting;
        public ProductController(IProductRepository product, ICateogyRepository cateogy, ISupplierRepository supplier, IImageRepository image,
            IInventoryRepository inventory, ICurrencyRepository currency, ISettingRepository setting)
        {
            _product = product;
            _cateogy = cateogy;
            _supplier = supplier;
            _image = image;
            _inventory = inventory;
            _currency = currency;
            _setting = setting;
        }

        // category and low come from the buttons above the products
        public async Task<IActionResult> Index(int? category, bool low = false)
        {
            var products = await _product.GetAll();
            var lowLevel = _setting.Get().LowStockLevel;
            ViewBag.Categories = (await _cateogy.GetAll()).OrderBy(c => c.CategoryName).ToList();
            ViewBag.LowLevel = lowLevel;
            ViewBag.Category = category;
            ViewBag.Low = low;
            if (category != null) products = products.Where(p => (p.Category?.CategoryId ?? p.CategoryId) == category).ToList();
            if (low) products = products.Where(p => (p.StockQuantity ?? 0) <= lowLevel).ToList();
            return View("Index", this.ToPage(products, p => $"{p.ProductName} {p.Barcode} {p.Description} {p.Category?.CategoryName} {p.Supplier?.SupplierName}"));
        }

        [HttpGet]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Create()
        {
            return await FormView("Create", new Product { Currency = "USD" });
        }

        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Store(Product product, IFormFile? file, string? libraryImage)
        {
            var newProduct = new Product();
            CopyForm(product, newProduct);
            await ValidateProduct(newProduct);
            if (!ModelState.IsValid) return await FormView("Create", product);
            if (!await SaveImage(newProduct, file, libraryImage)) return await FormView("Create", product);

            if (await _product.Create(newProduct))
            {
                this.ToastSuccess($"{newProduct.ProductName} was added. Now add its stock and cost.");
                return RedirectToAction("Create", "Inventory", new { productId = newProduct.ProductId });
            }
            this.ToastError("The product was not saved.");
            return await FormView("Create", product);
        }

        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int productId)
        {
            var product = await _product.GetById(productId);
            if (product == null) return NotFound();
            return await FormView("Edit", product);
        }

        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(int productId, Product product, IFormFile? file, string? libraryImage, bool removeImage)
        {
            var existpro = await _product.GetById(productId);
            if (existpro == null) return NotFound();

            CopyForm(product, existpro);
            await ValidateProduct(existpro);
            if (!ModelState.IsValid) return await FormView("Edit", existpro);

            var oldImage = existpro.Image;
            if (removeImage) existpro.Image = null;
            if (!await SaveImage(existpro, file, libraryImage)) return await FormView("Edit", existpro);

            await _product.update(existpro);
            // A picture changed to another one from the library stays in the library
            if (oldImage != existpro.Image && string.IsNullOrEmpty(libraryImage)) await _image.DeleteAsync(oldImage, ImageFolder.Products);
            this.ToastSuccess($"{existpro.ProductName} was updated.");
            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Delete(int productId)
        {
            var product = await _product.GetById(productId);
            if (product == null) return NotFound();
            return View("Delete", product);
        }

        [HttpPost]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Destroy(int productId)
        {
            // Read the image name from the database, never from the form
            var product = await _product.GetById(productId);
            if (product == null) return NotFound();

            if (await _product.delete(product))
            {
                await _image.DeleteAsync(product.Image, ImageFolder.Products);
                this.ToastSuccess($"{product.ProductName} was deleted.");
            }
            else
            {
                this.ToastWarning("This product has sales, so it cannot be deleted. Edit it and turn off \"Show on POS\" instead.");
            }
            return RedirectToAction("Index");
        }

        private static void CopyForm(Product from, Product to)
        {
            to.ProductName = from.ProductName?.Trim();
            to.Barcode = string.IsNullOrWhiteSpace(from.Barcode) ? null : from.Barcode.Trim();
            to.Price = from.Price;
            to.Currency = from.Currency;
            to.CategoryId = from.CategoryId;
            to.SupplierId = from.SupplierId;
            to.Description = from.Description;
            to.IsActive = from.IsActive;
        }

        private async Task ValidateProduct(Product product)
        {
            if (string.IsNullOrWhiteSpace(product.ProductName)) ModelState.AddModelError("ProductName", "Please enter the product name.");
            else if (await _product.NameExists(product.ProductName, product.ProductId)) ModelState.AddModelError("ProductName", "Another product already uses this name.");
            if (product.Price == null) ModelState.AddModelError("Price", "Please enter the price.");
            if (!MoneyHelper.IsValidCurrency(product.Currency)) ModelState.AddModelError("Currency", "Please select USD or KHR.");
            if (product.Barcode != null && await _product.BarcodeExists(product.Barcode, product.ProductId))
                ModelState.AddModelError("Barcode", "Another product already uses this barcode.");
        }

        private async Task<bool> SaveImage(Product product, IFormFile? file, string? libraryImage)
        {
            if (file == null || file.Length == 0)
            {
                if (_image.Exists(libraryImage, ImageFolder.Products)) product.Image = Path.GetFileName(libraryImage);
                return true;
            }
            var (fileName, error) = await _image.UploadAsync(file, ImageFolder.Products);
            if (error != null)
            {
                ModelState.AddModelError("Image", error);
                return false;
            }
            product.Image = fileName;
            return true;
        }

        // For "You earn ... on each one" under the price
        private async Task SetCost(int productId)
        {
            var stock = productId > 0 ? await _inventory.GetInventoryByIdAsync(productId) : null;
            if (stock?.CostPrice is not > 0) return;
            try
            {
                var rate = await _currency.GetKhrPerUsdAsync(DateTime.Now);
                ViewBag.Rate = rate;
                ViewBag.CostUsd = MoneyHelper.Convert(stock.CostPrice.Value, stock.Currency, "USD", rate);
            }
            catch (InvalidOperationException) { } // no exchange rate yet
        }

        private async Task<IActionResult> FormView(string view, Product product)
        {
            ViewBag.Category = new SelectList(await _cateogy.GetAll(), "CategoryId", "CategoryName", product.CategoryId);
            ViewBag.Supplier = new SelectList(await _supplier.GetAll(), "SupplierId", "SupplierName", product.SupplierId);
            await SetCost(product.ProductId);
            return View(view, product);
        }
    }
}
