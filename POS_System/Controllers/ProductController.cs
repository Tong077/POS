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
            var page = this.ToPage(products, p => $"{p.ProductName} {p.Barcode} {p.Description} {p.Category?.CategoryName} {p.Supplier?.SupplierName}");
            ViewBag.MoreImages = await _product.GetMoreImagesAsync(page.Select(p => p.ProductId));
            return View("Index", page);
        }

        [HttpGet]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Create()
        {
            return await FormView("Create", new Product { Currency = "USD" });
        }

        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Store(Product product, List<IFormFile> files, List<string> pictures, bool picturesReady)
        {
            var newProduct = new Product();
            CopyForm(product, newProduct);
            await SavePictures(newProduct, files, pictures, picturesReady);
            await ValidateProduct(newProduct);
            if (!ModelState.IsValid) return await FormView("Create", newProduct);

            if (await _product.Create(newProduct))
            {
                this.Log($"Product {newProduct.ProductName} added. Price: {MoneyHelper.Format(newProduct.Price, newProduct.Currency)}.");
                this.ToastSuccess($"{newProduct.ProductName} was added. Now add its stock and cost.");
                return RedirectToAction("Create", "Inventory", new { productId = newProduct.ProductId });
            }
            this.ToastError("The product was not saved.");
            return await FormView("Create", newProduct);
        }

        // The small "New product" window on the Sell page and in the stock form
        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> QuickAdd([FromBody] Models.DTO.QuickProduct form)
        {
            if (form == null || !ModelState.IsValid) return Json(new { success = false, message = "Please check the numbers and try again." });
            var product = new Product
            {
                ProductName = form.Name?.Trim(),
                Barcode = string.IsNullOrWhiteSpace(form.Barcode) ? null : form.Barcode.Trim(),
                Price = form.Price,
                Currency = form.Currency,
                CategoryId = form.CategoryId
            };
            if (product.Barcode?.Length > 64) ModelState.AddModelError("Barcode", "The barcode is too long.");
            if (form.Price < 0 || form.Cost < 0 || form.Quantity < 0) ModelState.AddModelError("Price", "The numbers cannot be less than 0.");
            await ValidateProduct(product);
            var error = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault();
            if (error != null) return Json(new { success = false, message = error });
            if (!await _product.Create(product)) return Json(new { success = false, message = "The product was not saved." });

            string? warning = null;
            var stock = form.Quantity ?? 0;
            if (stock > 0)
            {
                var (saved, problem) = await _inventory.IncreaseStock(new() { (product.ProductId, stock, form.Cost ?? 0, product.Currency!, DateTime.Now) });
                if (!saved) { stock = 0; warning = "The product was added, but not its stock. " + problem; }
            }
            this.Log($"Product {product.ProductName} added. Price: {MoneyHelper.Format(product.Price, product.Currency)}." + (stock > 0 ? $" Stock: {stock:0.##}." : ""));
            return Json(new { success = true, warning, id = product.ProductId, name = product.ProductName, barcode = product.Barcode, price = product.Price, currency = product.Currency, category = product.CategoryId, stock, image = (string?)null });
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
        public async Task<IActionResult> Update(int productId, Product product, List<IFormFile> files, List<string> pictures, bool picturesReady)
        {
            var existpro = await _product.GetById(productId);
            if (existpro == null) return NotFound();

            var old = await this.BeforeAsync<Product>(p => p.ProductId == productId);
            var oldPictures = Pictures(existpro);
            CopyForm(product, existpro);
            // A picture that is taken away from the product stays on the Pictures page
            await SavePictures(existpro, files, pictures, picturesReady);
            await ValidateProduct(existpro);
            if (!ModelState.IsValid) return await FormView("Edit", existpro);

            await _product.update(existpro);
            var oldCategory = await this.BeforeAsync<Category>(c => c.CategoryId == old!.CategoryId);
            var newCategory = await this.BeforeAsync<Category>(c => c.CategoryId == existpro.CategoryId);
            var oldSupplier = await this.BeforeAsync<Supplier>(s => s.SupplierId == old!.SupplierId);
            var newSupplier = await this.BeforeAsync<Supplier>(s => s.SupplierId == existpro.SupplierId);
            this.Log($"Product {old!.ProductName} changed." + ActivityHelper.Changes(("Name", old.ProductName, existpro.ProductName),
                ("Price", MoneyHelper.Format(old.Price, old.Currency), MoneyHelper.Format(existpro.Price, existpro.Currency)),
                ("Barcode", old.Barcode, existpro.Barcode), ("Category", oldCategory?.CategoryName, newCategory?.CategoryName),
                ("Supplier", oldSupplier?.SupplierName, newSupplier?.SupplierName), ("Description", old.Description, existpro.Description),
                ("On the Sell screen", old.IsActive, existpro.IsActive))
                + (oldPictures.SequenceEqual(Pictures(existpro)) ? "" : " Pictures changed."));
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
                foreach (var picture in Pictures(product)) await _image.DeleteAsync(picture, ImageFolder.Products);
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

        // The main picture first, then the others
        private static List<string> Pictures(Product product) =>
            new[] { product.Image }.Concat(product.Images?.Select(i => i.FileName) ?? Enumerable.Empty<string>())
                .Where(name => !string.IsNullOrEmpty(name)).Select(name => name!).ToList();

        // pictures = all pictures in the right order: a file name that is already uploaded, or "new:0" for files[0].
        // New files are saved also when another field is wrong, so nobody has to choose them again.
        private async Task SavePictures(Product product, List<IFormFile> files, List<string> pictures, bool picturesReady)
        {
            // Without the script there is no list: keep the old pictures and add the new files
            if (!picturesReady) pictures = Pictures(product).Concat(files.Select((_, i) => $"new:{i}")).ToList();
            if (pictures.Count > ProductImage.MaxPictures)
                ModelState.AddModelError("Image", $"One product can have {ProductImage.MaxPictures} pictures. The others were not saved.");

            var names = new List<string>();
            foreach (var picture in pictures.Take(ProductImage.MaxPictures))
            {
                if (picture.StartsWith("new:"))
                {
                    if (!int.TryParse(picture[4..], out var index) || index < 0 || index >= files.Count) continue;
                    var (fileName, error) = await _image.UploadAsync(files[index], ImageFolder.Products);
                    if (error == null) names.Add(fileName!);
                    else ModelState.AddModelError("Image", $"{files[index].FileName}: {error}");
                }
                else if (_image.Exists(picture, ImageFolder.Products)) names.Add(Path.GetFileName(picture));
            }
            names = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            product.Image = names.FirstOrDefault();
            product.Images ??= new List<ProductImage>();
            product.Images.Clear();
            product.Images.AddRange(names.Skip(1).Select((name, i) => new ProductImage { FileName = name, SortOrder = i + 1 }));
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
            ViewBag.Pictures = Pictures(product).Select(name => new { file = name, url = _image.GetUrl(name, ImageFolder.Products) }).ToList();
            await SetCost(product.ProductId);
            return View(view, product);
        }
    }
}
