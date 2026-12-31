using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class InventoryController : Controller
    {
        private readonly IInventoryRepository _inventory;
        private readonly IProductRepository product;
        private readonly ISettingRepository _setting;
        private readonly ICurrencyRepository _currency;
        public InventoryController(IInventoryRepository inventory, IProductRepository product, ISettingRepository setting, ICurrencyRepository currency)
        {
            _setting = setting;
            _currency = currency;
            _inventory = inventory;
            this.product = product;
        }

        // show = "low" or "empty", from the buttons above the list
        public async Task<IActionResult> Index(string? show)
        {
            var all = (await _inventory.GetAll()).ToList();
            var lowLevel = _setting.Get().LowStockLevel;
            ViewBag.Show = show;
            ViewBag.LowLevel = lowLevel;
            ViewBag.Total = all.Count;
            ViewBag.LowCount = all.Count(i => i.StockQuantity > 0 && i.StockQuantity <= lowLevel);
            ViewBag.EmptyCount = all.Count(i => i.StockQuantity <= 0);
            try
            {
                var rate = await _currency.GetKhrPerUsdAsync(DateTime.Now);
                ViewBag.StockValue = all.Sum(i => MoneyHelper.Convert(i.TotalCost ?? 0, i.Currency, "USD", rate));
            }
            catch (InvalidOperationException) { } // no exchange rate yet

            var stock = show switch
            {
                "low" => all.Where(i => i.StockQuantity > 0 && i.StockQuantity <= lowLevel),
                "empty" => all.Where(i => i.StockQuantity <= 0),
                _ => all
            };
            return View("Index", this.ToPage(stock, i => i.Product?.ProductName));
        }

        private async Task FillLists()
        {
            ViewBag.Products = new SelectList(await product.GetAll(), "ProductId", "ProductName");
            ViewBag.Currencies = new SelectList(new[] { "USD", "KHR" });
        }

        // Add bought items to the stock
        [HttpGet]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Create(int? productId, decimal? quantity)
        {
            await FillLists();
            return View("Create", new List<Inventory> { new Inventory { ProductId = productId, StockQuantity = Math.Max(0, quantity ?? 0), Currency = "USD" } });
        }

        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Store(List<Inventory> inventories)
        {
            await FillLists();
            if (inventories.Count == 0) return RedirectToAction("Create");
            if (!ModelState.IsValid) return View("Create", inventories);

            var items = new List<(int ProductId, decimal Quantity, decimal CostPrice, string Currency, DateTime TransactionDate)>();
            foreach (var inventory in inventories)
            {
                if (inventory.ProductId == null || !MoneyHelper.IsValidCurrency(inventory.Currency))
                {
                    this.ToastError("Please select a product and currency on every row.");
                    return View("Create", inventories);
                }
                items.Add((inventory.ProductId.Value, inventory.StockQuantity, inventory.CostPrice ?? 0, inventory.Currency!, DateTime.Now));
            }

            var (success, error) = await _inventory.IncreaseStock(items);
            if (success)
            {
                var added = new List<string>();
                foreach (var item in items)
                {
                    var product = await this.BeforeAsync<Product>(p => p.ProductId == item.ProductId);
                    added.Add($"{product?.ProductName} +{item.Quantity:0.##} (cost {MoneyHelper.Format(item.CostPrice, item.Currency)})");
                }
                this.Log($"Stock added: {string.Join(", ", added)}.");
                this.ToastSuccess("Stock was added.");
                return RedirectToAction("Index");
            }
            this.ToastError(error!);
            return View("Create", inventories);
        }

        // Correct the stock after counting
        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int id)
        {
            var inventory = await _inventory.GetInventoryByIdAsync(id);
            if (inventory == null) return NotFound();
            await FillLists();
            return View("Edit", inventory);
        }

        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(Inventory inventory, string? note)
        {
            if (inventory.ProductId == null) return NotFound();
            if (!ModelState.IsValid || note?.Length > 200)
            {
                this.ToastError("Please check the numbers and try again.");
                return RedirectToAction("Edit", new { id = inventory.ProductId });
            }

            var old = await this.BeforeAsync<Inventory>(i => i.ProductId == inventory.ProductId);
            var (success, error) = await _inventory.UpdateInventoryAsync(inventory.ProductId.Value, inventory.StockQuantity,
                inventory.CostPrice ?? 0, inventory.Currency ?? "", inventory.RowVersion, note);
            if (success)
            {
                var product = await this.BeforeAsync<Product>(p => p.ProductId == inventory.ProductId);
                this.Log($"Stock of {product?.ProductName} corrected." + ActivityHelper.Changes(("Quantity", old?.StockQuantity, inventory.StockQuantity),
                    ("Cost", MoneyHelper.Format(old?.CostPrice, old?.Currency), MoneyHelper.Format(inventory.CostPrice, inventory.Currency)))
                    + (string.IsNullOrWhiteSpace(note) ? "" : $" Note: {note.Trim()}"), important: old?.StockQuantity > inventory.StockQuantity);
                this.ToastSuccess("Stock was updated.");
                return RedirectToAction("Index");
            }
            this.ToastError(error!);
            return RedirectToAction("Edit", new { id = inventory.ProductId });
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var inventory = await _inventory.GetInventoryByIdAsync(id);
            if (inventory == null) return NotFound();
            ViewBag.ProductName = inventory.Product?.ProductName ?? "Unknown Product";
            return View("Details", inventory);
        }

        // Every stock change: who, when, why
        [HttpGet]
        public async Task<IActionResult> History(int? productId, string? type)
        {
            ViewBag.Type = type;
            ViewBag.ProductId = productId;
            return View("History", await _inventory.GetMovementsAsync(productId, type, Request.GetSearch(), Request.GetPage(), Request.GetPageSize()));
        }

        // Smart reorder
        [HttpGet]
        public async Task<IActionResult> Reorder()
        {
            var products = await _inventory.GetReorderSuggestionsAsync();
            return View("Reorder", this.ToPage(products, p => $"{p.ProductName} {p.SupplierName}"));
        }

        [HttpGet]
        public async Task<IActionResult> GetInventoryDetails(int productId)
        {
            var inventory = await _inventory.GetInventoryByIdAsync(productId);
            if (inventory == null) return Json(new { exists = false });
            return Json(new
            {
                exists = true,
                stockQuantity = inventory.StockQuantity,
                costPrice = inventory.CostPrice,
                currency = inventory.Currency
            });
        }

        // For the bell icon
        [HttpGet]
        public async Task<IActionResult> GetLowStockNotifications()
        {
            var items = await _inventory.GetReorderSuggestionsAsync();
            return Json(items.Select(i => new
            {
                i.ProductName,
                i.StockQuantity,
                i.DaysLeft,
                imageUrl = string.IsNullOrEmpty(i.Image) ? null : Url.Content("~/images/" + i.Image)
            }));
        }
    }
}
