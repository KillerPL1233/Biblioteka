using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.ViewModels.Cart;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

namespace Biblioteka.ViewControllers.Cart
{
    [Authorize]
    public class CartController : Controller
    {
        private readonly LibraryDbContext _db;
        private const string CartSessionKey = "Cart";

        public CartController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var cart = GetCart();
            if (cart.Count == 0)
            {
                return View(new CartViewModel());
            }

            var bookIds = cart.Select(c => c.BookId).ToList();
            var books = await _db.Books
                .Include(b => b.Category)
                .Where(b => bookIds.Contains(b.Id))
                .ToListAsync();

            var viewModel = new CartViewModel
            {
                Items = books.Select(book => new CartItemViewModel
                {
                    Book = book,
                    IsAvailable = book.Stock > 0,
                    StatusMessage = book.Stock > 0 
                        ? $"Dostępna ({book.Stock} szt.)" 
                        : "Niedostępna - zostaniesz dodany do kolejki"
                }).ToList()
            };

            return View(viewModel);
        }

        [HttpGet]
        public IActionResult GetCartCount()
        {
            var cart = GetCart();
            return Json(new { count = cart.Count });
        }

        [HttpPost]
        public async Task<IActionResult> Add(int bookId)
        {
            var cart = GetCart();
            
            // Sprawdź czy książka już jest w koszyku
            if (cart.Any(c => c.BookId == bookId))
            {
                TempData["Info"] = "Ta książka jest już w koszyku.";
                return RedirectToAction("Index", "Books");
            }

            var book = await _db.Books.FindAsync(bookId);
            if (book == null)
            {
                TempData["Error"] = "Książka nie została znaleziona.";
                return RedirectToAction("Index", "Books");
            }

            // Sprawdź czy użytkownik już ma tę książkę wypożyczoną lub w kolejce
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var existingRental = await _db.Rentals
                .FirstOrDefaultAsync(r => r.BookId == bookId && 
                                         r.ApplicationUserId == userId &&
                                         (r.State == RentalState.Rented || r.State == RentalState.WaitingPickup));
            
            if (existingRental != null)
            {
                TempData["Error"] = "Masz już tę książkę wypożyczoną lub oczekującą na odbiór.";
                return RedirectToAction("Index", "Books");
            }

            var existingQueue = await _db.QueueEntries
                .FirstOrDefaultAsync(q => q.BookId == bookId && q.ApplicationUserId == userId);
            
            if (existingQueue != null)
            {
                TempData["Error"] = "Jesteś już w kolejce do tej książki.";
                return RedirectToAction("Index", "Books");
            }

            cart.Add(new CartItem { BookId = bookId, BookTitle = book.Title });
            SaveCart(cart);
            
            var statusMsg = book.Stock > 0 
                ? $"Książka '{book.Title}' została dodana do koszyka. Dostępna ({book.Stock} szt.)."
                : $"Książka '{book.Title}' została dodana do koszyka. Niedostępna - zostaniesz dodany do kolejki.";
            
            TempData["Success"] = statusMsg;
            return RedirectToAction("Index", "Books");
        }

        [HttpPost]
        public IActionResult Remove(int id)
        {
            var cart = GetCart();
            cart.RemoveAll(c => c.BookId == id);
            SaveCart(cart);
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var cart = GetCart();

            if (cart.Count == 0)
            {
                TempData["Error"] = "Koszyk jest pusty.";
                return RedirectToAction("Index");
            }

            // Sprawdź limity
            var settings = await GetSettingsAsync();
            var maxBooks = int.Parse(settings["MaxBooksPerUser"]);
            var maxWaiting = int.Parse(settings["MaxWaitingBooks"]);

            var userRentals = await _db.Rentals
                .Where(r => r.ApplicationUserId == userId)
                .ToListAsync();

            var rentedCount = userRentals.Count(r => r.State == RentalState.Rented);
            var waitingCount = userRentals.Count(r => r.State == RentalState.WaitingPickup);

            if (rentedCount + cart.Count > maxBooks)
            {
                TempData["Error"] = $"Przekroczono limit wypożyczonych książek ({maxBooks}).";
                return RedirectToAction("Index");
            }

            if (waitingCount + cart.Count > maxWaiting)
            {
                TempData["Error"] = $"Przekroczono limit książek oczekujących na odbiór ({maxWaiting}).";
                return RedirectToAction("Index");
            }

            // Sprawdź czy użytkownik ma nieopłacone kary
            var hasUnpaidFines = userRentals.Any(r => r.FineAmount.HasValue && r.FineAmount.Value > 0);
            if (hasUnpaidFines)
            {
                TempData["Error"] = "Masz nieopłacone kary. Nie możesz wypożyczać książek.";
                return RedirectToAction("Index");
            }

            // Utwórz wypożyczenia
            var pickupLimitDays = int.Parse(settings["PickupTimeLimitDays"]);
            foreach (var item in cart)
            {
                var book = await _db.Books.FindAsync(item.BookId);
                if (book == null) continue;

                if (book.Stock > 0)
                {
                    // Książka dostępna - utwórz wypożyczenie
                    var rental = new Rental
                    {
                        BookId = item.BookId,
                        ApplicationUserId = userId,
                        RequestedAt = DateTime.Now,
                        State = RentalState.WaitingPickup,
                        PickupBy = DateTime.Now.AddDays(pickupLimitDays)
                    };
                    _db.Rentals.Add(rental);
                    book.Stock--;
                }
                else
                {
                    // Książka niedostępna - dodaj do kolejki
                    var queueEntry = new QueueEntry
                    {
                        BookId = item.BookId,
                        ApplicationUserId = userId,
                        EnqueuedAt = DateTime.Now
                    };
                    _db.QueueEntries.Add(queueEntry);
                }
            }

            await _db.SaveChangesAsync();
            ClearCart();
            TempData["Success"] = "Wypożyczenie zostało złożone.";
            return RedirectToAction("MyRentals", "Account");
        }

        private List<CartItem> GetCart()
        {
            var cartJson = HttpContext.Session.GetString(CartSessionKey);
            if (string.IsNullOrEmpty(cartJson))
                return new List<CartItem>();

            return JsonSerializer.Deserialize<List<CartItem>>(cartJson) ?? new List<CartItem>();
        }

        private void SaveCart(List<CartItem> cart)
        {
            var cartJson = JsonSerializer.Serialize(cart);
            HttpContext.Session.SetString(CartSessionKey, cartJson);
        }

        private void ClearCart()
        {
            HttpContext.Session.Remove(CartSessionKey);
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
