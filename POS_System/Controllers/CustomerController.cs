using Microsoft.AspNetCore.Authorization;
using POS_System.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;
using POS_System.Service;
using X.PagedList.Extensions;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class CustomerController : Controller
    {
        private readonly ICustomerRepository _customer;
        private readonly EntityConntext _context;
        public CustomerController(ICustomerRepository customer, EntityConntext cont)
        {
            _customer = customer;
            _context = cont;
        }
        public async Task<IActionResult> Index(int? page)
        {
            int pageSize = 10; // Number of records per page
            int pageNumber = page ?? 1; // Default to the first page if no page number is provided

            var cut = await _customer.GetAll();
            var pageList = cut.ToPagedList(pageNumber, pageSize);
            return View("Index",pageList);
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
            var cus = await _customer.addnew(custmer);
            if (cus)
            {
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
            var cus = await _customer.update(customer);
            if (cus)
            {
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
            var cus = await _customer.delete(customer);
            if (cus)
            {
                this.ToastSuccess("The customer was deleted.");
                return RedirectToAction("Index");
            }
            this.ToastWarning("This customer is used by other records, so it cannot be deleted.");
            return RedirectToAction("Index");
        }


      
    }
}

   