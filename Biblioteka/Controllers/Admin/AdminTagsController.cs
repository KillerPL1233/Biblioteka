using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator,Employee")]
    public class AdminTagsController : Controller
    {
        private readonly LibraryDbContext _db;

        public AdminTagsController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var tags = await _db.Tags
                .Include(t => t.BookTags)
                .OrderBy(t => t.Name)
                .ToListAsync();
            return View(tags);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Tag tag)
        {
            // Usuń błędy walidacji dla pól nawigacyjnych
            ModelState.Remove("BookTags");

            if (ModelState.IsValid)
            {
                try
                {
                    // Sprawdź czy tag o takiej nazwie już istnieje
                    var existingTag = await _db.Tags.FirstOrDefaultAsync(t => t.Name.ToLower() == tag.Name.ToLower());
                    if (existingTag != null)
                    {
                        ModelState.AddModelError("Name", "Tag o tej nazwie już istnieje.");
                        
                        // Jeśli to żądanie AJAX, zwróć błędy
                        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                        {
                            return Json(new { success = false, errors = new[] { "Tag o tej nazwie już istnieje." } });
                        }
                        
                        return View(tag);
                    }

                    _db.Tags.Add(tag);
                    await _db.SaveChangesAsync();
                    TempData["Success"] = "Tag został dodany pomyślnie.";
                    
                    // Jeśli to żądanie AJAX, zwróć JSON
                    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    {
                        return Json(new { success = true, id = tag.Id, name = tag.Name });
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

            // Jeśli to żądanie AJAX, zwróć błędy
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                return Json(new { success = false, errors = errors });
            }
            
            return View(tag);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var tag = await _db.Tags.FindAsync(id);
            if (tag == null)
                return NotFound();

            return View(tag);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Tag tag)
        {
            if (id != tag.Id)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    // Sprawdź czy tag o takiej nazwie już istnieje (poza aktualnym)
                    var existingTag = await _db.Tags.FirstOrDefaultAsync(t => t.Name.ToLower() == tag.Name.ToLower() && t.Id != id);
                    if (existingTag != null)
                    {
                        ModelState.AddModelError("Name", "Tag o tej nazwie już istnieje.");
                        return View(tag);
                    }

                    _db.Entry(tag).State = EntityState.Modified;
                    await _db.SaveChangesAsync();
                    TempData["Success"] = "Tag został zaktualizowany pomyślnie.";
                    return RedirectToAction("Index");
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!TagExists(tag.Id))
                    {
                        TempData["Error"] = "Tag nie został znaleziony.";
                        return NotFound();
                    }
                    throw;
                }
            }

            return View(tag);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var tag = await _db.Tags
                .Include(t => t.BookTags)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tag == null)
            {
                TempData["Error"] = "Tag nie został znaleziony.";
                return RedirectToAction("Index");
            }

            // Usuń powiązania z książkami
            if (tag.BookTags?.Any() == true)
            {
                _db.BookTags.RemoveRange(tag.BookTags);
            }

            _db.Tags.Remove(tag);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Tag został usunięty pomyślnie.";
            return RedirectToAction("Index");
        }

        private bool TagExists(int id)
        {
            return _db.Tags.Any(e => e.Id == id);
        }
    }
}
