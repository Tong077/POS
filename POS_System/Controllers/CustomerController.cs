using Microsoft.AspNetCore.Authorization;
using POS_System.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class CustomerController : Controller
    {
        private readonly ICustomerRepository _customer;
        private readonly EntityConntext _context;
        private readonly IDebtRepository _debt;
        public CustomerController(ICustomerRepository customer, EntityConntext cont, IDebtRepository debt)
        {
            _debt = debt;
            _customer = customer;
            _context = cont;
        }
        // show = "debt": only customers who still have to pay
        public async Task<IActionResult> Index(string? show)
        {
            var customers = await _customer.GetAll();
            var debts = await _debt.GetAllInUsdAsync();
            ViewBag.Debts = debts;
            ViewBag.Show = show;
            if (show == "debt") customers = customers.Where(c => debts.ContainsKey(c.CustomerId));
            // How often each customer came, and the last time
            ViewBag.Visits = (await _context.sales
                .Where(s => s.CustomerID != null && s.Status == SaleStatus.Completed)
                .GroupBy(s => s.CustomerID!.Value)
                .Select(g => new { Id = g.Key, Count = g.Count(), Last = g.Max(s => s.SaleDate) })
                .ToListAsync()).ToDictionary(x => x.Id, x => (x.Count, x.Last));
            return View("Index", this.ToPage(customers.OrderBy(c => c.CustomerId), c => $"{c.CustomerName} {c.Phone} {c.Email} {c.Address}"));
        }
        // What a customer still owes, and a form to pay it
        [HttpGet]
        public async Task<IActionResult> Details(int CustomerId)
        {
            var debt = await _debt.GetAsync(CustomerId);
            return debt == null ? NotFound() : View("Details", debt);
        }
        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> PayDebt(int customerId, decimal amount, string? currency, string? method, string? note, decimal known)
        {
            var error = ModelState.IsValid ? await _debt.PayAsync(customerId, amount, currency, method, note, known) : "Please enter the amount.";
            var debt = await _debt.GetAsync(customerId);
            if (debt == null) return NotFound();
            if (error != null)
            {
                this.ToastError(error);
                ModelState.Clear();
                ViewBag.Amount = amount > 0 ? amount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "";
                ViewBag.Currency = currency;
                return View("Details", debt);
            }
            this.Log($"Customer {debt.Customer.CustomerName} paid {MoneyHelper.Format(amount, currency)} of their debt ({method}). Still owes {MoneyHelper.Format(debt.InUsd, "USD")}.");
            this.ToastSuccess(debt.Sales.Count == 0 ? "Payment saved. Everything is paid now." : $"Payment saved. Still to pay: {MoneyHelper.Format(debt.InUsd, "USD")}.");
            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Policy = "Create")]
        public IActionResult Create()
        {
            return View("Create");
        }
        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Stores(Customer custmer)
        {
            if (!ModelState.IsValid)
            {
                this.ToastWarning("Please check the form and try again.");
                return View("Create", custmer);
            }
            if (await _customer.PhoneExists(custmer.Phone))
            {
                ModelState.AddModelError("Phone", "Another customer already uses this phone number.");
                return View("Create", custmer);
            }
            var cus = await _customer.addnew(custmer);
            if (cus)
            {
                this.Log($"Customer {custmer.CustomerName} added.");
                this.ToastSuccess("The customer was added.");
                return RedirectToAction("Index");
            }
            return View("Create");
        }
        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int CustomerId)
        {
            var cus = await _customer.GetById(CustomerId);
            if (cus == null) return NotFound();
            return View("Edit", cus);
        }
        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(Customer customer)
        {
            if (!ModelState.IsValid)
            {
                this.ToastWarning("Please check the form and try again.");
                return View("Edit", customer);
            }
            if (await _customer.PhoneExists(customer.Phone, customer.CustomerId))
            {
                ModelState.AddModelError("Phone", "Another customer already uses this phone number.");
                return View("Edit", customer);
            }
            var old = await this.BeforeAsync<Customer>(c => c.CustomerId == customer.CustomerId);
            var cus = await _customer.update(customer);
            if (cus)
            {
                this.Log($"Customer {old?.CustomerName} changed." + ActivityHelper.Changes(("Name", old?.CustomerName, customer.CustomerName),
                    ("Phone", old?.Phone, customer.Phone), ("Email", old?.Email, customer.Email), ("Address", old?.Address, customer.Address)));
                this.ToastSuccess("The customer was updated.");
                return RedirectToAction("Index");
            }
            return View("Edit", customer);
        }
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Delete(int CustomerId)
        {
            var cus = await _customer.GetById(CustomerId);
            if (cus == null) return NotFound();
            return View("Delete", cus);
        }
        [HttpPost]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Destroy(Customer customer)
        {
            if (!ModelState.IsValid)
            {
                return View("Delete", customer);
            }
            var old = await this.BeforeAsync<Customer>(c => c.CustomerId == customer.CustomerId);
            var cus = await _customer.delete(customer);
            if (cus)
            {
                this.Log($"Customer {old?.CustomerName} deleted.");
                this.ToastSuccess("The customer was deleted.");
                return RedirectToAction("Index");
            }
            this.ToastWarning("This customer is used by other records, so it cannot be deleted.");
            return RedirectToAction("Index");
        }


      
    }
}

   