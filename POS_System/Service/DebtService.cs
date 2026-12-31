using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;

namespace POS_System.Service
{
    // Customers who buy now and pay later
    public class DebtService : IDebtRepository
    {
        private readonly EntityConntext _context;
        private readonly ICurrencyRepository _currency;
        private readonly ICashShiftRepository _shift;
        private readonly ICurrentUserRepository _me;
        private readonly ILogger<DebtService> _logger;
        public DebtService(EntityConntext context, ICurrencyRepository currency, ICashShiftRepository shift, ICurrentUserRepository me, ILogger<DebtService> logger)
        {
            _context = context;
            _currency = currency;
            _shift = shift;
            _me = me;
            _logger = logger;
        }

        private IQueryable<Sale> Open => _context.sales.Where(s => s.Debt > 0 && s.CustomerID != null);

        public async Task<Dictionary<int, decimal>> GetAllInUsdAsync()
        {
            var rows = await Open.GroupBy(s => new { Id = s.CustomerID!.Value, s.Currency })
                .Select(g => new { g.Key.Id, g.Key.Currency, Debt = g.Sum(s => s.Debt) }).ToListAsync();
            if (rows.Count == 0) return new();
            var rate = await _currency.GetKhrPerUsdAsync(DateTime.Now);
            return rows.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => MoneyHelper.Round(g.Sum(r => MoneyHelper.Convert(r.Debt, r.Currency, "USD", rate)), "USD"));
        }

        public async Task<CustomerDebt?> GetAsync(int customerId)
        {
            var customer = await _context.customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId);
            if (customer == null) return null;
            var sales = await Open.AsNoTracking().Include(s => s.SaleDetails!).ThenInclude(d => d.Product)
                .Where(s => s.CustomerID == customerId).OrderBy(s => s.SaleID).ToListAsync();
            var rate = await _currency.GetKhrPerUsdAsync(DateTime.Now);
            return new CustomerDebt
            {
                Customer = customer, Sales = sales, Rate = rate,
                InUsd = sales.Sum(s => Need(s, "USD", rate)),
                InKhr = sales.Sum(s => Need(s, "KHR", rate)),
                Payments = await _context.CustomerPayments.AsNoTracking().Where(p => p.CustomerId == customerId).OrderByDescending(p => p.CustomerPaymentId).Take(20).ToListAsync()
            };
        }

        // Money needed to pay one sale completely
        private static decimal Need(Sale sale, string currency, decimal rate) =>
            MoneyHelper.Round(MoneyHelper.Convert(sale.Debt, sale.Currency, currency, rate), currency);

        // The oldest sale is paid first
        public async Task<string?> PayAsync(int customerId, decimal amount, string? currency, string? method, string? note, decimal known)
        {
            if (!MoneyHelper.IsValidCurrency(currency)) return "Please select USD or KHR.";
            if (method is not ("Cash" or "KHQR" or "Card")) return "Please select a payment method.";
            if (note?.Length > 200) return "The note is too long.";
            amount = MoneyHelper.Round(amount, currency);
            if (amount <= 0) return "Please enter the amount.";

            var me = await _me.GetAsync();
            if (me == null) return "Please log in again.";
            var shift = await _shift.GetOpenShiftAsync(me.Id);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Hold these sales, so a payment and a refund at the same moment wait for each other
                await Open.Where(s => s.CustomerID == customerId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Debt, x => x.Debt));
                var sales = await Open.Where(s => s.CustomerID == customerId).OrderBy(s => s.SaleID).ToListAsync();
                if (sales.Count == 0) return "This customer has no debt.";
                if (sales.Sum(s => s.Debt) != known) return "The debt was changed. Please check the amount again.";

                var rate = await _currency.GetKhrPerUsdAsync(DateTime.Now);
                var all = sales.Sum(s => Need(s, currency!, rate));
                if (amount > all) return $"This is more than the debt. The customer owes {MoneyHelper.Format(all, currency)}.";

                var left = amount;
                foreach (var sale in sales)
                {
                    if (left <= 0) break;
                    var need = Need(sale, currency!, rate);
                    if (left >= need) { sale.Debt = 0; left -= need; }
                    else
                    {
                        sale.Debt = Math.Max(0, sale.Debt - MoneyHelper.Round(MoneyHelper.Convert(left, currency, sale.Currency, rate), sale.Currency));
                        left = 0;
                    }
                }
                _context.CustomerPayments.Add(new CustomerPayment
                {
                    CustomerId = customerId, Amount = amount, Currency = currency!, ExchangeRate = rate, PaymentMethod = method, Note = note?.Trim(),
                    UserId = me.Id, CashierName = me.DisplayUsername ?? me.Email, CashShiftId = shift?.CashShiftId
                });
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return null;
            }
            catch (InvalidOperationException ex) { return ex.Message; } // no exchange rate
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save a debt payment");
                return "The payment was not saved. Please try again.";
            }
        }
    }
}
