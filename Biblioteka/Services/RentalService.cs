using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Services
{
    /// <summary>
    /// Serwis obsługujący logikę wypożyczeń i automatyczne aktualizacje stanów magazynowych
    /// </summary>
    public class RentalService
    {
        private readonly LibraryDbContext _db;

        public RentalService(LibraryDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Aktualizuje stan magazynowy książki na podstawie zmian stanu wypożyczenia
        /// </summary>
        public async Task UpdateBookStockOnStateChange(int bookId, RentalState oldState, RentalState newState)
        {
            var book = await _db.Books.FindAsync(bookId);
            if (book == null)
                throw new InvalidOperationException($"Książka o ID {bookId} nie została znaleziona.");

            // Cofnij efekt starego stanu
            if (oldState == RentalState.WaitingPickup || oldState == RentalState.Rented)
            {
                book.Stock++;
            }

            // Zastosuj efekt nowego stanu
            if (newState == RentalState.WaitingPickup || newState == RentalState.Rented)
            {
                if (book.Stock <= 0)
                    throw new InvalidOperationException("Brak dostępnych egzemplarzy książki w magazynie.");

                book.Stock--;
            }

            await _db.SaveChangesAsync();
        }

        /// <summary>
        /// Sprawdza czy użytkownik może wypożyczyć więcej książek (zgodnie z limitami)
        /// </summary>
        public async Task<(bool CanRent, string? ErrorMessage)> CheckRentalLimits(string userId)
        {
            var settings = await GetSystemSettingsAsync();
            
            var activeRentals = await _db.Rentals
                .Where(r => r.ApplicationUserId == userId)
                .Where(r => r.State == RentalState.Rented || r.State == RentalState.WaitingPickup)
                .CountAsync();

            var rentedCount = await _db.Rentals
                .Where(r => r.ApplicationUserId == userId && r.State == RentalState.Rented)
                .CountAsync();

            var waitingCount = await _db.Rentals
                .Where(r => r.ApplicationUserId == userId && r.State == RentalState.WaitingPickup)
                .CountAsync();

            // Sprawdź łączny limit
            if (activeRentals >= settings.MaxTotalBooks)
            {
                return (false, $"Osiągnięto łączny limit wypożyczeń ({settings.MaxTotalBooks}). Masz {activeRentals} aktywnych wypożyczeń.");
            }

            // Sprawdź limit wypożyczonych
            if (rentedCount >= settings.MaxRentedBooks)
            {
                return (false, $"Osiągnięto limit wypożyczonych książek ({settings.MaxRentedBooks}). Masz {rentedCount} wypożyczonych książek.");
            }

            // Sprawdź limit oczekujących
            if (waitingCount >= settings.MaxWaitingPickupBooks)
            {
                return (false, $"Osiągnięto limit książek oczekujących na odbiór ({settings.MaxWaitingPickupBooks}). Masz {waitingCount} książek oczekujących.");
            }

            return (true, null);
        }

        /// <summary>
        /// Pobiera ustawienia systemowe (lub tworzy domyślne jeśli nie istnieją)
        /// </summary>
        public async Task<SystemSettings> GetSystemSettingsAsync()
        {
            var settings = await _db.SystemSettings.FirstOrDefaultAsync();
            
            if (settings == null)
            {
                settings = new SystemSettings
                {
                    MaxRentedBooks = 5,
                    MaxWaitingPickupBooks = 3,
                    MaxTotalBooks = 7,
                    UpdatedAt = DateTime.UtcNow
                };
                _db.SystemSettings.Add(settings);
                await _db.SaveChangesAsync();
            }

            return settings;
        }

        /// <summary>
        /// Aktualizuje ustawienia systemowe
        /// </summary>
        public async Task<SystemSettings> UpdateSystemSettingsAsync(int maxRented, int maxWaiting, int maxTotal, string? updatedByUserId = null)
        {
            var settings = await GetSystemSettingsAsync();
            
            settings.MaxRentedBooks = maxRented;
            settings.MaxWaitingPickupBooks = maxWaiting;
            settings.MaxTotalBooks = maxTotal;
            settings.UpdatedAt = DateTime.UtcNow;
            settings.UpdatedByUserId = updatedByUserId;

            await _db.SaveChangesAsync();
            return settings;
        }

        /// <summary>
        /// Zmienia stan wypożyczenia i aktualizuje stan magazynowy
        /// </summary>
        public async Task<Rental> ChangeRentalStateAsync(int rentalId, RentalState newState, string? updatedByUserId = null)
        {
            var rental = await _db.Rentals
                .Include(r => r.Book)
                .FirstOrDefaultAsync(r => r.Id == rentalId);

            if (rental == null)
                throw new InvalidOperationException($"Wypożyczenie o ID {rentalId} nie zostało znalezione.");

            var oldState = rental.State;

            // Aktualizuj daty w zależności od stanu
            switch (newState)
            {
                case RentalState.WaitingPickup:
                    if (rental.PickupBy == null)
                        rental.PickupBy = DateTime.UtcNow.AddDays(7); // 7 dni na odbiór
                    break;
                case RentalState.Rented:
                    if (rental.RentedAt == null)
                        rental.RentedAt = DateTime.UtcNow;
                    if (rental.DueAt == null)
                        rental.DueAt = DateTime.UtcNow.AddDays(30); // 30 dni wypożyczenia
                    break;
                case RentalState.InStock:
                    // Zwrot książki - ustaw datę zwrotu
                    if (oldState == RentalState.Rented && rental.ReturnedAt == null)
                        rental.ReturnedAt = DateTime.UtcNow;
                    break;
            }

            rental.State = newState;

            // Aktualizuj stan magazynowy
            await UpdateBookStockOnStateChange(rental.BookId, oldState, newState);

            await _db.SaveChangesAsync();
            return rental;
        }
    }
}

