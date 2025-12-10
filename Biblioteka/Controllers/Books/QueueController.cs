using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Biblioteka.ViewControllers.Books
{
    [Authorize]
    public class QueueController : Controller
    {
        private readonly LibraryDbContext _db;

        public QueueController(LibraryDbContext db)
        {
            _db = db;
        }

        [HttpPost]
        public async Task<IActionResult> JoinQueue(int bookId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var book = await _db.Books.FindAsync(bookId);

            if (book == null)
                return NotFound();

            // Sprawdź czy użytkownik już jest w kolejce
            var existingEntry = await _db.QueueEntries
                .FirstOrDefaultAsync(q => q.BookId == bookId && q.ApplicationUserId == userId);

            if (existingEntry != null)
            {
                TempData["Error"] = "Jesteś już w kolejce do tej książki.";
                return RedirectToAction("Details", "Books", new { id = bookId });
            }

            // Sprawdź czy użytkownik już ma wypożyczenie tej książki
            var existingRental = await _db.Rentals
                .FirstOrDefaultAsync(r => r.BookId == bookId && 
                                          r.ApplicationUserId == userId &&
                                          (r.State == RentalState.Rented || r.State == RentalState.WaitingPickup));

            if (existingRental != null)
            {
                TempData["Error"] = "Masz już tę książkę wypożyczoną lub oczekującą na odbiór.";
                return RedirectToAction("Details", "Books", new { id = bookId });
            }

            var queueEntry = new QueueEntry
            {
                BookId = bookId,
                ApplicationUserId = userId,
                EnqueuedAt = DateTime.Now
            };

            _db.QueueEntries.Add(queueEntry);
            await _db.SaveChangesAsync();

            TempData["Success"] = "Zostałeś dodany do kolejki. Otrzymasz email gdy książka będzie dostępna.";
            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        [HttpPost]
        public async Task<IActionResult> LeaveQueue(int bookId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var queueEntry = await _db.QueueEntries
                .FirstOrDefaultAsync(q => q.BookId == bookId && q.ApplicationUserId == userId);

            if (queueEntry != null)
            {
                _db.QueueEntries.Remove(queueEntry);
                await _db.SaveChangesAsync();
                TempData["Success"] = "Zostałeś usunięty z kolejki.";
            }

            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        [HttpGet]
        public async Task<IActionResult> MyQueues()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var queues = await _db.QueueEntries
                .Include(q => q.Book)
                    .ThenInclude(b => b.Category)
                .Where(q => q.ApplicationUserId == userId)
                .OrderBy(q => q.EnqueuedAt)
                .ToListAsync();

            return View(queues);
        }
    }
}

