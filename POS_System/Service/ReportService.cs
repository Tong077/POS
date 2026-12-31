using System.Text;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public class ReportService : IReportRepository
    {
        private readonly EntityConntext _context;
        private readonly IInventoryRepository _inventory;
        private readonly ISettingRepository _setting;
        public ReportService(EntityConntext context, IInventoryRepository inventory, ISettingRepository setting)
        {
            _context = context;
            _inventory = inventory;
            _setting = setting;
        }

        private static decimal ToUsd(decimal amount, string? currency, decimal rate) =>
            currency == "KHR" ? (rate > 0 ? amount / rate : 0) : amount;

        public async Task<SalesReport> GetAsync(DateTime from, DateTime to)
        {
            from = from.Date;
            to = to.Date;
            var end = to.AddDays(1);
            var before = from.AddDays(-(end - from).Days);

            var sales = await _context.sales.AsNoTracking()
                .Where(s => s.Status == SaleStatus.Completed && s.SaleDate >= from && s.SaleDate < end)
                .Select(s => new
                {
                    s.SaleDate, s.Currency, s.ExchangeRate, s.PaymentMethod, s.UserId, s.DiscountPercent, s.SubTotal, TaxAmount = s.TaxAmount - s.RefundedTax,
                    Cashier = s.ApplicationUser != null ? s.ApplicationUser.DisplayUsername : null,
                    Net = (s.TotalAmount ?? 0) - s.TaxAmount - s.RefundedAmount + s.RefundedTax,
                    Paid = (s.TotalAmount ?? 0) - s.TaxAmount,
                    Lines = s.SaleDetails!.Select(d => new
                    {
                        d.ProductID,
                        Name = d.Product != null ? d.Product.ProductName : null,
                        Quantity = (d.Quantity ?? 0) - d.RefundedQuantity,
                        Total = d.Quantity > 0 ? (d.TotalAmount ?? 0) * (d.Quantity.Value - d.RefundedQuantity) / d.Quantity.Value : 0,
                        Cost = (d.CostPrice ?? 0) * ((d.Quantity ?? 0) - d.RefundedQuantity)
                    }).ToList()
                })
                .AsSplitQuery()
                .ToListAsync();

            var rows = sales.Select(s => new
            {
                Sale = s,
                Usd = ToUsd(s.Net, s.Currency, s.ExchangeRate),
                Profit = ToUsd(s.Net - s.Lines.Sum(l => l.Cost), s.Currency, s.ExchangeRate)
            }).ToList();

            var old = await _context.sales.AsNoTracking()
                .Where(s => s.Status == SaleStatus.Completed && s.SaleDate >= before && s.SaleDate < from)
                .Select(s => new { Net = (s.TotalAmount ?? 0) - s.TaxAmount - s.RefundedAmount + s.RefundedTax, s.Currency, s.ExchangeRate }).ToListAsync();
            var refunds = await _context.SaleRefunds.AsNoTracking()
                .Where(r => r.CreatedAt >= from && r.CreatedAt < end)
                .Select(r => new { Total = r.Amount, r.Currency, r.ExchangeRate }).ToListAsync();
            var expenses = await _context.Expenses.AsNoTracking().Where(e => e.Date >= from && e.Date < end).ToListAsync();
            var debtPaid = await _context.CustomerPayments.AsNoTracking().Where(p => p.CreatedAt >= from && p.CreatedAt < end)
                .Select(p => new { p.Amount, p.Currency, p.ExchangeRate }).ToListAsync();
            var debts = await _context.sales.AsNoTracking().Where(s => s.Debt > 0).Select(s => new { s.CustomerID, s.Debt, s.Currency, s.ExchangeRate }).ToListAsync();

            // One day = hours, up to 2 months = days, longer = months
            var days = (end - from).Days;
            Func<DateTime, string> name = days == 1 ? d => d.ToString("HH:00") : days <= 62 ? d => d.ToString("dd MMM") : d => d.ToString("MMM yyyy");
            var names = days == 1 ? Enumerable.Range(0, 24).Select(h => name(from.AddHours(h)))
                : Enumerable.Range(0, days).Select(d => name(from.AddDays(d))).Distinct();
            var byTime = rows.GroupBy(r => name(r.Sale.SaleDate)).ToDictionary(g => g.Key, g => g.ToList());
            var times = names.Select(n => byTime.TryGetValue(n, out var list)
                ? new ReportLine { Name = n, Count = list.Count, Sales = Math.Round(list.Sum(r => r.Usd), 2), Profit = Math.Round(list.Sum(r => r.Profit), 2) }
                : new ReportLine { Name = n }).ToList();
            if (days == 1 && rows.Count > 0) // no empty night hours
            {
                int first = Math.Min(rows.Min(r => r.Sale.SaleDate.Hour), 8), last = Math.Max(rows.Max(r => r.Sale.SaleDate.Hour), 18);
                times = times.Skip(first).Take(last - first + 1).ToList();
            }

            return new SalesReport
            {
                From = from, To = to,
                SaleCount = rows.Count,
                ItemCount = sales.Sum(s => s.Lines.Sum(l => l.Quantity)),
                Sales = rows.Sum(r => r.Usd),
                Profit = rows.Sum(r => r.Profit),
                Tax = sales.Sum(s => ToUsd(s.TaxAmount, s.Currency, s.ExchangeRate)),
                SalesBefore = old.Sum(s => ToUsd(s.Net, s.Currency, s.ExchangeRate)),
                RefundCount = refunds.Count,
                Refunds = refunds.Sum(s => ToUsd(s.Total, s.Currency, s.ExchangeRate)),
                Expenses = expenses.Sum(e => ToUsd(e.Amount, e.Currency, e.ExchangeRate)),
                ExpenseTypes = expenses.GroupBy(e => e.Type.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => new ReportLine { Name = g.Key, Count = g.Count(), Sales = g.Sum(e => ToUsd(e.Amount, e.Currency, e.ExchangeRate)) })
                    .OrderByDescending(l => l.Sales).ToList(),
                DebtPaid = debtPaid.Sum(p => ToUsd(p.Amount, p.Currency, p.ExchangeRate)),
                DebtNow = debts.Sum(d => ToUsd(d.Debt, d.Currency, d.ExchangeRate)),
                DebtCustomers = debts.Select(d => d.CustomerID).Distinct().Count(),
                Times = times,
                Payments = rows.GroupBy(r => r.Sale.PaymentMethod)
                    .Select(g => new ReportLine { Name = PaymentMethod.Name(g.Key), Count = g.Count(), Sales = g.Sum(r => r.Usd), Profit = g.Sum(r => r.Profit) })
                    .OrderByDescending(l => l.Sales).ToList(),
                Cashiers = rows.GroupBy(r => r.Sale.UserId)
                    .Select(g => new ReportLine { Name = g.First().Sale.Cashier ?? "Unknown", Count = g.Count(), Sales = g.Sum(r => r.Usd), Profit = g.Sum(r => r.Profit) })
                    .OrderByDescending(l => l.Sales).ToList(),
                Products = sales.SelectMany(s => s.Lines.Select(l => new
                    {
                        l.ProductID, l.Name, l.Quantity,
                        // Discount and points are shared by all items (old sales have no SubTotal)
                        Sales = ToUsd(l.Total * (s.SubTotal > 0 ? s.Paid / s.SubTotal : 1 - s.DiscountPercent / 100), s.Currency, s.ExchangeRate),
                        Cost = ToUsd(l.Cost, s.Currency, s.ExchangeRate)
                    }))
                    .Where(l => l.Quantity > 0)
                    .GroupBy(l => l.ProductID)
                    .Select(g => new ReportLine { Name = g.First().Name ?? "Unknown product", Count = g.Sum(l => l.Quantity), Sales = g.Sum(l => l.Sales), Profit = g.Sum(l => l.Sales - l.Cost) })
                    .OrderByDescending(l => l.Sales).ToList()
            };
        }

        public async Task<string> ToMessageAsync(SalesReport r)
        {
            static string Usd(decimal amount) => MoneyHelper.Format(amount, "USD");
            var text = new StringBuilder();
            text.AppendLine($"📊 {_setting.Get().ShopName}");
            text.AppendLine(r.From == r.To ? r.From.ToString("dddd, dd MMM yyyy") : $"{r.From:dd MMM yyyy} - {r.To:dd MMM yyyy}");
            text.AppendLine();
            if (r.SaleCount == 0) text.AppendLine("No sales.");
            else
            {
                text.AppendLine($"Sales: {Usd(r.Sales)} ({r.SaleCount})");
                text.AppendLine($"Profit: {Usd(r.Profit)}");
                if (r.SalesBefore > 0) text.AppendLine($"{(r.From == r.To ? "The day before" : "The same number of days before")}: {Usd(r.SalesBefore)} ({(r.Sales - r.SalesBefore) / r.SalesBefore * 100:+0;-0;0}%)");
                text.AppendLine();
                foreach (var p in r.Payments) text.AppendLine($"{p.Name}: {Usd(p.Sales)}");
                text.AppendLine();
                text.AppendLine("Best sellers");
                foreach (var p in r.Products.Take(5)) text.AppendLine($"• {p.Name} x{p.Count:0.##}, {Usd(p.Sales)}");
            }
            if (r.Expenses > 0)
            {
                text.AppendLine().AppendLine($"Expenses: {Usd(r.Expenses)}");
                text.AppendLine($"Profit after expenses: {Usd(r.Left)}");
            }
            if (r.DebtPaid > 0) text.AppendLine().AppendLine($"Old debts paid: {Usd(r.DebtPaid)}");
            if (r.DebtNow > 0) text.AppendLine().AppendLine($"{r.DebtCustomers} customer(s) owe you {Usd(r.DebtNow)}");
            if (r.RefundCount > 0) text.AppendLine().AppendLine($"Refunds: {r.RefundCount} ({Usd(r.Refunds)})");

            var low = await _inventory.GetReorderSuggestionsAsync();
            if (low.Count > 0)
            {
                text.AppendLine().AppendLine($"Order soon ({low.Count})");
                foreach (var p in low.Take(5)) text.AppendLine($"• {p.ProductName}: {p.StockQuantity:0.##} left");
            }
            return text.ToString().TrimEnd();
        }
    }
}
