using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public class SearchService : ISearchRepository
    {
        private const int Max = 5; // lines in every group
        private readonly EntityConntext _context;
        private readonly ICurrentUserRepository _me;

        public SearchService(EntityConntext context, ICurrentUserRepository me)
        {
            _context = context;
            _me = me;
        }

        // Name, other words people type, icon, address, who can open it. A new page: add one line here
        private static readonly (string Name, string Words, string Icon, string Url, string Permission)[] Pages =
        {
            ("New sale", "pos sell cashier point of sale", "icon-basket-loaded", "~/Pos/pos", "Create"),
            ("Add product", "new item create", "icon-plus", "~/Product/Create", "Create"),
            ("Add stock", "new buy import inventory", "icon-plus", "~/Inventory/Create", "Create"),
            ("Add customer", "new create", "icon-plus", "~/Customer/Create", "Create"),
            ("Add expense", "new pay rent electricity staff cost money out", "icon-plus", "~/Expense/Create", "Create"),
            ("Expenses", "pay rent electricity staff cost money out", "icon-calculator", "~/Expense/Index", "Create"),
            ("Customers who owe money", "debt pay later credit", "icon-people", "~/Customer/Index?show=debt", "View"),
            ("Sales report", "money profit cashier day month telegram", "icon-chart", "~/Report/Index", "Admin"),
            ("Dashboard", "home chart profit", "icon-speedometer", "~/Home/Index", "View"),
            ("Sales", "history refund receipt", "icon-docs", "~/Pos/Index", "View"),
            ("Products", "item price barcode", "icon-tag", "~/Product/Index", "View"),
            ("Customers", "points phone", "icon-people", "~/Customer/Index", "View"),
            ("Categories", "group type", "icon-list", "~/Category/Index", "View"),
            ("Suppliers", "vendor", "icon-briefcase", "~/Supllier/Index", "View"),
            ("Inventory", "stock count", "icon-layers", "~/Inventory/Index", "View"),
            ("Smart Reorder", "low stock buy", "icon-magic-wand", "~/Inventory/Reorder", "View"),
            ("Stock History", "movement", "icon-hourglass", "~/Inventory/History", "View"),
            ("Exchange Rate", "riel dollar currency khr usd", "icon-refresh", "~/Currency/Index", "View"),
            ("Cashier Shift", "open close cash drawer count", "icon-clock", "~/Shift/Index", "Create"),
            ("Shop Settings", "logo tax khqr telegram points", "icon-settings", "~/Setting/Index", "Admin"),
            ("Pictures", "image photo upload", "icon-picture", "~/Image/Index", "Admin"),
            ("Activity log", "history who did audit login", "icon-clock", "~/Activity/Index", "Admin"),
            ("Users", "staff account password", "icon-user", "~/Account/Index", "Admin"),
            ("Roles", "staff", "icon-badge", "~/Roles/Index", "Admin"),
            ("User Permissions", "access allow staff", "icon-key", "~/ApplyPermission/Index", "Admin")
        };

        public async Task<List<SearchResult>> SearchAsync(string text)
        {
            text = text.Trim();
            var results = new List<SearchResult>();
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var page in Pages)
            {
                // "co" finds "cost", not "barcode"
                if (words.Any(w => !$" {page.Name} {page.Words}".Contains(" " + w, StringComparison.OrdinalIgnoreCase))) continue;
                if (page.Permission == "Admin" ? !_me.IsAdmin : !await _me.CanAsync(page.Permission)) continue;
                results.Add(new SearchResult { Group = "Go to", Text = page.Name, Icon = page.Icon, Url = page.Url });
                if (results.Count == (text == "" ? 8 : Max)) break;
            }
            if (text == "" || !await _me.CanAsync("View")) return results;

            var products = await _context.products.AsNoTracking()
                .Where(p => p.ProductName!.Contains(text) || p.Barcode!.Contains(text))
                .OrderBy(p => p.ProductName).Take(Max)
                .Select(p => new { p.ProductName, p.Price, p.Currency, Stock = p.Inventory == null ? 0 : p.Inventory.StockQuantity })
                .ToListAsync();
            results.AddRange(products.Select(p => new SearchResult
            {
                Group = "Products", Text = p.ProductName ?? "", Icon = "icon-tag",
                Note = $"{MoneyHelper.Format(p.Price, p.Currency)}, {p.Stock:0.##} in stock",
                Url = "~/Product/Index?q=" + Uri.EscapeDataString(p.ProductName ?? "")
            }));

            var customers = await _context.customers.AsNoTracking()
                .Where(c => c.CustomerName!.Contains(text) || c.Phone!.Contains(text))
                .OrderBy(c => c.CustomerName).Take(Max).ToListAsync();
            results.AddRange(customers.Select(c => new SearchResult
            {
                Group = "Customers", Text = c.CustomerName ?? "", Icon = "icon-people", Note = c.Phone,
                Url = "~/Customer/Index?q=" + Uri.EscapeDataString(c.CustomerName ?? "")
            }));

            var suppliers = await _context.suppliers.AsNoTracking()
                .Where(s => s.SupplierName.Contains(text) || s.Phone!.Contains(text))
                .OrderBy(s => s.SupplierName).Take(Max).ToListAsync();
            results.AddRange(suppliers.Select(s => new SearchResult
            {
                Group = "Suppliers", Text = s.SupplierName, Icon = "icon-briefcase", Note = s.Phone,
                Url = "~/Supllier/Index?q=" + Uri.EscapeDataString(s.SupplierName)
            }));

            // A sale is found by its number: 12 or #12
            if (int.TryParse(text.TrimStart('#'), out var saleId))
            {
                var sale = await _context.sales.AsNoTracking().FirstOrDefaultAsync(s => s.SaleID == saleId);
                if (sale != null) results.Add(new SearchResult
                {
                    Group = "Sales", Text = $"Receipt #{sale.SaleID}", Icon = "icon-docs",
                    Note = $"{MoneyHelper.Format(sale.TotalAmount, sale.Currency)}, {sale.SaleDate:dd MMM yyyy HH:mm}",
                    Url = $"~/Pos/Receipt/{sale.SaleID}"
                });
            }
            return results;
        }
    }
}
