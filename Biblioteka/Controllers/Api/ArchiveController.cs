using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Biblioteka.Controllers.Api
{
    /// <summary>
    /// Kontroler API do przeglądania archiwum wypożyczeń
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ArchiveController : ControllerBase
    {
        private readonly LibraryDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public ArchiveController(LibraryDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        /// <summary>
        /// Pobiera archiwum wypożyczeń czytelnika (własne wypożyczenia)
        /// </summary>
        [HttpGet("my-rentals")]
        public async Task<IActionResult> GetMyRentals(
            [FromQuery] RentalState? state = null,
            [FromQuery] bool? includeCompleted = true,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Unauthorized();

            var query = _db.Rentals
                .Include(r => r.Book)
                    .ThenInclude(b => b.Category)
                .Where(r => r.ApplicationUserId == user.Id)
                .AsQueryable();

            // Filtrowanie po stanie
            if (state.HasValue)
            {
                query = query.Where(r => r.State == state.Value);
            }
            else if (includeCompleted == true)
            {
                // Jeśli includeCompleted = true, pokaż wszystkie (w tym zakończone)
                // Dla archiwum możemy pokazać wszystkie, ale możemy też filtrować tylko aktywne
            }

            var totalCount = await query.CountAsync();

            var rentals = await query
                .OrderByDescending(r => r.RequestedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new
                {
                    r.Id,
                    r.State,
                    r.RequestedAt,
                    r.PickupBy,
                    r.RentedAt,
                    r.DueAt,
                    r.ReturnedAt,
                    r.FineAmount,
                    Book = new
                    {
                        r.Book.Id,
                        r.Book.Title,
                        r.Book.Author,
                        r.Book.ISBN,
                        Category = new
                        {
                            r.Book.Category.Id,
                            r.Book.Category.Name
                        }
                    }
                })
                .ToListAsync();

            return Ok(new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = rentals
            });
        }

        /// <summary>
        /// Pobiera archiwum wypożyczeń konkretnego czytelnika (dla pracowników)
        /// </summary>
        [HttpGet("user/{userId}")]
        [Authorize(Roles = "Employee,Admin")]
        public async Task<IActionResult> GetUserRentals(
            string userId,
            [FromQuery] RentalState? state = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var query = _db.Rentals
                .Include(r => r.Book)
                    .ThenInclude(b => b.Category)
                .Include(r => r.ApplicationUser)
                .Where(r => r.ApplicationUserId == userId)
                .AsQueryable();

            if (state.HasValue)
                query = query.Where(r => r.State == state.Value);

            var totalCount = await query.CountAsync();

            var rentals = await query
                .OrderByDescending(r => r.RequestedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new
                {
                    r.Id,
                    r.State,
                    r.RequestedAt,
                    r.PickupBy,
                    r.RentedAt,
                    r.DueAt,
                    r.FineAmount,
                    Book = new
                    {
                        r.Book.Id,
                        r.Book.Title,
                        r.Book.Author,
                        r.Book.ISBN,
                        Category = new
                        {
                            r.Book.Category.Id,
                            r.Book.Category.Name
                        }
                    },
                    User = new
                    {
                        r.ApplicationUser.Id,
                        r.ApplicationUser.FirstName,
                        r.ApplicationUser.LastName,
                        r.ApplicationUser.Email
                    }
                })
                .ToListAsync();

            return Ok(new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Data = rentals
            });
        }

        /// <summary>
        /// Pobiera statystyki wypożyczeń czytelnika
        /// </summary>
        [HttpGet("my-rentals/stats")]
        public async Task<IActionResult> GetMyRentalStats()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Unauthorized();

            var stats = new
            {
                TotalRentals = await _db.Rentals
                    .Where(r => r.ApplicationUserId == user.Id)
                    .CountAsync(),
                ActiveRentals = await _db.Rentals
                    .Where(r => r.ApplicationUserId == user.Id && r.State == RentalState.Rented)
                    .CountAsync(),
                WaitingPickup = await _db.Rentals
                    .Where(r => r.ApplicationUserId == user.Id && r.State == RentalState.WaitingPickup)
                    .CountAsync(),
                CompletedRentals = await _db.Rentals
                    .Where(r => r.ApplicationUserId == user.Id && r.State == RentalState.InStock)
                    .CountAsync(),
                TotalFines = await _db.Rentals
                    .Where(r => r.ApplicationUserId == user.Id && r.FineAmount.HasValue)
                    .SumAsync(r => r.FineAmount ?? 0)
            };

            return Ok(stats);
        }

        /// <summary>
        /// Pobiera szczegóły wypożyczenia z archiwum
        /// </summary>
        [HttpGet("rental/{id:int}")]
        public async Task<IActionResult> GetRentalDetails(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Unauthorized();

            var rental = await _db.Rentals
                .Include(r => r.Book)
                    .ThenInclude(b => b.Category)
                .Include(r => r.ApplicationUser)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound($"Wypożyczenie o ID {id} nie zostało znalezione.");

            // Sprawdź czy użytkownik ma dostęp (własne wypożyczenie lub pracownik/admin)
            var isEmployee = User.IsInRole("Employee") || User.IsInRole("Admin");
            if (!isEmployee && rental.ApplicationUserId != user.Id)
                return Forbid();

            return Ok(rental);
        }
    }
}

