using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.Services.Cart;
using Biblioteka.ViewModels.Cart;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;

namespace Biblioteka.ViewControllers.Cart
{
    public class CartController : Controller
    {
        private readonly LibraryDbContext _db;
        private readonly ICartService _cartService;

        public CartController(LibraryDbContext db, ICartService cartService)
        {
            _db = db;
            _cartService = cartService;
        }

        public async Task<IActionResult> Index()
        {
            var items = await _cartService.GetItemsAsync();
            var bookIds = items.Keys.ToList();
            var books = await _db.Books
                .Where(b => bookIds.Contains(b.Id))
                .Include(b => b.Category)
                .ToListAsync();

            var viewModel = books
                .Select(book => new CartItemViewModel
                {
                    Book = book,
                    Quantity = items.TryGetValue(book.Id, out var quantity) ? quantity : 0
                })
                .Where(vm => vm.Quantity > 0)
                .OrderBy(vm => vm.Book.Title)
                .ToList();

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book == null)
            {
                return NotFound();
            }

            if (book.Stock <= 0)
            {
                TempData["CartError"] = "Brak dostępnych egzemplarzy tej książki.";
                return RedirectToAction("Index", "Books");
            }

            var items = await _cartService.GetItemsAsync();
            var currentQuantity = items.TryGetValue(id, out var quantity) ? quantity : 0;
            if (currentQuantity >= book.Stock)
            {
                TempData["CartError"] = $"Nie możesz dodać więcej egzemplarzy \"{book.Title}\" niż dostępne ({book.Stock}).";
                return RedirectToAction("Index", "Books");
            }

            await _cartService.AddAsync(id);
            TempData["CartMessage"] = "Dodano książkę do koszyka.";
            return RedirectToAction("Index", "Books");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int id)
        {
            await _cartService.RemoveAsync(id);
            TempData["CartMessage"] = "Usunięto książkę z koszyka.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int id, int quantity)
        {
            var book = await _db.Books.FindAsync(id);
            if (book == null)
            {
                return NotFound();
            }

            if (quantity < 0)
            {
                quantity = 0;
            }

            if (quantity > book.Stock)
            {
                TempData["CartError"] = $"Nie możesz ustawić liczby egzemplarzy \"{book.Title}\" większej niż dostępne ({book.Stock}).";
                return RedirectToAction(nameof(Index));
            }

            await _cartService.SetQuantityAsync(id, quantity);

            TempData["CartMessage"] = quantity > 0
                ? $"Zmieniono liczbę egzemplarzy \"{book.Title}\" na {quantity}."
                : $"Usunięto książkę \"{book.Title}\" z koszyka.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Confirm()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var cartItems = await _cartService.GetItemsAsync();
            if (!cartItems.Any())
            {
                TempData["CartError"] = "Koszyk jest pusty.";
                return RedirectToAction(nameof(Index));
            }

            var targetIds = cartItems.Keys.ToList();
            var books = await _db.Books
                .Where(b => targetIds.Contains(b.Id))
                .ToListAsync();

            if (!books.Any())
            {
                TempData["CartError"] = "Wybrane książki nie są dostępne.";
                await _cartService.ClearAsync();
                return RedirectToAction(nameof(Index));
            }

            foreach (var book in books)
            {
                var requestedQuantity = cartItems[book.Id];
                if (book.Stock < requestedQuantity)
                {
                    TempData["CartError"] = $"Brakuje egzemplarzy książki \"{book.Title}\" (dostępne: {book.Stock}, w koszyku: {requestedQuantity}).";
                    return RedirectToAction(nameof(Index));
                }
            }

            foreach (var book in books)
            {
                var quantity = cartItems[book.Id];
                book.Stock -= quantity;

                for (var i = 0; i < quantity; i++)
                {
                    _db.Rentals.Add(new Rental
                    {
                        BookId = book.Id,
                        ApplicationUserId = userId,
                        RequestedAt = DateTime.UtcNow,
                        State = RentalState.WaitingPickup
                    });
                }
            }

            await _db.SaveChangesAsync();
            await _cartService.ClearAsync();

            TempData["CartMessage"] = "Zamówienie zostało przyjęte. Oczekuj na powiadomienie o odbiorze.";
            return RedirectToAction("Index", "Books");
        }
    }
}
