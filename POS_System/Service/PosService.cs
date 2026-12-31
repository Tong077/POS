using X.PagedList;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    public class PosService : IPosRepository
    {
        private readonly EntityConntext _context;
        private readonly IInventoryRepository _inventory;
        private readonly ICurrencyRepository _currency;
        private readonly ICashShiftRepository _shift;
        private readonly ICurrentUserRepository _me;
        private readonly ILogger<PosService> _logger;
        private readonly PosSettings _settings;
        private readonly ITelegramRepository _telegram;

        public PosService(EntityConntext context, IInventoryRepository inventory, ICurrencyRepository currency, ICashShiftRepository shift,
            ICurrentUserRepository me, ILogger<PosService> logger, ISettingRepository settings, ITelegramRepository telegram)
        {
            _context = context;
            _inventory = inventory;
            _currency = currency;
            _shift = shift;
            _me = me;
            _logger = logger;
            _settings = settings.Get();
            _telegram = telegram;
        }

        private string? CurrentUserId => _me.Id;

        public async Task<(bool Success, string? ErrorMessage, int SaleId)> CreateSaleAsync(SaleDTO dto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var (sale, products) = await BuildSaleAsync(dto);
                sale.CashShiftId = (await _shift.GetOpenShiftAsync(sale.UserId!))?.CashShiftId;
                _context.sales.Add(sale);
                await _context.SaveChangesAsync();

                var lowStock = new List<string>();
                foreach (var item in sale.SaleDetails!)
                {
                    var id = item.ProductID!.Value;
                    var name = products[id].ProductName;
                    if (!await _inventory.DecreaseStock(id, item.Quantity!.Value, $"Sale #{sale.SaleID}"))
                        throw new InvalidOperationException($"Not enough stock for {name}. Only {await _inventory.GetStockQuantity(id):0.##} left.");

                    // Tell the owner once, when the stock goes under the limit
                    var left = await _inventory.GetStockQuantity(id);
                    if (left <= _settings.LowStockLevel && left + item.Quantity > _settings.LowStockLevel) lowStock.Add($"• {name}: {left:0.##} left");
                }

                if (sale.PointsUsed > 0 || sale.PointsEarned > 0)
                {
                    // Check and change in one SQL command, so the same points cannot be used 2 times
                    int used = sale.PointsUsed, change = sale.PointsEarned - used;
                    var changed = await _context.customers
                        .Where(c => c.CustomerId == sale.CustomerID && (used == 0 || c.Points >= used))
                        .ExecuteUpdateAsync(c => c.SetProperty(x => x.Points, x => x.Points + change));
                    if (changed == 0) throw new InvalidOperationException("The customer does not have enough points.");
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                if (lowStock.Count > 0) _telegram.Send(_settings, $"⚠️ {_settings.ShopName}: low stock\n{string.Join("\n", lowStock)}");
                return (true, null, sale.SaleID);
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync();
                return (false, ex.Message, 0);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Failed to create sale");
                return (false, "The sale was not saved. Please try again.", 0);
            }
        }

        // Used before the KHQR code is shown, so the customer does not pay for a sale that cannot be saved
        public async Task<(bool Success, string? ErrorMessage, decimal Total)> CheckSaleAsync(SaleDTO dto)
        {
            try
            {
                var (sale, products) = await BuildSaleAsync(dto);
                foreach (var item in sale.SaleDetails!)
                {
                    var product = products[item.ProductID!.Value];
                    var stock = product.Inventory?.StockQuantity ?? 0;
                    if (stock < item.Quantity) return (false, $"Not enough stock for {product.ProductName}. Only {stock:0.##} left.", 0);
                }
                return (true, null, sale.TotalAmount ?? 0);
            }
            catch (InvalidOperationException ex)
            {
                return (false, ex.Message, 0);
            }
        }

        // Checks the cart and calculates all money on the server. Nothing is saved here.
        private async Task<(Sale Sale, Dictionary<int, Product> Products)> BuildSaleAsync(SaleDTO dto)
        {
            static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

            var userId = CurrentUserId;
            Check(userId != null, "Please log in again.");
            Check(MoneyHelper.IsValidCurrency(dto.Currency), "Please select USD or KHR.");
            Check(PaymentMethod.All.Contains(dto.PaymentMethod), "Please select a payment method.");
            Check(dto.DiscountPercent is >= 0 and <= 100, "Discount must be between 0 and 100%.");
            Check(dto.PaidUSD >= 0 && dto.PaidKHR >= 0, "Paid amount cannot be negative.");
            Check(dto.UsePoints >= 0, "Points cannot be negative.");
            Check(dto.SaleDetails.Count > 0, "The cart is empty.");
            Check(dto.SaleDetails.All(d => d.Quantity is > 0 and <= 100000), "Quantity is not valid.");

            var currency = dto.Currency!;
            var rate = await _currency.GetKhrPerUsdAsync(DateTime.Now);

            Customer? customer = null;
            if (dto.CustomerID is > 0)
            {
                customer = await _context.customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == dto.CustomerID);
                Check(customer != null, "Customer not found.");
            }

            // Same order every time, so two sales at the same moment do not block each other
            var items = dto.SaleDetails.GroupBy(d => d.ProductID)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .OrderBy(x => x.ProductId).ToList();
            var ids = items.Select(i => i.ProductId).ToList();
            var products = await _context.products.AsNoTracking().Include(p => p.Inventory)
                .Where(p => ids.Contains(p.ProductId) && p.IsActive)
                .ToDictionaryAsync(p => p.ProductId);

            var details = new List<SaleDetail>();
            foreach (var item in items)
            {
                if (!products.TryGetValue(item.ProductId, out var product) || product.Price == null)
                    throw new InvalidOperationException("A product in the cart is no longer for sale.");

                var price = MoneyHelper.Convert(product.Price.Value, product.Currency, currency, rate);
                var cost = MoneyHelper.Convert(product.Inventory?.CostPrice ?? 0, product.Inventory?.Currency ?? currency, currency, rate);
                details.Add(new SaleDetail
                {
                    ProductID = product.ProductId,
                    Quantity = item.Quantity,
                    Price = Math.Round(price, 4),
                    CostPrice = Math.Round(cost, 4),
                    TotalAmount = MoneyHelper.Round(price * item.Quantity, currency)
                });
            }

            var subTotal = details.Sum(d => d.TotalAmount ?? 0);
            var discount = MoneyHelper.Round(subTotal * dto.DiscountPercent / 100, currency);

            decimal pointsDiscount = 0;
            if (dto.UsePoints > 0)
            {
                Check(_settings.PointsOn, "Customer points are turned off.");
                Check(customer != null, "Please select a customer to use points.");
                Check(customer!.Points >= dto.UsePoints, "The customer does not have enough points.");
                pointsDiscount = MoneyHelper.Round(MoneyHelper.Convert(dto.UsePoints * _settings.PointValueUsd, "USD", currency, rate), currency);
                Check(pointsDiscount <= subTotal - discount, "The points are worth more than this sale.");
            }

            var net = subTotal - discount - pointsDiscount;
            var tax = MoneyHelper.Round(net * _settings.TaxPercent / 100, currency);
            var total = net + tax;

            // If a price changed after the screen was opened, the cashier must see the new price first
            if (Math.Abs(total - dto.ExpectedTotal) > (currency == "KHR" ? 2m : 0.02m))
                throw new InvalidOperationException($"Prices were updated. The new total is {MoneyHelper.Format(total, currency)}. Please refresh the page.");

            decimal paidUsd = dto.PaidUSD, paidKhr = dto.PaidKHR, change = 0, debt = 0;
            if (dto.PaymentMethod == "Cash")
            {
                var paid = MoneyHelper.Convert(paidUsd, "USD", currency, rate) + MoneyHelper.Convert(paidKhr, "KHR", currency, rate);
                change = MoneyHelper.Round(paid - total, currency);
                Check(change >= 0, $"Not enough money. Still need {MoneyHelper.Format(-change, currency)}.");
            }
            else if (dto.PaymentMethod == PaymentMethod.Debt)
            {
                // Pay later. They can pay a part now, in cash
                Check(customer != null, "Please select the customer who will pay later.");
                debt = MoneyHelper.Round(total - MoneyHelper.Convert(paidUsd, "USD", currency, rate) - MoneyHelper.Convert(paidKhr, "KHR", currency, rate), currency);
                Check(debt > 0, "The customer paid everything. Please choose Cash.");
            }
            else
            {
                paidUsd = currency == "USD" ? total : 0;
                paidKhr = currency == "KHR" ? total : 0;
            }

            var earned = customer == null || !_settings.PointsOn ? 0
                : (int)Math.Min(1_000_000, Math.Floor(MoneyHelper.Convert(net, currency, "USD", rate) * _settings.PointsPerUsd));

            return (new Sale
            {
                SaleDate = DateTime.Now,
                CustomerID = customer?.CustomerId, // no customer = walk-in
                UserId = userId,
                Currency = currency,
                SubTotal = subTotal,
                DiscountPercent = dto.DiscountPercent,
                DiscountAmount = discount,
                PointsUsed = dto.UsePoints,
                PointsDiscount = pointsDiscount,
                PointsEarned = earned,
                TaxAmount = tax,
                TotalAmount = total,
                ExchangeRate = rate,
                PaymentMethod = dto.PaymentMethod!,
                PaidUSD = paidUsd,
                PaidKHR = paidKhr,
                ChangeAmount = change,
                Debt = debt,
                SaleDetails = details
            }, products);
        }

        // Refund some items, or all of them. The customer gets back what they really paid: the discount, points and tax are shared by all items
        public async Task<(string? Error, SaleRefund? Refund)> RefundAsync(RefundDTO dto)
        {
            var reason = dto.Reason?.Trim();
            if (string.IsNullOrEmpty(reason)) return ("Please write the refund reason.", null);
            if (reason.Length > 200) return ("The reason is too long.", null);
            var chosen = dto.Items.Where(i => i.Quantity != 0).ToList();
            if (chosen.Count == 0) return ("Please choose the items to refund.", null);

            var userId = CurrentUserId;
            var shiftId = userId == null ? null : (await _shift.GetOpenShiftAsync(userId))?.CashShiftId;

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // This also holds the sale, so two refunds at the same moment wait for each other
                var found = await _context.sales
                    .Where(s => s.SaleID == dto.Id && s.Status == SaleStatus.Completed)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.RefundedAt, DateTime.Now)
                        .SetProperty(x => x.RefundedByUserId, userId)
                        .SetProperty(x => x.RefundReason, reason)
                        .SetProperty(x => x.RefundShiftId, shiftId));
                if (found == 0) return ("This sale was not found or is already refunded.", null);

                var sale = await _context.sales.Include(s => s.SaleDetails!).ThenInclude(d => d.Product).FirstAsync(s => s.SaleID == dto.Id);
                var details = sale.SaleDetails!;
                if (details.Sum(d => d.RefundedQuantity) != dto.Known) return ("This sale was changed. Please open the refund again.", null);

                decimal value = 0; // of the chosen items, before discount and tax
                var names = new List<string>();
                foreach (var item in chosen.OrderBy(i => details.FirstOrDefault(d => d.SaleDetailID == i.Id)?.ProductID))
                {
                    var line = details.FirstOrDefault(d => d.SaleDetailID == item.Id);
                    var sold = line?.Quantity ?? 0;
                    if (line == null || item.Quantity < 0 || item.Quantity > sold - line.RefundedQuantity) return ("The refund quantity is not valid.", null);
                    value += (line.TotalAmount ?? 0) * item.Quantity / sold;
                    line.RefundedQuantity += item.Quantity;
                    names.Add($"{line.Product?.ProductName} x{item.Quantity:0.##}");
                    if (line.ProductID != null) await _inventory.RestoreStock(line.ProductID.Value, item.Quantity, $"Refund sale #{dto.Id}");
                }

                var all = details.All(d => d.RefundedQuantity >= (d.Quantity ?? 0));
                var full = details.Sum(d => d.TotalAmount ?? 0);
                var share = full > 0 ? value / full : 0;
                var total = sale.TotalAmount ?? 0;
                var before = await _context.SaleRefunds.Where(r => r.SaleId == dto.Id).SumAsync(r => r.Points);
                // The last refund takes exactly what is left, so nothing is lost by rounding
                decimal Part(decimal whole, decimal done) => all ? whole - done : Math.Min(MoneyHelper.Round(whole * share, sale.Currency), whole - done);

                var amount = Part(total, sale.RefundedAmount);
                var fromDebt = Math.Min(sale.Debt, amount);
                var points = sale.CustomerID == null ? 0 : sale.PointsUsed - sale.PointsEarned;
                points = all ? points - before : (int)Math.Round(points * share);

                var refund = new SaleRefund
                {
                    SaleId = sale.SaleID, UserId = userId, CashShiftId = shiftId, Currency = sale.Currency ?? "USD", ExchangeRate = sale.ExchangeRate,
                    Amount = amount, DebtAmount = fromDebt, Points = points, Reason = reason,
                    CashAmount = sale.PaymentMethod is "Cash" or PaymentMethod.Debt ? amount - fromDebt : 0,
                    Items = string.Join(", ", names) is var text && text.Length > 500 ? text[..500] : text
                };
                _context.SaleRefunds.Add(refund);
                sale.RefundedTax += Part(sale.TaxAmount, sale.RefundedTax);
                sale.RefundedAmount += amount;
                sale.Debt -= fromDebt;
                if (all) sale.Status = SaleStatus.Refunded;

                if (points != 0)
                    await _context.customers.Where(c => c.CustomerId == sale.CustomerID)
                        .ExecuteUpdateAsync(c => c.SetProperty(x => x.Points, x => x.Points + points));

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                _telegram.Send(_settings, $"↩️ {_settings.ShopName}: refund of sale #{sale.SaleID}, {MoneyHelper.Format(amount, sale.Currency)}{(all ? " (all items)" : "")}\n{refund.Items}\nReason: {reason}");
                return (null, refund);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Failed to refund sale {SaleId}", dto.Id);
                return ("The refund was not saved. Please try again.", null);
            }
        }

        public async Task<Sale?> GetSaleWithDetailsAsync(int id)
        {
            return await _context.sales.AsNoTracking()
               .Include(s => s.SaleDetails!)
                   .ThenInclude(sd => sd.Product)
               .Include(s => s.Customer)
               .Include(s => s.ApplicationUser)
               .FirstOrDefaultAsync(s => s.SaleID == id);
        }

        // search: sale number, customer, cashier, product or payment
        public async Task<IPagedList<Sale>> GetSalesPageAsync(string? show, string search, int page, int pageSize)
        {
            var isNumber = int.TryParse(search.TrimStart('#'), out var saleId);
            var today = DateTime.Today;
            return await _context.sales.AsNoTracking()
                .Where(s => show != "today" || s.SaleDate >= today)
                .Where(s => show != "refunded" || s.RefundedAt != null)
                .Where(s => show != "debt" || s.Debt > 0)
                .Include(s => s.Customer)
                .Include(s => s.ApplicationUser)
                .Include(s => s.SaleDetails!)
                    .ThenInclude(d => d.Product)
                .Where(s => search == "" || (isNumber && s.SaleID == saleId)
                    || s.Customer!.CustomerName!.Contains(search)
                    || s.ApplicationUser!.DisplayUsername!.Contains(search)
                    || s.PaymentMethod!.Contains(search) || s.Status!.Contains(search)
                    || s.SaleDetails!.Any(d => d.Product!.ProductName!.Contains(search)))
                .OrderByDescending(s => s.SaleID)
                .ToPageAsync(page, pageSize);
        }

        private static decimal ToUsd(decimal amount, string? currency, decimal rate) =>
            currency == "KHR" ? (rate > 0 ? amount / rate : 0) : amount;

        public async Task<(int Count, decimal RevenueInUsd)> GetTodayAsync()
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var sales = await _context.sales
                .Where(s => s.Status == SaleStatus.Completed && s.SaleDate >= today && s.SaleDate < tomorrow)
                .Select(s => new { Net = (s.TotalAmount ?? 0) - s.TaxAmount - s.RefundedAmount + s.RefundedTax, s.Currency, s.ExchangeRate })
                .ToListAsync();
            return (sales.Count, sales.Sum(s => ToUsd(s.Net, s.Currency, s.ExchangeRate)));
        }

        // Sales = money received without tax. Profit = sales - cost of the items. Refunded items are not counted.
        public async Task<DashboardDTO> GetDashboardAsync(int month, int year)
        {
            var start = new DateTime(year, month, 1);
            var end = start.AddMonths(1);

            var sales = await _context.sales
                .Where(s => s.Status == SaleStatus.Completed && s.SaleDate >= start && s.SaleDate < end)
                .Select(s => new
                {
                    s.SaleDate, s.Currency, s.ExchangeRate, s.DiscountPercent, s.SubTotal,
                    Net = (s.TotalAmount ?? 0) - s.TaxAmount - s.RefundedAmount + s.RefundedTax,
                    Paid = (s.TotalAmount ?? 0) - s.TaxAmount,
                    Lines = s.SaleDetails!.Select(d => new
                    {
                        d.ProductID,
                        Name = d.Product != null ? d.Product.ProductName : "Unknown product",
                        Quantity = (d.Quantity ?? 0) - d.RefundedQuantity,
                        Total = d.Quantity > 0 ? (d.TotalAmount ?? 0) * (d.Quantity.Value - d.RefundedQuantity) / d.Quantity.Value : 0,
                        Cost = (d.CostPrice ?? 0) * ((d.Quantity ?? 0) - d.RefundedQuantity)
                    }).ToList()
                })
                .AsSplitQuery()
                .ToListAsync();

            var result = new DashboardDTO
            {
                SaleCount = sales.Count,
                ProductsSold = sales.Sum(s => s.Lines.Sum(l => l.Quantity)),
                DailySales = Enumerable.Repeat(0m, DateTime.DaysInMonth(year, month)).ToList(),
                HourlySales = Enumerable.Repeat(0, 24).ToList()
            };

            foreach (var s in sales)
            {
                var profit = s.Net - s.Lines.Sum(l => l.Cost);
                if (s.Currency == "KHR") { result.RevenueKHR += s.Net; result.ProfitKHR += profit; }
                else { result.RevenueUSD += s.Net; result.ProfitUSD += profit; }

                var netUsd = ToUsd(s.Net, s.Currency, s.ExchangeRate);
                result.TotalRevenueInUsd += netUsd;
                result.TotalProfitInUsd += ToUsd(profit, s.Currency, s.ExchangeRate);
                result.DailySales[s.SaleDate.Day - 1] += netUsd;
                result.HourlySales[s.SaleDate.Hour]++;
            }
            result.DailySales = result.DailySales.Select(x => Math.Round(x, 2)).ToList();

            result.TopProducts = sales
                .SelectMany(s => s.Lines.Select(l => new
                {
                    l.ProductID, l.Name, l.Quantity,
                    // Discount and points are shared by all items (old sales have no SubTotal)
                    Revenue = ToUsd(l.Total * (s.SubTotal > 0 ? s.Paid / s.SubTotal : 1 - s.DiscountPercent / 100), s.Currency, s.ExchangeRate),
                    Cost = ToUsd(l.Cost, s.Currency, s.ExchangeRate)
                }))
                .GroupBy(l => new { l.ProductID, l.Name })
                .Select(g => new ProductPerformance
                {
                    ProductName = g.Key.Name ?? "Unknown product",
                    Quantity = g.Sum(x => x.Quantity),
                    RevenueInUsd = Math.Round(g.Sum(x => x.Revenue), 2),
                    ProfitInUsd = Math.Round(g.Sum(x => x.Revenue - x.Cost), 2)
                })
                .OrderByDescending(p => p.Quantity)
                .Take(8)
                .ToList();

            var soldIds = sales.SelectMany(s => s.Lines).Select(l => l.ProductID).Distinct().ToList();
            result.SlowProducts = await _context.products
                .Where(p => p.IsActive && p.Inventory != null && p.Inventory.StockQuantity > 0 && !soldIds.Contains(p.ProductId))
                .OrderByDescending(p => p.Inventory!.TotalCost)
                .Take(8)
                .Select(p => p.ProductName ?? "")
                .ToListAsync();

            return result;
        }
    }
}
