using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Biblioteka.Controllers.Api
{
    /// <summary>
    /// Kontroler API do zarządzania ustawieniami systemowymi (limity wypożyczeń)
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class SettingsController : ControllerBase
    {
        private readonly RentalService _rentalService;
        private readonly LibraryDbContext _db;

        public SettingsController(RentalService rentalService, LibraryDbContext db)
        {
            _rentalService = rentalService;
            _db = db;
        }

        /// <summary>
        /// Pobiera aktualne ustawienia systemowe
        /// </summary>
        [HttpGet("rental-limits")]
        public async Task<IActionResult> GetRentalLimits()
        {
            var settings = await _rentalService.GetSystemSettingsAsync();
            return Ok(settings);
        }

        /// <summary>
        /// Aktualizuje limity wypożyczeń
        /// </summary>
        [HttpPut("rental-limits")]
        public async Task<IActionResult> UpdateRentalLimits([FromBody] UpdateRentalLimitsRequest request)
        {
            // Walidacja
            if (request.MaxRentedBooks <= 0)
                return BadRequest("Maksymalna liczba wypożyczonych książek musi być większa od 0.");

            if (request.MaxWaitingPickupBooks <= 0)
                return BadRequest("Maksymalna liczba książek oczekujących na odbiór musi być większa od 0.");

            if (request.MaxTotalBooks <= 0)
                return BadRequest("Łączny limit książek musi być większy od 0.");

            if (request.MaxTotalBooks < request.MaxRentedBooks)
                return BadRequest("Łączny limit nie może być mniejszy niż limit wypożyczonych książek.");

            if (request.MaxTotalBooks < request.MaxWaitingPickupBooks)
                return BadRequest("Łączny limit nie może być mniejszy niż limit książek oczekujących na odbiór.");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var settings = await _rentalService.UpdateSystemSettingsAsync(
                request.MaxRentedBooks,
                request.MaxWaitingPickupBooks,
                request.MaxTotalBooks,
                userId);

            return Ok(settings);
        }

        /// <summary>
        /// Resetuje limity do wartości domyślnych
        /// </summary>
        [HttpPost("rental-limits/reset")]
        public async Task<IActionResult> ResetRentalLimits()
        {
            var userId = User.Identity?.Name;
            var settings = await _rentalService.UpdateSystemSettingsAsync(
                maxRented: 5,
                maxWaiting: 3,
                maxTotal: 7,
                updatedByUserId: userId);

            return Ok(settings);
        }
    }

    // DTO
    public class UpdateRentalLimitsRequest
    {
        public int MaxRentedBooks { get; set; }
        public int MaxWaitingPickupBooks { get; set; }
        public int MaxTotalBooks { get; set; }
    }
}

