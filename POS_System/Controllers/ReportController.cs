using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Helpers;
using POS_System.Service;

namespace POS_System.Controllers
{
    // Only Admin: it shows the profit and the sales of every cashier
    [Authorize(Roles = "Admin")]
    public class ReportController : Controller
    {
        private readonly IReportRepository _report;
        private readonly ISettingRepository _setting;
        private readonly ITelegramRepository _telegram;
        public ReportController(IReportRepository report, ISettingRepository setting, ITelegramRepository telegram)
        {
            _report = report;
            _setting = setting;
            _telegram = telegram;
        }

        // No dates = today
        [HttpGet]
        public async Task<IActionResult> Index(DateTime? from, DateTime? to)
        {
            ViewBag.TelegramOn = _setting.Get().TelegramOn;
            var (first, last) = Range(from, to);
            return View("Index", await _report.GetAsync(first, last));
        }

        // Every product that was sold
        [HttpGet]
        public async Task<IActionResult> Excel(DateTime? from, DateTime? to)
        {
            var (first, last) = Range(from, to);
            var report = await _report.GetAsync(first, last);
            var file = ExcelHelper.Create(report.Products, ("Product", p => p.Name), ("Sold", p => p.Count),
                ("Sales (USD)", p => Math.Round(p.Sales, 2)), ("Profit (USD)", p => Math.Round(p.Profit, 2)));
            return File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"report-{first:yyyy-MM-dd}-{last:yyyy-MM-dd}.xlsx");
        }

        [HttpPost]
        public async Task<IActionResult> Send(DateTime? from, DateTime? to)
        {
            var (first, last) = Range(from, to);
            var settings = _setting.Get();
            var error = settings.TelegramOn
                ? await _telegram.SendNowAsync(settings, await _report.ToMessageAsync(await _report.GetAsync(first, last)))
                : "Telegram is off. Turn it on in Shop Settings.";
            if (error == null)
            {
                this.Log($"Sales report sent to Telegram: {first:dd MMM yyyy} - {last:dd MMM yyyy}.", area: "Sales");
                this.ToastSuccess("Sent! Please check Telegram.");
            }
            else this.ToastError(error);
            return RedirectToAction("Index", new { from = first.ToString("yyyy-MM-dd"), to = last.ToString("yyyy-MM-dd") });
        }

        private static (DateTime From, DateTime To) Range(DateTime? from, DateTime? to)
        {
            var today = DateTime.Today;
            var first = (from ?? to ?? today).Date;
            var last = (to ?? from ?? today).Date;
            if (first > last) (first, last) = (last, first);
            if (last > today) last = today;
            if (first > last) first = last;
            if (first < last.AddYears(-3)) first = last.AddYears(-3);
            return (first, last);
        }
    }
}
