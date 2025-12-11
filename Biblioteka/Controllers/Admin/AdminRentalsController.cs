using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator,Employee")]
    public class AdminRentalsController : Controller
    {
        private readonly LibraryDbContext _db;
        private readonly IEmailService _emailService;

        public AdminRentalsController(LibraryDbContext db, IEmailService emailService)
        {
            _db = db;
            _emailService = emailService;
        }

        public async Task<IActionResult> Index()
        {
            var rentals = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return View(rentals);
        }

        [HttpPost]
        public async Task<IActionResult> ChangeState(int rentalId, RentalState newState)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .FirstOrDefaultAsync(r => r.Id == rentalId);

            if (rental == null)
                return NotFound();

            rental.State = newState;

            // Automatyczna aktualizacja stanu magazynowego
            if (newState == RentalState.Rented && rental.RentedAt == null)
            {
                rental.RentedAt = DateTime.Now;
                var settings = await GetSettingsAsync();
                rental.DueAt = DateTime.Now.AddDays(int.Parse(settings["RentalPeriodDays"]));
                rental.Book.Stock--;
            }
            else if (newState == RentalState.InStock)
            {
                rental.Book.Stock++;
                // Sprawdź kolejkę i przenieś książkę na półkę pierwszego w kolejce
                await ProcessQueueForBook(rental.BookId);
            }
            else if (newState == RentalState.WaitingPickup)
            {
                var settings = await GetSettingsAsync();
                rental.PickupBy = DateTime.Now.AddDays(int.Parse(settings["PickupTimeLimitDays"]));
            }

            await _db.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkWaitingPickup(int id)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound();

            if (rental.State != RentalState.InStock)
            {
                TempData["Error"] = "Tylko wypożyczenia w magazynie można oznaczyć jako oczekujące.";
                return RedirectToAction("Index");
            }

            var settings = await GetSettingsAsync();
            if (rental.Book.Stock <= 0)
            {
                TempData["Error"] = "Brak egzemplarzy w magazynie.";
                return RedirectToAction("Index");
            }

            rental.State = RentalState.WaitingPickup;
            rental.PickupBy = DateTime.Now.AddDays(int.Parse(settings["PickupTimeLimitDays"]));
            rental.RentedAt = null;
            rental.DueAt = null;
            rental.Book.Stock--;

            await _db.SaveChangesAsync();
            TempData["Success"] = $"Wypożyczenie #{id} oznaczone jako oczekujące na odbiór.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkRented(int id)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound();

            if (rental.State != RentalState.WaitingPickup)
            {
                TempData["Error"] = "Tylko wypożyczenia oczekujące na odbiór można oznaczyć jako wypożyczone.";
                return RedirectToAction("Index");
            }

            if (rental.Book.Stock <= 0)
            {
                TempData["Error"] = "Brak egzemplarzy w magazynie.";
                return RedirectToAction("Index");
            }

            var settings = await GetSettingsAsync();
            rental.State = RentalState.Rented;
            rental.RentedAt = DateTime.Now;
            rental.DueAt = rental.RentedAt.Value.AddDays(int.Parse(settings["RentalPeriodDays"]));
            rental.PickupBy = null;

            await _db.SaveChangesAsync();
            TempData["Success"] = $"Wypożyczenie #{id} oznaczone jako wypożyczone.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkReturned(int id)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound();

            if (rental.State != RentalState.Rented)
            {
                TempData["Error"] = "Tylko aktywne wypożyczenia można oznaczyć jako zwrócone.";
                return RedirectToAction("Index");
            }

            rental.State = RentalState.InStock;
            rental.Book.Stock++;

            var settings = await GetSettingsAsync();

            if (rental.DueAt.HasValue && DateTime.Now > rental.DueAt.Value)
            {
                var daysOverdue = (DateTime.Now - rental.DueAt.Value).Days;
                var finePerDay = decimal.Parse(settings["FinePerDay"], System.Globalization.CultureInfo.InvariantCulture);
                rental.FineAmount = daysOverdue * finePerDay;
            }
            else
            {
                rental.FineAmount = null;
            }

            rental.RentedAt = null;
            rental.DueAt = null;
            rental.PickupBy = null;

            await _db.SaveChangesAsync();

            // Przetwórz kolejkę dla tej książki
            await ProcessQueueForBook(rental.BookId);

            TempData["Success"] = $"Wypożyczenie #{id} oznaczone jako zwrócone.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> OverduePickups()
        {
            var settings = await GetSettingsAsync();
            var pickupLimitDays = int.Parse(settings["PickupTimeLimitDays"]);
            var cutoffDate = DateTime.Now.AddDays(-pickupLimitDays);

            var overdue = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .Where(r => r.State == RentalState.WaitingPickup && 
                            r.PickupBy.HasValue && 
                            r.PickupBy.Value < DateTime.Now)
                .ToListAsync();

            return View(overdue);
        }

        private async Task ProcessQueueForBook(int bookId)
        {
            var nextInQueue = await _db.QueueEntries
                .Include(q => q.ApplicationUser)
                .Include(q => q.Book)
                .Where(q => q.BookId == bookId)
                .OrderBy(q => q.EnqueuedAt)
                .FirstOrDefaultAsync();

            if (nextInQueue != null && nextInQueue.Book.Stock > 0)
            {
                // Utwórz wypożyczenie dla pierwszego w kolejce
                var settings = await GetSettingsAsync();
                var rental = new Rental
                {
                    BookId = bookId,
                    ApplicationUserId = nextInQueue.ApplicationUserId,
                    RequestedAt = DateTime.Now,
                    State = RentalState.WaitingPickup,
                    PickupBy = DateTime.Now.AddDays(int.Parse(settings["PickupTimeLimitDays"]))
                };

                nextInQueue.Book.Stock--;
                _db.Rentals.Add(rental);
                _db.QueueEntries.Remove(nextInQueue);
                await _db.SaveChangesAsync();

                // Wyślij email o dostępności
                await _emailService.SendEmailAsync(
                    nextInQueue.ApplicationUser.Email,
                    "Książka dostępna - Biblioteka",
                    $"Książka '{nextInQueue.Book.Title}' jest teraz dostępna i czeka na odbiór.");
            }
        }

        private async Task<Dictionary<string, string>> GetSettingsAsync()
        {
            try
            {
                return await _db.SystemSettings
                    .ToDictionaryAsync(s => s.Key, s => s.Value);
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                // Zwróć domyślne wartości jeśli tabela nie istnieje
                return new Dictionary<string, string>
                {
                    { "MaxBooksPerUser", "5" },
                    { "MaxWaitingBooks", "3" },
                    { "PickupTimeLimitDays", "7" },
                    { "MaxRentalDays", "30" },
                    { "FinePerDay", "2.00" },
                    { "ReminderDaysBeforePickup", "1" },
                    { "RentalPeriodDays", "30" }
                };
            }
        }
    }
}

