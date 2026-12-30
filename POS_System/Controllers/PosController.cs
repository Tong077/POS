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
    [Authorize(Policy = "View")]
    public class PosController : Controller
    {
        private readonly ICustomerRepository _customer;
        private readonly EntityConntext _context;
        private readonly IPosRepository _pos;
        private readonly ICurrencyRepository _currency;
        private readonly ICashShiftRepository _shift;
        private readonly ILogger<PosController> _logger;
        private readonly PosSettings _settings;
        private readonly ISmartRepository _smart;
        private readonly IKhqrRepository _khqr;
        private readonly ICurrentUserRepository _me;

        public PosController(ICustomerRepository customer, EntityConntext context, IPosRepository pos, ICurrencyRepository currency,
            ICashShiftRepository shift, ILogger<PosController> logger, ISettingRepository settings,
            ISmartRepository smart, IKhqrRepository khqr, ICurrentUserRepository me)
        {
            _customer = customer;
            _context = context;
            _pos = pos;
            _currency = currency;
            _shift = shift;
            _logger = logger;
            _settings = settings.Get();
            _smart = smart;
            _khqr = khqr;
            _me = me;
        }

        // Sale history
        // show = "today" or "refunded", from the buttons above the list
        public async Task<IActionResult> Index(string? show)
        {
            ViewBag.Show = show;
            var (count, revenue) = await _pos.GetTodayAsync();
            ViewBag.TodayCount = count;
            ViewBag.TodayRevenue = revenue;
            return View("Index", await _pos.GetSalesPageAsync(show, Request.GetSearch(), Request.GetPage(), Request.GetPageSize()));
        }

        [HttpGet]
        public IActionResult Create() => RedirectToAction("pos");

        // The selling screen
        [HttpGet]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> pos()
        {
            try
            {
                ViewBag.ExchangeRate = await _currency.GetKhrPerUsdAsync(DateTime.Now);
            }
            catch (InvalidOperationException ex)
            {
                this.ToastWarning(ex.Message);
                return RedirectToAction("Index", "Currency");
            }

            ViewBag.Customers = (await _customer.GetAll()).OrderBy(c => c.CustomerName).ToList();
            ViewBag.Categories = await _context.categories.OrderBy(c => c.CategoryName).ToListAsync();
            ViewBag.Products = await _context.products.AsNoTracking()
                .Include(p => p.Inventory)
                .Where(p => p.IsActive && p.Price != null)
                .OrderBy(p => p.ProductName)
                .ToListAsync();
            ViewBag.Settings = _settings;
            ViewBag.Pairs = await _smart.GetPairsAsync();
            ViewBag.HasShift = await _shift.GetOpenShiftAsync(_me.Id!) != null;
            return View(new SaleDTO());
        }

        // Called by the "Complete sale" button (views/Pos/postscript.cshtml)
        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> pos([FromBody] SaleDTO saleDTO)
        {
            if (saleDTO == null || !ModelState.IsValid)
                return Json(new { success = false, message = "Please check the sale and try again." });

            var (success, error, saleId) = await _pos.CreateSaleAsync(saleDTO);
            if (!success) return Json(new { success = false, message = error });

            var sale = await _pos.GetSaleWithDetailsAsync(saleId);
            return Json(new
            {
                success = true,
                saleId,
                change = MoneyHelper.Format(sale!.ChangeAmount, sale.Currency),
                hasChange = sale.ChangeAmount > 0,
                pointsEarned = sale.PointsEarned,
                points = sale.Customer?.Points,
                receiptUrl = Url.Action("Receipt", new { id = saleId })
            });
        }

        // Checks the sale, then gives the KHQR code for the customer to scan
        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Khqr([FromBody] SaleDTO saleDTO)
        {
            if (saleDTO == null || !ModelState.IsValid)
                return Json(new { success = false, message = "Please check the sale and try again." });

            var (success, error, total) = await _pos.CheckSaleAsync(saleDTO);
            if (!success) return Json(new { success = false, message = error });

            var (svg, code, khqrError) = _khqr.Create(total, saleDTO.Currency!, _settings);
            if (khqrError != null) return Json(new { success = false, message = khqrError });
            return Json(new { success = true, svg, code, amount = MoneyHelper.Format(total, saleDTO.Currency), minutes = KhqrService.ValidMinutes });
        }

        [HttpGet]
        public async Task<IActionResult> Receipt(int id)
        {
            var sale = await _pos.GetSaleWithDetailsAsync(id);
            if (sale == null) return NotFound();
            ViewBag.Settings = _settings;
            return View("Receipt", sale);
        }

        [HttpPost]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Refund(int id, string? reason)
        {
            var (success, error) = await _pos.RefundSaleAsync(id, reason);
            if (success) this.ToastSuccess($"Sale #{id} was refunded and the stock was returned.");
            else this.ToastError(error!);
            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> AddCustomer([FromBody] Customer customer)
        {
            if (customer == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(customer.CustomerName))
                return Json(new { success = false, message = "Please enter the customer name." });
            if (await _customer.PhoneExists(customer.Phone))
                return Json(new { success = false, message = "Another customer already uses this phone number." });

            try
            {
                var newCustomer = new Customer
                {
                    CustomerName = customer.CustomerName.Trim(),
                    Email = customer.Email,
                    Phone = customer.Phone,
                    Address = customer.Address
                };
                await _customer.addnew(newCustomer);
                return Json(new { success = true, customerId = newCustomer.CustomerId, customerName = newCustomer.CustomerName });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding customer.");
                return Json(new { success = false, message = "The customer was not saved. Please try again." });
            }
        }
    }
}
