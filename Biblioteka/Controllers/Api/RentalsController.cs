using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Biblioteka.Controllers.Api
{
    /// <summary>
    /// Kontroler API do zarządzania wypożyczeniami (dla pracowników)
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Employee,Admin")]
    public class RentalsController : ControllerBase
    {
        private readonly LibraryDbContext _db;
        private readonly RentalService _rentalService;

        public RentalsController(LibraryDbContext db, RentalService rentalService)
        {
            _db = db;
            _rentalService = rentalService;
        }

        /// <summary>
        /// Pobiera wszystkie wypożyczenia (z filtrowaniem)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] RentalState? state = null,
            [FromQuery] string? userId = null,
            [FromQuery] int? bookId = null)
        {
            var query = _db.Rentals
                .Include(r => r.Book)
                    .ThenInclude(b => b.Category)
                .Include(r => r.ApplicationUser)
                .AsQueryable();

            if (state.HasValue)
                query = query.Where(r => r.State == state.Value);

            if (!string.IsNullOrEmpty(userId))
                query = query.Where(r => r.ApplicationUserId == userId);

            if (bookId.HasValue)
                query = query.Where(r => r.BookId == bookId.Value);

            var rentals = await query
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return Ok(rentals);
        }

        /// <summary>
        /// Pobiera szczegóły wypożyczenia
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                    .ThenInclude(b => b.Category)
                .Include(r => r.ApplicationUser)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound($"Wypożyczenie o ID {id} nie zostało znalezione.");

            return Ok(rental);
        }

        /// <summary>
        /// Tworzy nowe wypożyczenie (pracownik tworzy wypożyczenie dla użytkownika)
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateRentalRequest request)
        {
            // Sprawdź czy książka istnieje
            var book = await _db.Books.FindAsync(request.BookId);
            if (book == null)
                return NotFound($"Książka o ID {request.BookId} nie została znaleziona.");

            // Sprawdź czy użytkownik istnieje
            var user = await _db.Users.FindAsync(request.UserId);
            if (user == null)
                return NotFound($"Użytkownik o ID {request.UserId} nie został znaleziony.");

            // Sprawdź limity
            var (canRent, errorMessage) = await _rentalService.CheckRentalLimits(request.UserId);
            if (!canRent)
                return BadRequest(errorMessage);

            // Sprawdź dostępność książki
            if (book.Stock <= 0)
                return BadRequest("Brak dostępnych egzemplarzy książki w magazynie.");

            var rental = new Rental
            {
                BookId = request.BookId,
                ApplicationUserId = request.UserId,
                RequestedAt = DateTime.UtcNow,
                State = request.InitialState ?? RentalState.WaitingPickup
            };

            // Ustaw daty w zależności od stanu początkowego
            if (rental.State == RentalState.WaitingPickup)
            {
                rental.PickupBy = DateTime.UtcNow.AddDays(7);
            }
            else if (rental.State == RentalState.Rented)
            {
                rental.RentedAt = DateTime.UtcNow;
                rental.DueAt = DateTime.UtcNow.AddDays(30);
            }

            _db.Rentals.Add(rental);
            
            // Aktualizuj stan magazynowy
            await _rentalService.UpdateBookStockOnStateChange(
                rental.BookId, 
                RentalState.InStock, 
                rental.State);

            await _db.SaveChangesAsync();

            // Załaduj relacje
            await _db.Entry(rental)
                .Reference(r => r.Book)
                .LoadAsync();
            await _db.Entry(rental)
                .Reference(r => r.ApplicationUser)
                .LoadAsync();

            return CreatedAtAction(nameof(Get), new { id = rental.Id }, rental);
        }

        /// <summary>
        /// Zmienia stan wypożyczenia (pracownik)
        /// </summary>
        [HttpPatch("{id:int}/state")]
        public async Task<IActionResult> ChangeState(int id, [FromBody] ChangeStateRequest request)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var rental = await _rentalService.ChangeRentalStateAsync(id, request.NewState, userId);
                
                // Załaduj relacje
                await _db.Entry(rental)
                    .Reference(r => r.Book)
                    .LoadAsync();
                await _db.Entry(rental)
                    .Reference(r => r.ApplicationUser)
                    .LoadAsync();

                return Ok(rental);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>
        /// Aktualizuje wypożyczenie (np. daty, kary)
        /// </summary>
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateRentalRequest request)
        {
            var rental = await _db.Rentals.FindAsync(id);
            if (rental == null)
                return NotFound($"Wypożyczenie o ID {id} nie zostało znalezione.");

            if (request.DueAt.HasValue)
                rental.DueAt = request.DueAt.Value;

            if (request.FineAmount.HasValue)
                rental.FineAmount = request.FineAmount.Value;

            if (request.PickupBy.HasValue)
                rental.PickupBy = request.PickupBy.Value;

            await _db.SaveChangesAsync();

            // Załaduj relacje
            await _db.Entry(rental)
                .Reference(r => r.Book)
                .LoadAsync();
            await _db.Entry(rental)
                .Reference(r => r.ApplicationUser)
                .LoadAsync();

            return Ok(rental);
        }

        /// <summary>
        /// Usuwa wypożyczenie (tylko jeśli jest w stanie InStock)
        /// </summary>
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound($"Wypożyczenie o ID {id} nie zostało znalezione.");

            if (rental.State != RentalState.InStock)
                return BadRequest("Nie można usunąć wypożyczenia, które nie jest w stanie 'W magazynie'.");

            var oldState = rental.State;
            _db.Rentals.Remove(rental);

            // Przywróć stan magazynowy
            await _rentalService.UpdateBookStockOnStateChange(
                rental.BookId,
                oldState,
                RentalState.InStock);

            await _db.SaveChangesAsync();
            return NoContent();
        }
    }

    // DTOs
    public class CreateRentalRequest
    {
        public int BookId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public RentalState? InitialState { get; set; }
    }

    public class ChangeStateRequest
    {
        public RentalState NewState { get; set; }
    }

    public class UpdateRentalRequest
    {
        public DateTime? DueAt { get; set; }
        public decimal? FineAmount { get; set; }
        public DateTime? PickupBy { get; set; }
    }
}

