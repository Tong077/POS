using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS_System.Service;

namespace POS_System.Controllers
{
    // Search window in the top bar (wwwroot/js/pos-layout.js)
    [Authorize(Policy = "View")]
    public class SearchController : Controller
    {
        private readonly ISearchRepository _search;
        public SearchController(ISearchRepository search)
        {
            _search = search;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? q)
        {
            var results = await _search.SearchAsync(q ?? "");
            return Json(results.Select(r => new { r.Group, r.Text, r.Note, r.Icon, Url = Url.Content(r.Url) }));
        }
    }
}
