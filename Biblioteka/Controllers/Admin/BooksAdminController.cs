using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace Biblioteka.Controllers.Admin
{
    [Route("admin/books")]
    public class BooksAdminController : Controller
    {
        private readonly LibraryDbContext _db;

        public BooksAdminController(LibraryDbContext db)
        {
            _db = db;
        }

        // GET: admin/books
        [HttpGet("")]
        public async Task<IActionResult> Index(string? search = null)
        {
            var query = _db.Books.Include(b => b.Category).AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(b =>
                    b.Title.Contains(search) ||
                    b.Author.Contains(search) ||
                    b.ISBN.Contains(search));
            }

            var list = await query.OrderBy(b => b.Title).ToListAsync();
            return View(list);
        }

        // GET: admin/books/create
        [HttpGet("create")]
        public IActionResult Create()
        {
            ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name");
            return View();
        }


        [HttpPost("create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Book model)
        {
            // sprawdzamy ModelState
            if (!ModelState.IsValid)
            {
                ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name");
                ViewBag.ModelErrors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                return View(model);
            }

            // weryfikacja CategoryId
            if (model.CategoryId != 0)
            {
                var categoryExists = await _db.Categories.AnyAsync(c => c.Id == model.CategoryId);
                if (!categoryExists)
                {
                    ModelState.AddModelError("CategoryId", $"Kategoria o Id = {model.CategoryId} nie istnieje.");
                    ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name");
                    ViewBag.ModelErrors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return View(model);
                }
            }

            try
            {
                await _db.Books.AddAsync(model);
                await _db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Błąd zapisu do bazy: {ex.Message}");
                ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name");
                ViewBag.ModelErrors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                return View(model);
            }
        }




        // GET: admin/books/edit/5
        [HttpGet("edit/{id}")]
        public async Task<IActionResult> Edit(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book == null)
                return NotFound();

            return View(book);
        }

        [HttpPost("edit/{id}")]
        public async Task<IActionResult> Edit(int id, Book model)
        {
            if (id != model.Id)
                return BadRequest();

            if (!ModelState.IsValid)
            {
                ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name", model.CategoryId);
                ViewBag.ModelErrors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                return View(model);
            }

            // Sprawdzenie CategoryId
            if (model.CategoryId != 0)
            {
                var categoryExists = await _db.Categories.AnyAsync(c => c.Id == model.CategoryId);
                if (!categoryExists)
                {
                    ModelState.AddModelError("CategoryId", $"Kategoria o Id = {model.CategoryId} nie istnieje.");
                    ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name", model.CategoryId);
                    ViewBag.ModelErrors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    return View(model);
                }
            }

            try
            {
                // Pobieramy istniejącą książkę z bazy
                var bookInDb = await _db.Books.FindAsync(id);
                if (bookInDb == null)
                    return NotFound();

                // Aktualizujemy tylko pola, które użytkownik może zmienić
                bookInDb.Title = model.Title;
                bookInDb.Author = model.Author;
                bookInDb.ISBN = model.ISBN;
                bookInDb.Description = model.Description;
                bookInDb.TableOfContents = model.TableOfContents;
                bookInDb.Stock = model.Stock;
                bookInDb.CategoryId = model.CategoryId;

                await _db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Błąd zapisu do bazy: {ex.Message}");
                ViewBag.Categories = new SelectList(_db.Categories, "Id", "Name", model.CategoryId);
                ViewBag.ModelErrors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                return View(model);
            }
        }


        // POST: admin/books/delete/5
        [HttpPost("delete/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book != null)
            {
                _db.Books.Remove(book);
                await _db.SaveChangesAsync();
            }

            return RedirectToAction("Index");
        }


        [HttpPost("debug-api-create")]
        [AllowAnonymous]
        public async Task<IActionResult> DebugApiCreate([FromBody] Book b)
        {
            if (b == null) return BadRequest("Brak ciała żądania.");

            if (b.CategoryId != 0)
            {
                var exists = await _db.Categories.AnyAsync(c => c.Id == b.CategoryId);
                if (!exists)
                {
                    return BadRequest($"Kategoria o Id = {b.CategoryId} nie istnieje.");
                }
            }

            await _db.Books.AddAsync(b);
            await _db.SaveChangesAsync();
            return Ok(new { ok = true, id = b.Id });
        }



    }
}
