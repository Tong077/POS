using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using POS_System.Helpers;
using POS_System.Service;

namespace POS_System.Controllers
{
    // Who did what, and when. The lines are written by ActivityFilter (Helpers/ActivityHelper.cs)
    [Authorize(Roles = "Admin")]
    public class ActivityController : Controller
    {
        private readonly IActivityRepository _activity;
        public ActivityController(IActivityRepository activity)
        {
            _activity = activity;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? area, string? person, DateTime? day)
        {
            try
            {
                ViewBag.Area = area;
                ViewBag.Person = person;
                ViewBag.Day = day;
                ViewBag.People = await _activity.GetPeopleAsync();
                return View("Index", await _activity.GetPageAsync(area, person, day, Request.GetSearch(), Request.GetPage(), Request.GetPageSize()));
            }
            catch (SqlException ex) when (ex.Number == 208) // the table is not there yet
            {
                this.ToastWarning("The Activity log needs a database update. Run Update-Database in Visual Studio.");
                return RedirectToAction("Index", "Home");
            }
        }
    }
}
