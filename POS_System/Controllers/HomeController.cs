using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class HomeController : Controller
    {
        private readonly IPosRepository _pos;
        private readonly ICustomerRepository _customer;
        private readonly IInventoryRepository _inventory;
        private readonly ISmartRepository _smart;
        public HomeController(IPosRepository pos, ICustomerRepository customer, IInventoryRepository inventory, ISmartRepository smart)
        {
            _pos = pos;
            _customer = customer;
            _inventory = inventory;
            _smart = smart;
        }

        public async Task<IActionResult> Index()
        {
            var (count, revenue) = await _pos.GetTodayAsync();
            ViewBag.TodayCount = count;
            ViewBag.TodayRevenue = revenue;
            ViewBag.CustomerCount = (await _customer.GetAll()).Count();
            ViewBag.Reorder = await _inventory.GetReorderSuggestionsAsync();
            ViewBag.Week = await _smart.GetWeekAsync();
            ViewBag.Tips = await _smart.GetTipsAsync();
            ViewBag.Forecast = await _smart.GetForecastAsync();
            ViewBag.Steps = await _smart.GetSetupStepsAsync(User.IsInRole("Admin"));
            return View("Index");
        }

        // Numbers and charts for the chosen month (Views/Home/GetChart.cshtml)
        [HttpGet]
        public async Task<IActionResult> GetChartData(int? month, int? year)
        {
            var m = month ?? DateTime.Now.Month;
            var y = year ?? DateTime.Now.Year;
            if (m < 1 || m > 12 || y < 2000 || y > 2100) return BadRequest();
            return Json(await _pos.GetDashboardAsync(m, y));
        }

        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(NoStore = true)]
        public IActionResult Error() => View("Error");

        // Wrong address or a record that was deleted
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(NoStore = true)]
        public IActionResult Status(int id)
        {
            ViewBag.NotFound = id == 404;
            return View("Error");
        }
    }
}
