using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator,Employee")]
    public class AdminBooksController : Controller
    {
        private readonly LibraryDbContext _db;

        public AdminBooksController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var books = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .ToListAsync();
            return View(books);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Categories = new SelectList(await _db.Categories.ToListAsync(), "Id", "Name");
            ViewBag.Tags = await _db.Tags.ToListAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Book book, int[] tagIds)
        {
            // Usuń błędy walidacji dla pól nawigacyjnych (są opcjonalne)
            ModelState.Remove("Category");
            ModelState.Remove("BookTags");
            ModelState.Remove("Files");
            ModelState.Remove("Rentals");
            ModelState.Remove("QueueEntries");

            // Ustaw wartości domyślne dla opcjonalnych pól
            if (string.IsNullOrEmpty(book.ISBN))
                book.ISBN = string.Empty;
            if (string.IsNullOrEmpty(book.Description))
                book.Description = string.Empty;
            if (string.IsNullOrEmpty(book.TableOfContents))
                book.TableOfContents = string.Empty;

            if (ModelState.IsValid)
            {
                try
                {
                    _db.Books.Add(book);
                    await _db.SaveChangesAsync();

                    if (tagIds != null && tagIds.Length > 0)
                    {
                        foreach (var tagId in tagIds)
                        {
                            _db.BookTags.Add(new BookTag { BookId = book.Id, TagId = tagId });
                        }
                        await _db.SaveChangesAsync();
                    }

                    TempData["Success"] = "Książka została dodana pomyślnie.";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Wystąpił błąd podczas dodawania książki: {ex.Message}";
                }
            }
            else
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                TempData["Error"] = $"Błędy walidacji: {string.Join(", ", errors)}";
            }

            ViewBag.Categories = new SelectList(await _db.Categories.ToListAsync(), "Id", "Name", book.CategoryId);
            ViewBag.Tags = await _db.Tags.ToListAsync();
            return View(book);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var book = await _db.Books
                .Include(b => b.BookTags)
                .FirstOrDefaultAsync(b => b.Id == id);
            
            if (book == null)
                return NotFound();

            ViewBag.Categories = new SelectList(await _db.Categories.ToListAsync(), "Id", "Name", book.CategoryId);
            ViewBag.Tags = await _db.Tags.ToListAsync();
            ViewBag.SelectedTagIds = book.BookTags.Select(bt => bt.TagId).ToArray();
            
            return View(book);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Book book, int[] tagIds)
        {
            if (id != book.Id)
                return NotFound();

            // Usuń błędy walidacji dla pól nawigacyjnych (są opcjonalne)
            ModelState.Remove("Category");
            ModelState.Remove("BookTags");
            ModelState.Remove("Files");
            ModelState.Remove("Rentals");
            ModelState.Remove("QueueEntries");

            // Ustaw wartości domyślne dla opcjonalnych pól
            if (string.IsNullOrEmpty(book.ISBN))
                book.ISBN = string.Empty;
            if (string.IsNullOrEmpty(book.Description))
                book.Description = string.Empty;
            if (string.IsNullOrEmpty(book.TableOfContents))
                book.TableOfContents = string.Empty;

            // Debug: sprawdź ModelState
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                TempData["Error"] = $"Błędy walidacji: {string.Join(", ", errors)}";
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Pobierz istniejącą książkę z bazy danych
                    var existingBook = await _db.Books
                        .Include(b => b.BookTags)
                        .FirstOrDefaultAsync(b => b.Id == id);

                    if (existingBook == null)
                    {
                        TempData["Error"] = "Książka nie została znaleziona.";
                        return RedirectToAction("Index");
                    }

                    // Zaktualizuj właściwości książki
                    existingBook.Title = book.Title;
                    existingBook.Author = book.Author;
                    existingBook.ISBN = book.ISBN;
                    existingBook.Description = book.Description;
                    existingBook.TableOfContents = book.TableOfContents;
                    existingBook.CategoryId = book.CategoryId;
                    existingBook.Stock = book.Stock;

                    // Usuń stare tagi
                    var existingTags = _db.BookTags.Where(bt => bt.BookId == id).ToList();
                    _db.BookTags.RemoveRange(existingTags);

                    await _db.SaveChangesAsync();

                    // Dodaj nowe tagi
                    if (tagIds != null && tagIds.Length > 0)
                    {
                        foreach (var tagId in tagIds)
                        {
                            _db.BookTags.Add(new BookTag { BookId = existingBook.Id, TagId = tagId });
                        }
                        await _db.SaveChangesAsync();
                    }

                    TempData["Success"] = "Książka została zaktualizowana pomyślnie.";
                    return RedirectToAction("Index");
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!BookExists(book.Id))
                    {
                        TempData["Error"] = "Książka nie została znaleziona.";
                        return RedirectToAction("Index");
                    }
                    throw;
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Wystąpił błąd podczas zapisywania: {ex.Message}";
                    return RedirectToAction("Edit", new { id });
                }
            }

            ViewBag.Categories = new SelectList(await _db.Categories.ToListAsync(), "Id", "Name", book.CategoryId);
            ViewBag.Tags = await _db.Tags.ToListAsync();
            ViewBag.SelectedTagIds = tagIds ?? Array.Empty<int>();
            return View(book);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book == null)
                return NotFound();

            _db.Books.Remove(book);
            await _db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        private bool BookExists(int id)
        {
            return _db.Books.Any(e => e.Id == id);
        }
    }
}

