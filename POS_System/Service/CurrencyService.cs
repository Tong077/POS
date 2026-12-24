using Dapper;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;

namespace POS_System.Service
{
    public class CurrencyService : ICurrencyRepository
    {
        private readonly EntityConntext _context;
        private readonly DapperConnection _connect;
        public CurrencyService(EntityConntext context, DapperConnection connect)
        {
            _context = context;
            _connect = connect;
        }
        public async Task<bool> AddCurrencyAsync(Currency currency)
        {
            _context.currencies.Add(currency);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteCurrencyAsync(Currency currency)
        {
            _context.currencies.Remove(currency);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<IEnumerable<Currency>> GetAllCurrenciesAsync()
        {
            var sql = "SELECT * FROM currencies";
            var currencies = _connect.Connection.QueryAsync<Currency>(sql);
            return await currencies;
        }

        public async Task<Currency> GetById(int CurrencyId)
        {
            var currency = await _context.currencies.FirstOrDefaultAsync(c => c.CurrencyId == CurrencyId);
            return currency!;
        }

        public async Task<decimal> GetExchangeRateAsync(string fromCurrency, string toCurrency, DateTime date)
        {
            if (string.IsNullOrWhiteSpace(fromCurrency) || string.IsNullOrWhiteSpace(toCurrency))
                throw new ArgumentException("Currency codes cannot be null or empty.");
            if (date == DateTime.MinValue)
                throw new ArgumentException("Date cannot be DateTime.MinValue.");

            fromCurrency = fromCurrency.ToUpper();
            toCurrency = toCurrency.ToUpper();

            if (fromCurrency == toCurrency)
                return 1m;

            var khrPerUsd = await GetKhrPerUsdAsync(date);
            return toCurrency == "KHR" ? khrPerUsd : 1m / khrPerUsd;
        }

        // The rate is typed as "riel for 1 USD" (e.g. 4100). This returns that number for the given date.
        public async Task<decimal> GetKhrPerUsdAsync(DateTime date)
        {
            // EffectiveDate is stored as local time
            var localDate = date.Kind == DateTimeKind.Utc ? date.ToLocalTime() : date;

            var rate = await _context.currencies
                .Where(c => ((c.FromCurrency == "USD" && c.ToCurrency == "KHR") || (c.FromCurrency == "KHR" && c.ToCurrency == "USD"))
                            && c.EffectiveDate <= localDate && c.ExchangeRate > 0)
                .OrderByDescending(c => c.EffectiveDate)
                .ThenByDescending(c => c.IsBaseRate)
                .ThenByDescending(c => c.CurrencyId)
                .Select(c => c.ExchangeRate)
                .FirstOrDefaultAsync();

            if (rate is null or <= 0)
                throw new InvalidOperationException("Please add the USD/KHR exchange rate first.");

            return rate.Value >= 1 ? rate.Value : 1m / rate.Value;
        }

        public async Task<Currency> GetLatestExchangeRateAsync(string fromCurrency, string toCurrency)
        {
            return await _context.currencies
                .Where(c => c.FromCurrency == fromCurrency && c.ToCurrency == toCurrency)
                .OrderByDescending(c => c.EffectiveDate)
                .FirstOrDefaultAsync();
        }

        public async Task<bool> UpdateCurrencyAsync(Currency currency)
        {
            _context.currencies.Update(currency);
            return await _context.SaveChangesAsync() > 0;
        }
    }
}
