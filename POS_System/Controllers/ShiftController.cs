using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Helpers;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "Create")]
    public class ShiftController : Controller
    {
        private readonly ICashShiftRepository _shift;
        private readonly ICurrentUserRepository _me;
        private readonly ISettingRepository _setting;
        private readonly ITelegramRepository _telegram;
        public ShiftController(ICashShiftRepository shift, ICurrentUserRepository me, ISettingRepository setting, ITelegramRepository telegram)
        {
            _shift = shift;
            _me = me;
            _setting = setting;
            _telegram = telegram;
        }

        private string UserId => _me.Id!;

        // Admin sees every shift, a cashier sees only their own
        public async Task<IActionResult> Index()
        {
            ViewBag.OpenShift = await _shift.GetOpenShiftAsync(UserId);
            var shifts = await _shift.GetAllAsync(_me.IsAdmin ? null : UserId);
            return View("Index", this.ToPage(shifts, s => $"{s.CashierName} {s.Note} {s.OpenedAt:dd MMM yyyy}"));
        }

        [HttpPost]
        public async Task<IActionResult> Open(decimal openingUSD, decimal openingKHR)
        {
            if (!ModelState.IsValid) { this.ToastError("Please enter valid amounts."); return RedirectToAction("Index"); }

            var user = await _me.GetAsync();
            var (success, error) = await _shift.OpenAsync(UserId, user?.DisplayUsername ?? user?.Email, openingUSD, openingKHR);
            if (!success) { this.ToastError(error!); return RedirectToAction("Index"); }

            this.Log($"Shift opened with {MoneyHelper.Format(openingUSD, "USD")} and {MoneyHelper.Format(openingKHR, "KHR")}.");
            this.ToastSuccess("Shift opened. Have a good day!");
            return RedirectToAction("pos", "Pos");
        }

        [HttpPost]
        public async Task<IActionResult> Close(decimal countedUSD, decimal countedKHR, string? note)
        {
            if (!ModelState.IsValid) { this.ToastError("Please enter valid amounts."); return RedirectToAction("Index"); }

            var (success, error, shift) = await _shift.CloseAsync(UserId, countedUSD, countedKHR, note);
            if (success)
            {
                var correct = shift!.CountedUSD == shift.ExpectedUSD && shift.CountedKHR == shift.ExpectedKHR;
                this.Log("Shift closed. " + (correct ? "The cash is correct." : $"The cash does not match: counted {MoneyHelper.Format(shift.CountedUSD, "USD")} and {MoneyHelper.Format(shift.CountedKHR, "KHR")}, "
                    + $"should be {MoneyHelper.Format(shift.ExpectedUSD, "USD")} and {MoneyHelper.Format(shift.ExpectedKHR, "KHR")}."), important: !correct);
            }
            if (!success) this.ToastError(error!);
            else if (shift!.CountedUSD == shift.ExpectedUSD && shift.CountedKHR == shift.ExpectedKHR) this.ToastSuccess("Shift closed. The cash is correct!");
            else this.ToastWarning("Shift closed, but the cash does not match. Please check the difference.");

            if (success) SendAlert(shift!);
            return RedirectToAction("Index");
        }

        private void SendAlert(CashShift shift)
        {
            static string Line(decimal? counted, decimal expected, string currency)
            {
                var difference = (counted ?? 0) - expected;
                return $"{MoneyHelper.Format(counted, currency)} ({(difference == 0 ? "correct" : (difference > 0 ? "over " : "short ") + MoneyHelper.Format(Math.Abs(difference), currency))})";
            }
            var settings = _setting.Get();
            _telegram.Send(settings, $"🕘 {settings.ShopName}: {shift.CashierName} closed the shift\nCash $: {Line(shift.CountedUSD, shift.ExpectedUSD, "USD")}\nCash ៛: {Line(shift.CountedKHR, shift.ExpectedKHR, "KHR")}");
        }
    }
}
