using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public class SmartService : ISmartRepository
    {
        private const int HistoryDays = 28; // 4 full weeks, so every weekday counts the same

        private readonly EntityConntext _context;
        private readonly IInventoryRepository _inventory;
        private readonly ICurrencyRepository _currency;
        public SmartService(EntityConntext context, IInventoryRepository inventory, ICurrencyRepository currency)
        {
            _context = context;
            _inventory = inventory;
            _currency = currency;
        }

        private IQueryable<Sale> Completed => _context.sales.AsNoTracking().Where(s => s.Status == SaleStatus.Completed);

        // Money without tax, in USD
        private async Task<List<(DateTime Date, decimal Usd)>> GetSalesAsync(DateTime from)
        {
            var rows = await Completed.Where(s => s.SaleDate >= from)
                .Select(s => new { s.SaleDate, Net = (s.TotalAmount ?? 0) - s.TaxAmount - s.RefundedAmount + s.RefundedTax, s.Currency, s.ExchangeRate })
                .ToListAsync();
            return rows.Select(s => (s.SaleDate, s.Currency == "KHR" ? (s.ExchangeRate > 0 ? s.Net / s.ExchangeRate : 0) : s.Net)).ToList();
        }

        public async Task<List<SmartTip>> GetTipsAsync()
        {
            var tips = new List<SmartTip>();
            var now = DateTime.Now;
            var sales = await GetSalesAsync(now.AddDays(-30));

            // 1. Products that will finish soon
            foreach (var p in (await _inventory.GetReorderSuggestionsAsync()).Where(p => p.SoldPerDay > 0 && p.DaysLeft <= 14).Take(2))
            {
                var empty = p.StockQuantity <= 0;
                var when = p.DaysLeft < 1 ? "today" : p.DaysLeft == 1 ? "in about 1 day" : $"in about {p.DaysLeft:0} days";
                tips.Add(new SmartTip
                {
                    Level = empty ? "bad" : "warn",
                    Icon = "icon-basket",
                    Text = empty ? $"{p.ProductName} sells well but is out of stock. Order about {p.SuggestedQuantity:0}."
                                 : $"{p.ProductName} may run out {when}. Order about {p.SuggestedQuantity:0}.",
                    LinkText = "See reorder list",
                    Url = "~/Inventory/Reorder"
                });
            }

            decimal? rate = null;
            try { rate = await _currency.GetKhrPerUsdAsync(now); } catch (InvalidOperationException) { }
            if (rate != null)
            {
                await AddProductTipsAsync(tips, rate.Value, now);

                // 4. Old exchange rate
                var rateDate = await _context.currencies.Where(c => c.EffectiveDate <= now).MaxAsync(c => (DateTime?)c.EffectiveDate);
                var rateAge = rateDate == null ? 0 : (int)(now - rateDate.Value).TotalDays;
                if (rateAge >= 7)
                    tips.Add(new SmartTip { Level = "warn", Icon = "icon-refresh", Text = $"The exchange rate ($1 = {rate:N0} ៛) is {rateAge} days old. Is it still correct?", LinkText = "Check the rate", Url = "~/Currency/Index" });
            }

            // 5. This week against last week
            var thisWeek = sales.Where(s => s.Date >= now.AddDays(-7)).Sum(s => s.Usd);
            var lastWeek = sales.Where(s => s.Date >= now.AddDays(-14) && s.Date < now.AddDays(-7)).Sum(s => s.Usd);
            if (lastWeek > 0)
            {
                var percent = Math.Round((thisWeek - lastWeek) / lastWeek * 100);
                if (percent >= 10) tips.Add(new SmartTip { Level = "good", Icon = "icon-graph", Text = $"Great work! Sales in the last 7 days are {percent:N0}% higher than the 7 days before." });
                else if (percent <= -10) tips.Add(new SmartTip { Level = "warn", Icon = "icon-graph", Text = $"Sales in the last 7 days are {-percent:N0}% lower than the 7 days before. Maybe try a small discount." });
            }

            // 6. Good customers who stopped coming
            var away = await Completed.Where(s => s.CustomerID != null)
                .GroupBy(s => new { s.CustomerID, s.Customer!.CustomerName })
                .Select(g => new { g.Key.CustomerName, Count = g.Count(), Last = g.Max(x => x.SaleDate) })
                .Where(c => c.Count >= 3 && c.Last < now.AddDays(-30))
                .OrderByDescending(c => c.Count)
                .FirstOrDefaultAsync();
            if (away != null)
                tips.Add(new SmartTip { Icon = "icon-people", Text = $"{away.CustomerName} bought {away.Count} times but has not come for {(int)(now - away.Last).TotalDays} days. Send a friendly message.", LinkText = "Open customers", Url = "~/Customer/Index" });

            // Customers who have not paid for more than a week
            var late = await Completed.Where(s => s.Debt > 0 && s.SaleDate < now.AddDays(-7)).Select(s => s.CustomerID).Distinct().CountAsync();
            if (late > 0)
                tips.Add(new SmartTip { Level = "warn", Icon = "icon-wallet", Text = $"{late} customer(s) have not paid for more than 7 days.", LinkText = "See who", Url = "~/Customer/Index?show=debt" });

            // 7. Busy hour
            if (sales.Count >= 20)
            {
                var hour = sales.GroupBy(s => s.Date.Hour).OrderByDescending(g => g.Count()).First();
                tips.Add(new SmartTip { Icon = "icon-clock", Text = $"The busiest time is {hour.Key}:00 - {(hour.Key + 1) % 24}:00. Have enough staff and small change ready." });
            }

            string[] order = { "bad", "warn", "good", "info" };
            return tips.OrderBy(t => Array.IndexOf(order, t.Level)).Take(6).ToList();
        }

        private async Task AddProductTipsAsync(List<SmartTip> tips, decimal rate, DateTime now)
        {
            var from = now.AddDays(-30);
            var products = await _context.products.AsNoTracking()
                .Where(p => p.IsActive && p.Price != null && p.Inventory != null && p.Inventory.StockQuantity > 0)
                .Select(p => new
                {
                    p.ProductId, p.ProductName, p.Price, p.Currency,
                    Cost = p.Inventory!.CostPrice, CostCurrency = p.Inventory.Currency, p.Inventory.TotalCost,
                    Sold = _context.saleDetails.Any(d => d.ProductID == p.ProductId && d.Sale!.Status == SaleStatus.Completed && d.Sale.SaleDate >= from),
                    HadStock = _context.StockMovements.Any(m => m.ProductId == p.ProductId && m.CreatedAt < from)
                })
                .ToListAsync();

            // 2. Sold for less than the cost, or almost
            var margins = products.Where(p => p.Cost > 0).Select(p => new
            {
                p.ProductId, p.ProductName,
                Price = MoneyHelper.Convert(p.Price!.Value, p.Currency, "USD", rate),
                Cost = MoneyHelper.Convert(p.Cost ?? 0, p.CostCurrency, "USD", rate)
            }).ToList();
            var losing = margins.Where(p => p.Price < p.Cost).OrderBy(p => p.Price - p.Cost).ToList();
            if (losing.Count > 0)
            {
                var p = losing[0];
                var more = losing.Count > 1 ? $" {losing.Count - 1} more product(s) have the same problem." : "";
                tips.Add(new SmartTip { Level = "bad", Icon = "icon-tag", Text = $"You lose money on {p.ProductName}: it sells for {MoneyHelper.Format(p.Price, "USD")} but costs {MoneyHelper.Format(p.Cost, "USD")}.{more}", LinkText = "Change the price", Url = $"~/Product/Edit?productId={p.ProductId}" });
            }
            else
            {
                var low = margins.Where(p => p.Price > 0 && (p.Price - p.Cost) / p.Price < 0.05m).OrderBy(p => (p.Price - p.Cost) / p.Price).FirstOrDefault();
                if (low != null)
                    tips.Add(new SmartTip { Level = "warn", Icon = "icon-tag", Text = $"{low.ProductName} earns only {MoneyHelper.Format(low.Price - low.Cost, "USD")} each. Maybe the price is too low.", LinkText = "Change the price", Url = $"~/Product/Edit?productId={low.ProductId}" });
            }

            // 3. Money sleeping in stock
            var slow = products.Where(p => !p.Sold && p.HadStock).ToList();
            if (slow.Count > 0)
            {
                var money = slow.Sum(p => MoneyHelper.Convert(p.TotalCost ?? 0, p.CostCurrency, "USD", rate));
                var names = string.Join(", ", slow.OrderByDescending(p => MoneyHelper.Convert(p.TotalCost ?? 0, p.CostCurrency, "USD", rate)).Take(2).Select(p => p.ProductName));
                tips.Add(new SmartTip { Level = "warn", Icon = "icon-hourglass", Text = $"{slow.Count} product(s) did not sell in 30 days, for example {names}. {MoneyHelper.Format(money, "USD")} is waiting in them. Try a discount.", LinkText = "Open inventory", Url = "~/Inventory/Index" });
            }
        }

        // Each future day = the average of the same weekday before
        public async Task<SalesForecast?> GetForecastAsync()
        {
            var today = DateTime.Today;
            var first = await Completed.MinAsync(s => (DateTime?)s.SaleDate);
            if (first == null) return null;

            var days = Math.Min(HistoryDays, (int)(today - first.Value.Date).TotalDays);
            if (days < 7) return null;

            var from = today.AddDays(-days);
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var sales = await GetSalesAsync(from < monthStart ? from : monthStart);
            var history = sales.Where(s => s.Date >= from && s.Date < today).ToList();

            var byWeekday = Enumerable.Range(1, days).Select(i => today.AddDays(-i)).GroupBy(d => d.DayOfWeek)
                .ToDictionary(g => g.Key, g => history.Where(s => s.Date.DayOfWeek == g.Key).Sum(s => s.Usd) / g.Count());
            decimal Guess(DateTime day) => byWeekday[day.DayOfWeek];

            var soldToday = sales.Where(s => s.Date >= today).Sum(s => s.Usd);
            var month = sales.Where(s => s.Date >= monthStart && s.Date < today).Sum(s => s.Usd) + Math.Max(soldToday, Guess(today));
            for (var d = today.AddDays(1); d.Month == today.Month; d = d.AddDays(1)) month += Guess(d);

            return new SalesForecast
            {
                Tomorrow = Math.Round(Guess(today.AddDays(1)), 2),
                Next7Days = Math.Round(Enumerable.Range(1, 7).Sum(i => Guess(today.AddDays(i))), 2),
                ThisMonth = Math.Round(month, 2)
            };
        }

        // Sales of the last 7 days for the dashboard chart. Days without sales are 0
        public async Task<List<DaySales>> GetWeekAsync()
        {
            var first = DateTime.Today.AddDays(-6);
            var sales = await GetSalesAsync(first);
            return Enumerable.Range(0, 7).Select(i => first.AddDays(i))
                .Select(day => new DaySales { Date = day, Total = Math.Round(sales.Where(s => s.Date.Date == day).Sum(s => s.Usd), 2) })
                .ToList();
        }

        // Two products in the same sale, 2 times or more in 90 days
        public async Task<List<ProductPair>> GetPairsAsync()
        {
            var from = DateTime.Now.AddDays(-90);
            var lines = _context.saleDetails.AsNoTracking()
                .Where(d => d.ProductID != null && d.SaleID != null && d.Sale!.Status == SaleStatus.Completed && d.Sale.SaleDate >= from);
            return await lines.Join(lines, a => a.SaleID, b => b.SaleID, (a, b) => new { A = a.ProductID!.Value, B = b.ProductID!.Value })
                .Where(x => x.A != x.B)
                .GroupBy(x => new { x.A, x.B })
                .Where(g => g.Count() >= 2)
                .OrderByDescending(g => g.Count())
                .Take(500)
                .Select(g => new ProductPair { ProductId = g.Key.A, OtherProductId = g.Key.B, Times = g.Count() })
                .ToListAsync();
        }

        public async Task<List<SetupStep>> GetSetupStepsAsync(bool isAdmin)
        {
            var steps = new List<SetupStep>
            {
                new() { Text = "Set the exchange rate", Url = "~/Currency/Index", Done = await _context.currencies.AnyAsync(c => c.ExchangeRate > 0) },
                new() { Text = "Add a category", Url = "~/Category/Index", Done = await _context.categories.AnyAsync() },
                new() { Text = "Add your first product", Url = "~/Product/Create", Done = await _context.products.AnyAsync() },
                new() { Text = "Add stock and cost", Url = "~/Inventory/Create", Done = await _context.inventories.AnyAsync(i => i.StockQuantity > 0) || await _context.sales.AnyAsync() },
                new() { Text = "Make your first sale", Url = "~/Pos/pos", Done = await _context.sales.AnyAsync() }
            };
            if (isAdmin) steps.Insert(0, new SetupStep { Text = "Write your shop name and logo", Url = "~/Setting/Index", Done = await _context.Settings.AnyAsync() });
            return steps;
        }
    }
}
