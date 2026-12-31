using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    // Money the shop pays. Admin sees everything, a cashier sees only what they wrote
    [Authorize(Policy = "Create")]
    public class ExpenseController : Controller
    {
        private readonly EntityConntext _context;
        private readonly ICurrentUserRepository _me;
        private readonly ICashShiftRepository _shift;
        private readonly ICurrencyRepository _currency;
        public ExpenseController(EntityConntext context, ICurrentUserRepository me, ICashShiftRepository shift, ICurrencyRepository currency)
        {
            _context = context;
            _me = me;
            _shift = shift;
            _currency = currency;
        }

        private IQueryable<Expense> Mine => _context.Expenses.Where(e => _me.IsAdmin || e.UserId == _me.Id);

        // show = "last" (last month) or "all". Empty = this month
        public async Task<IActionResult> Index(string? show)
        {
            var month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            if (show == "last") month = month.AddMonths(-1);
            var end = month.AddMonths(1);
            var list = Mine.AsNoTracking().Where(e => show == "all" || (e.Date >= month && e.Date < end));

            var search = Request.GetSearch();
            if (search != "") list = list.Where(e => e.Type.Contains(search) || e.Note!.Contains(search) || e.CashierName!.Contains(search));

            ViewBag.Show = show;
            ViewBag.Month = month;
            ViewBag.Total = (await list.Select(e => new { e.Amount, e.Currency, e.ExchangeRate }).ToListAsync())
                .Sum(e => e.Currency == "KHR" ? (e.ExchangeRate > 0 ? e.Amount / e.ExchangeRate : 0) : e.Amount);
            return View("Index", await list.OrderByDescending(e => e.Date).ThenByDescending(e => e.ExpenseId).ToPageAsync(Request.GetPage(), Request.GetPageSize()));
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var shift = await PrepareAsync();
            return View("Create", new Expense { CashShiftId = shift?.CashShiftId });
        }

        [HttpPost]
        public Task<IActionResult> Store(Expense expense, bool fromDrawer) => SaveAsync(expense, null, fromDrawer, "Create");

        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int id)
        {
            var expense = await Mine.AsNoTracking().FirstOrDefaultAsync(e => e.ExpenseId == id);
            if (expense == null) return NotFound();
            await PrepareAsync();
            return View("Edit", expense);
        }

        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(Expense expense, bool fromDrawer)
        {
            var old = await Mine.FirstOrDefaultAsync(e => e.ExpenseId == expense.ExpenseId);
            return old == null ? NotFound() : await SaveAsync(expense, old, fromDrawer, "Edit");
        }

        [HttpGet]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Delete(int id)
        {
            var expense = await Mine.AsNoTracking().FirstOrDefaultAsync(e => e.ExpenseId == id);
            return expense == null ? NotFound() : View("Delete", expense);
        }

        [HttpPost]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Destroy(int expenseId)
        {
            var expense = await Mine.FirstOrDefaultAsync(e => e.ExpenseId == expenseId);
            if (expense == null) return NotFound();
            _context.Expenses.Remove(expense);
            await _context.SaveChangesAsync();
            this.Log($"Expense deleted: {expense.Type}, {MoneyHelper.Format(expense.Amount, expense.Currency)}, {expense.Date:dd MMM yyyy}.");
            this.ToastSuccess("The expense was deleted.");
            return RedirectToAction("Index");
        }

        private async Task<IActionResult> SaveAsync(Expense form, Expense? old, bool fromDrawer, string view)
        {
            var shift = await PrepareAsync();
            if (!MoneyHelper.IsValidCurrency(form.Currency)) ModelState.AddModelError("Currency", "Please select USD or KHR.");
            if (form.Date.Date > DateTime.Today) ModelState.AddModelError("Date", "The date cannot be in the future.");
            // Money from a drawer that is already counted stays there
            var shiftId = !fromDrawer ? null : old?.CashShiftId ?? shift?.CashShiftId;
            if (fromDrawer && shiftId == null) ModelState.AddModelError("Amount", "Open your shift first, or untick the cash drawer.");

            decimal rate = 0;
            try { rate = await _currency.GetKhrPerUsdAsync(form.Date); }
            catch (InvalidOperationException)
            {
                // An old date, before the first exchange rate: use the rate of today
                try { rate = await _currency.GetKhrPerUsdAsync(DateTime.Now); }
                catch (InvalidOperationException ex) { ModelState.AddModelError("Amount", ex.Message); }
            }
            form.CashShiftId = shiftId;
            if (!ModelState.IsValid) return View(view, form);

            var item = old ?? new Expense { UserId = _me.Id, CashierName = await _me.GetAsync() is { } me ? me.DisplayUsername ?? me.Email : null };
            var changes = old == null ? "" : ActivityHelper.Changes(("Paid for", old.Type, form.Type.Trim()), ("Amount", MoneyHelper.Format(old.Amount, old.Currency), MoneyHelper.Format(form.Amount, form.Currency)),
                ("Date", old.Date.ToString("dd MMM yyyy"), form.Date.ToString("dd MMM yyyy")), ("From the cash drawer", old.CashShiftId != null, fromDrawer), ("Note", old.Note, form.Note));
            item.Date = form.Date;
            item.Type = form.Type.Trim();
            item.Amount = MoneyHelper.Round(form.Amount, form.Currency);
            item.Currency = form.Currency;
            item.Note = form.Note?.Trim();
            item.ExchangeRate = rate;
            item.CashShiftId = shiftId;
            if (old == null) _context.Expenses.Add(item);
            await _context.SaveChangesAsync();

            this.Log($"Expense {(old == null ? "added" : "changed")}: {item.Type}, {MoneyHelper.Format(item.Amount, item.Currency)}{(shiftId != null ? ", from the cash drawer" : "")}." + changes);
            this.ToastSuccess("The expense was saved.");
            return RedirectToAction("Index");
        }

        private async Task<CashShift?> PrepareAsync()
        {
            var shift = await _shift.GetOpenShiftAsync(_me.Id!);
            ViewBag.HasShift = shift != null;
            // The types of this shop first, then the usual ones
            var used = await Mine.GroupBy(e => e.Type).OrderByDescending(g => g.Count()).Take(10).Select(g => g.Key).ToListAsync();
            ViewBag.Types = used.Concat(Expense.Types).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
            return shift;
        }
    }
}
