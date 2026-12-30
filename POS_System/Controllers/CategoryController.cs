using Microsoft.AspNetCore.Authorization;
using POS_System.Helpers;
using Microsoft.AspNetCore.Mvc;
using POS_System.Models;
using POS_System.Service;

namespace POS_System.Controllers
{
    [Authorize(Policy = "View")]
    public class CategoryController : Controller
    {
        private readonly ICateogyRepository _categoryRepository;
        private readonly IProductRepository _product;
        public CategoryController(ICateogyRepository categoryRepository, IProductRepository product)
        {
            _product = product;
            _categoryRepository = categoryRepository;
        }
        public async Task<IActionResult> Index()
        {
            var categories = await _categoryRepository.GetAll();
            var sorted = categories.OrderBy(c => c.CategoryName).ToList();
            ViewBag.Order = sorted.Select(c => c.CategoryId).ToList(); // the color of a category comes from its place in this list
            ViewBag.Counts = (await _product.GetAll()).GroupBy(p => p.Category?.CategoryId ?? p.CategoryId ?? 0).ToDictionary(g => g.Key, g => g.Count());
            return View("Index", this.ToPage(sorted, c => $"{c.CategoryName} {c.Description}"));
        }

        [HttpGet]
        [Authorize(Policy = "Create")]
        public IActionResult Create(int? count = 1)
        {
            var categories = Enumerable.Range(0, count!.Value).Select(_ => new Category()).ToList();

            return View("Create",categories);
        }
       
        [HttpPost]
        [Authorize(Policy = "Create")]
        public async Task<IActionResult> Store(List<Category> categories)
        {
            if (categories == null || !categories.Any())
            {
                return View("Create", categories);
            }

            var validCategories = categories.Where(x => !string.IsNullOrWhiteSpace(x.CategoryName)).ToList();
            if (!validCategories.Any())
            {
                return View("Create", validCategories);
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var category in validCategories)
            {
                category.CategoryName = category.CategoryName.Trim();
                if (names.Add(category.CategoryName) && !await _categoryRepository.NameExists(category.CategoryName)) continue;
                ModelState.AddModelError("", $"The category \"{category.CategoryName}\" already exists.");
                return View("Create", validCategories);
            }

            var result = await _categoryRepository.addnew(validCategories);
            if (result)
            {
                this.ToastSuccess("The category was added.");
                return RedirectToAction("Index");
            }

            return View("Create", validCategories);
        }

        [HttpGet]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Edit(int CategoryId)
        {
            var category = await _categoryRepository.GetByt(CategoryId);
            if (category == null) return NotFound();
            return View("Edit", category);
        }
        [HttpPost]
        [Authorize(Policy = "Update")]
        public async Task<IActionResult> Update(Category category)
        {
            if (!ModelState.IsValid)
            {
                return View("Edit", category);
            }
            category.CategoryName = category.CategoryName.Trim();
            if (await _categoryRepository.NameExists(category.CategoryName, category.CategoryId))
            {
                ModelState.AddModelError("CategoryName", "Another category already uses this name.");
                return View("Edit", category);
            }
            if (await _categoryRepository.update(category))
            {
                this.ToastSuccess("The category was updated.");
                return RedirectToAction("Index");
            }
            return View("Edit", category);
        }
        [HttpGet]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Delete(int CategoryId)
        {
            var category = await _categoryRepository.GetByt(CategoryId);
            if (category == null) return NotFound();
            return View("Delete", category);
        }
        [HttpPost]
        [Authorize(Policy = "Delete")]
        public async Task<IActionResult> Destroy(Category category)
        {
            if (await _categoryRepository.delete(category))
            {
                this.ToastSuccess("The category was deleted.");
                return RedirectToAction("Index");
            }
            this.ToastWarning("This category is used by other records, so it cannot be deleted.");
            return RedirectToAction("Index");
        }
    }
}
