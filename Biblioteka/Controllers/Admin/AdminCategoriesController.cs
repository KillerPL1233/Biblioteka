using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator,Employee")]
    public class AdminCategoriesController : Controller
    {
        private readonly LibraryDbContext _db;

        public AdminCategoriesController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var categories = await _db.Categories
                .Include(c => c.ParentCategory)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return View(categories);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var allCategories = await _db.Categories.ToListAsync();
            ViewBag.ParentCategoryId = new SelectList(allCategories, "Id", "Name");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Category category)
        {
            // Usuń błędy walidacji dla pól nawigacyjnych
            ModelState.Remove("ParentCategory");
            ModelState.Remove("Children");
            ModelState.Remove("Books");

            if (ModelState.IsValid)
            {
                try
                {
                    _db.Categories.Add(category);
                    await _db.SaveChangesAsync();
                    TempData["Success"] = "Kategoria została dodana pomyślnie.";
                    
                    // Jeśli to żądanie AJAX, zwróć JSON
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    {
                        return Json(new { success = true, id = category.Id, name = category.Name });
                    }
                    
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Jeśli to żądanie AJAX, zwróć błędy
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    {
                        return Json(new { success = false, errors = new[] { ex.Message } });
                    }
                    
                    ModelState.AddModelError("", $"Wystąpił błąd: {ex.Message}");
                }
            }

            var allCategories = await _db.Categories.ToListAsync();
            ViewBag.ParentCategoryId = new SelectList(allCategories, "Id", "Name", category.ParentCategoryId);
            
            // Jeśli to żądanie AJAX, zwróć błędy
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return Json(new { success = false, errors = errors });
            }
            
            return View(category);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            var allCategories = await _db.Categories.Where(c => c.Id != id).ToListAsync();
            ViewBag.ParentCategoryId = new SelectList(allCategories, "Id", "Name", category.ParentCategoryId);
            return View(category);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Category category)
        {
            if (id != category.Id)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _db.Entry(category).State = EntityState.Modified;
                    await _db.SaveChangesAsync();
                    TempData["Success"] = "Kategoria została zaktualizowana pomyślnie.";
                    return RedirectToAction("Index");
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CategoryExists(category.Id))
                    {
                        TempData["Error"] = "Kategoria nie została znaleziona.";
                        return NotFound();
                    }
                    throw;
                }
            }

            var allCategories = await _db.Categories.Where(c => c.Id != id).ToListAsync();
            ViewBag.ParentCategoryId = new SelectList(allCategories, "Id", "Name", category.ParentCategoryId);
            return View(category);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _db.Categories
                .Include(c => c.Children)
                .Include(c => c.Books)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                TempData["Error"] = "Kategoria nie została znaleziona.";
                return RedirectToAction("Index");
            }

            if (category.Children?.Any() == true)
            {
                TempData["Error"] = "Nie można usunąć kategorii, która ma podkategorie. Najpierw usuń lub przenieś podkategorie.";
                return RedirectToAction("Index");
            }

            if (category.Books?.Any() == true)
            {
                TempData["Error"] = "Nie można usunąć kategorii, która ma przypisane książki. Najpierw przenieś książki do innej kategorii.";
                return RedirectToAction("Index");
            }

            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Kategoria została usunięta pomyślnie.";
            return RedirectToAction("Index");
        }

        private bool CategoryExists(int id)
        {
            return _db.Categories.Any(e => e.Id == id);
        }
    }
}
