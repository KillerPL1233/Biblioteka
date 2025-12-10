using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Home
{
    public class HomeController : Controller
    {
        private readonly LibraryDbContext _db;

        public HomeController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            // Pobierz aktywne wiadomości (tylko jeśli tabela istnieje)
            List<Message> messages = new List<Message>();
            try
            {
                messages = await _db.Messages
                    .Where(m => m.IsActive && 
                               (m.ExpiresAt == null || m.ExpiresAt > DateTime.Now))
                    .OrderBy(m => m.DisplayOrder)
                    .ThenByDescending(m => m.CreatedAt)
                    .ToListAsync();
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                // Tabela Messages nie istnieje - prawdopodobnie migracje nie zostały zastosowane
                // Kontynuuj bez wiadomości
            }
            catch (Exception)
            {
                // Inny błąd - kontynuuj bez wiadomości
            }

            // Pobierz nowości (ostatnio dodane książki)
            var newBooks = await _db.Books
                .Include(b => b.Category)
                .OrderByDescending(b => b.Id)
                .Take(5)
                .ToListAsync();

            ViewBag.Messages = messages;
            ViewBag.NewBooks = newBooks;

            return View();
        }
    }
}
