using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;

namespace POS_System.Service
{
    public class ExportService : IExportRepository
    {
        private readonly EntityConntext _context;
        public ExportService(EntityConntext context)
        {
            _context = context;
        }

        // A new list: add one line here, then <partial name="_Export" model='"mylist"' /> in the view
        public async Task<byte[]?> CreateAsync(string list) => list switch
        {
            "products" => await Products(),
            "customers" => await Customers(),
            "suppliers" => await Suppliers(),
            "inventory" => await Inventory(),
            "sales" => await Sales(),
            "expenses" => await Expenses(),
            _ => null
        };

        private async Task<byte[]> Products() => ExcelHelper.Create(
            await _context.products.AsNoTracking().Include(p => p.Category).Include(p => p.Supplier).Include(p => p.Inventory).OrderBy(p => p.ProductName).ToListAsync(),
            ("Product", p => p.ProductName), ("Barcode", p => p.Barcode), ("Category", p => p.Category?.CategoryName), ("Supplier", p => p.Supplier?.SupplierName),
            ("Price", p => p.Price), ("Currency", p => p.Currency), ("In stock", p => p.Inventory?.StockQuantity ?? 0), ("Shown on POS", p => p.IsActive ? "Yes" : "No"));

        private async Task<byte[]> Customers() => ExcelHelper.Create(
            await _context.customers.AsNoTracking().OrderBy(c => c.CustomerName).ToListAsync(),
            ("Customer", c => c.CustomerName), ("Phone", c => c.Phone), ("Email", c => c.Email), ("Address", c => c.Address), ("Points", c => c.Points));

        private async Task<byte[]> Suppliers() => ExcelHelper.Create(
            await _context.suppliers.AsNoTracking().OrderBy(s => s.SupplierName).ToListAsync(),
            ("Supplier", s => s.SupplierName), ("Phone", s => s.Phone), ("Email", s => s.Email), ("Address", s => s.Address));

        private async Task<byte[]> Inventory() => ExcelHelper.Create(
            await _context.inventories.AsNoTracking().Include(i => i.Product).OrderBy(i => i.Product!.ProductName).ToListAsync(),
            ("Product", i => i.Product?.ProductName), ("In stock", i => i.StockQuantity), ("Cost each", i => i.CostPrice), ("Total cost", i => i.TotalCost),
            ("Currency", i => i.Currency), ("Last change", i => i.LastUpdated));

        private async Task<byte[]> Expenses() => ExcelHelper.Create(
            await _context.Expenses.AsNoTracking().OrderByDescending(e => e.Date).ToListAsync(),
            ("Date", e => e.Date), ("Paid for", e => e.Type), ("Amount", e => e.Amount), ("Currency", e => e.Currency), ("Note", e => e.Note),
            ("From the cash drawer", e => e.CashShiftId != null ? "Yes" : "No"), ("Written by", e => e.CashierName));

        private async Task<byte[]> Sales() => ExcelHelper.Create(
            await _context.sales.AsNoTracking().Include(s => s.Customer).Include(s => s.ApplicationUser)
                .Include(s => s.SaleDetails!).ThenInclude(d => d.Product).AsSplitQuery().OrderByDescending(s => s.SaleID).ToListAsync(),
            ("Receipt", s => s.SaleID), ("Date", s => s.SaleDate), ("Customer", s => s.Customer?.CustomerName ?? "Walk-in"), ("Cashier", s => s.ApplicationUser?.DisplayUsername),
            ("Items", s => string.Join(", ", s.SaleDetails!.Select(d => $"{d.Product?.ProductName} x{d.Quantity:0.##}"))), ("Payment", s => POS_System.Models.PaymentMethod.Name(s.PaymentMethod)),
            ("Total", s => s.TotalAmount), ("Refunded", s => s.RefundedAmount), ("Still to pay", s => s.Debt), ("Currency", s => s.Currency), ("Status", s => s.Status));
    }
}
