using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Models.DTO;
using POS_System.Service;

namespace POS_System.Controllers
{
    // The rate is always typed as "riel for 1 USD", e.g. 4100
    [Authorize(Policy = "View")]
    public class CurrencyController : Controller
    {
        private readonly ICurrencyRepository _currency;
        private readonly EntityConntext _context;

        public CurrencyController(ICurrencyRepository currency, EntityConntext context)
        {
            _currency = currency;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var currencies = (await _currency.GetAllCurrenciesAsync())
                .Where(c => c.IsBaseRate)
                .OrderByDescending(c => c.EffectiveDate)
                .ToList();
            ViewBag.Current = currencies.FirstOrDefault(c => c.EffectiveDate <= DateTime.Now);
            return View("Index", this.ToPage(currencies, c => $"{c.ExchangeRate:0} {c.ExchangeRate:N0} {c.EffectiveDate:dd MMM yyyy}"));
        }

        [HttpGet]
        [Authorize(Policy = "Create")]
        public IActionResult Create()
        {
            return View("Create", new CurrencyDTO { FromCurrency = "USD", ToCurrency = "KHR", EffectiveDate = DateTime.Now });
        }

        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Store(CurrencyDTO currencyDTO)
        {
            CheckRate(currencyDTO.ExchangeRate);
            if (!ModelState.IsValid) return View("Create", currencyDTO);

            var now = DateTime.Now;
            _context.currencies.Add(NewRow("USD", "KHR", currencyDTO.ExchangeRate, currencyDTO.EffectiveDate, true, now));
            _context.currencies.Add(NewRow("KHR", "USD", Math.Round(1m / currencyDTO.ExchangeRate, 6), currencyDTO.EffectiveDate, false, now));
            await _context.SaveChangesAsync();

            this.Log($"New exchange rate: $1 = {currencyDTO.ExchangeRate:N0} riel, from {currencyDTO.EffectiveDate:dd MMM yyyy HH:mm}.");
            if (currencyDTO.EffectiveDate > now.AddMinutes(1))
                this.ToastSuccess($"Saved. The new rate starts on {currencyDTO.EffectiveDate:dd MMM yyyy HH:mm}.");
            else
                this.ToastSuccess($"Saved. Now $1 = {currencyDTO.ExchangeRate:N0} riel.");
            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int CurrencyId)
        {
            var currency = await _currency.GetById(CurrencyId);
            if (currency == null) return NotFound();
            return View("Edit", currency);
        }

        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(int CurrencyId, decimal exchangeRate, DateTime effectiveDate)
        {
            var currency = await _currency.GetById(CurrencyId);
            if (currency == null) return NotFound();

            CheckRate(exchangeRate);
            if (!ModelState.IsValid) return View("Edit", currency);
            var old = await this.BeforeAsync<Currency>(c => c.CurrencyId == CurrencyId);

            // The opposite row (KHR -> USD) must always match
            var opposite = await _context.currencies.FirstOrDefaultAsync(c => !c.IsBaseRate && c.CurrencyId != CurrencyId
                && c.EffectiveDate == currency.EffectiveDate);
            if (opposite != null)
            {
                opposite.FromCurrency = "KHR";
                opposite.ToCurrency = "USD";
                opposite.ExchangeRate = Math.Round(1m / exchangeRate, 6);
                opposite.EffectiveDate = effectiveDate;
                opposite.UpdatedAt = DateTime.Now;
            }
            currency.FromCurrency = "USD";
            currency.ToCurrency = "KHR";
            currency.ExchangeRate = exchangeRate;
            currency.EffectiveDate = effectiveDate;
            currency.IsBaseRate = true;
            currency.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            this.Log("Exchange rate changed." + ActivityHelper.Changes(("$1", old?.ExchangeRate, exchangeRate), ("Starts", old?.EffectiveDate.ToString("dd MMM yyyy HH:mm"), effectiveDate.ToString("dd MMM yyyy HH:mm"))));
            this.ToastSuccess($"The rate was updated: $1 = {exchangeRate:N0} riel.");
            return RedirectToAction("Index");
        }

        private void CheckRate(decimal rate)
        {
            if (rate < 1000 || rate > 20000)
                ModelState.AddModelError("ExchangeRate", "Please type how many riel for 1 USD, for example 4100.");
        }

        private static Currency NewRow(string from, string to, decimal rate, DateTime effectiveDate, bool isBase, DateTime now) => new()
        {
            FromCurrency = from,
            ToCurrency = to,
            ExchangeRate = rate,
            EffectiveDate = effectiveDate,
            IsBaseRate = isBase,
            CreatedAt = now,
            UpdatedAt = now
        };
    }
}
