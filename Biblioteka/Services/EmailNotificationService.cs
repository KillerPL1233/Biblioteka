using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Services
{
    public interface IEmailNotificationService
    {
        Task SendOverdueRemindersAsync();
        Task SendPickupRemindersAsync();
        Task ProcessOverdueFinesAsync();
    }

    public class EmailNotificationService : IEmailNotificationService
    {
        private readonly LibraryDbContext _db;
        private readonly IEmailService _emailService;
        private readonly ILogger<EmailNotificationService> _logger;

        public EmailNotificationService(
            LibraryDbContext db,
            IEmailService emailService,
            ILogger<EmailNotificationService> logger)
        {
            _db = db;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task SendOverdueRemindersAsync()
        {
            var settings = await GetSettingsAsync();
            var rentalPeriodDays = int.Parse(settings["RentalPeriodDays"]);

            var overdueRentals = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .Where(r => r.State == RentalState.Rented &&
                            r.DueAt.HasValue &&
                            r.DueAt.Value < DateTime.Now)
                .ToListAsync();

            foreach (var rental in overdueRentals)
            {
                var daysOverdue = (DateTime.Now - rental.DueAt.Value).Days;
                var finePerDay = decimal.Parse(settings["FinePerDay"], System.Globalization.CultureInfo.InvariantCulture);
                var fineAmount = daysOverdue * finePerDay;

                if (!rental.FineAmount.HasValue || rental.FineAmount.Value != fineAmount)
                {
                    rental.FineAmount = fineAmount;
                }

                await _emailService.SendEmailAsync(
                    rental.ApplicationUser.Email,
                    "Przypomnienie o zwrocie książki - Biblioteka",
                    $"Dzień dobry {rental.ApplicationUser.FirstName},<br/><br/>" +
                    $"Przypominamy, że książka '{rental.Book.Title}' była wypożyczona do {rental.DueAt.Value:yyyy-MM-dd} " +
                    $"i powinna zostać zwrócona.<br/>" +
                    $"Obecna kara za przetrzymywanie: {fineAmount:C}<br/><br/>" +
                    $"Prosimy o zwrot książki jak najszybciej.");

                _logger.LogInformation($"Sent overdue reminder to {rental.ApplicationUser.Email} for book {rental.Book.Title}");
            }

            await _db.SaveChangesAsync();
        }

        public async Task SendPickupRemindersAsync()
        {
            var settings = await GetSettingsAsync();
            var reminderDays = int.Parse(settings["ReminderDaysBeforePickup"]);
            var reminderDate = DateTime.Now.AddDays(reminderDays);

            var rentalsToRemind = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .Where(r => r.State == RentalState.WaitingPickup &&
                            r.PickupBy.HasValue &&
                            r.PickupBy.Value.Date == reminderDate.Date)
                .ToListAsync();

            foreach (var rental in rentalsToRemind)
            {
                await _emailService.SendEmailAsync(
                    rental.ApplicationUser.Email,
                    "Przypomnienie o odbiorze książki - Biblioteka",
                    $"Dzień dobry {rental.ApplicationUser.FirstName},<br/><br/>" +
                    $"Przypominamy, że książka '{rental.Book.Title}' czeka na odbiór.<br/>" +
                    $"Termin odbioru: {rental.PickupBy.Value:yyyy-MM-dd}<br/><br/>" +
                    $"Prosimy o odbiór książki w wyznaczonym terminie.");

                _logger.LogInformation($"Sent pickup reminder to {rental.ApplicationUser.Email} for book {rental.Book.Title}");
            }
        }

        public async Task ProcessOverdueFinesAsync()
        {
            var settings = await GetSettingsAsync();
            var rentalPeriodDays = int.Parse(settings["RentalPeriodDays"]);
            var finePerDay = decimal.Parse(settings["FinePerDay"], System.Globalization.CultureInfo.InvariantCulture);

            var overdueRentals = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .Where(r => r.State == RentalState.Rented &&
                            r.DueAt.HasValue &&
                            r.DueAt.Value < DateTime.Now)
                .ToListAsync();

            foreach (var rental in overdueRentals)
            {
                var daysOverdue = (DateTime.Now - rental.DueAt.Value).Days;
                var fineAmount = daysOverdue * finePerDay;

                if (!rental.FineAmount.HasValue || rental.FineAmount.Value != fineAmount)
                {
                    rental.FineAmount = fineAmount;
                }
            }

            await _db.SaveChangesAsync();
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

