using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.ViewModels.Home;
using Microsoft.AspNetCore.Authorization;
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
            var messages = await LoadActiveMessagesAsync();

            var newBooks = await _db.Books
                .Include(b => b.Category)
                .OrderByDescending(b => b.Id)
                .Take(5)
                .ToListAsync();

            ViewBag.Messages = messages;
            ViewBag.NewBooks = newBooks;
            ViewBag.AnnouncementModel = new CreateAnnouncementViewModel();

            return View();
        }

        [Authorize(Roles = "Administrator,Employee")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddAnnouncement(CreateAnnouncementViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateHomeViewBags();
                ViewBag.AnnouncementModel = model;
                return View("Index");
            }

            var message = new Message
            {
                Title = model.Title,
                Content = model.Content,
                CreatedAt = DateTime.Now,
                IsActive = model.IsActive,
                DisplayOrder = 0
            };

            try
            {
                _db.Messages.Add(message);
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException dbEx) when (dbEx.InnerException is Microsoft.Data.SqlClient.SqlException sqlEx && sqlEx.Number == 208)
            {
                TempData["Error"] = "Tabela Messages nie istnieje. Uruchom migracje bazy danych.";
                return RedirectToAction("Index");
            }
            catch (Exception)
            {
                TempData["Error"] = "Nie udało się zapisać komunikatu.";
                return RedirectToAction("Index");
            }

            TempData["Success"] = "Komunikat został opublikowany.";
            return RedirectToAction("Index");
        }

        private async Task PopulateHomeViewBags()
        {
            ViewBag.Messages = await LoadActiveMessagesAsync();

            ViewBag.NewBooks = await _db.Books
                .Include(b => b.Category)
                .OrderByDescending(b => b.Id)
                .Take(5)
                .ToListAsync();
        }

        private async Task<List<Message>> LoadActiveMessagesAsync()
        {
            try
            {
                return await _db.Messages
                    .Where(m => m.IsActive &&
                                (m.ExpiresAt == null || m.ExpiresAt > DateTime.Now))
                    .OrderBy(m => m.DisplayOrder)
                    .ThenByDescending(m => m.CreatedAt)
                    .ToListAsync();
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208)
            {
                return new List<Message>();
            }
            catch (Exception)
            {
                return new List<Message>();
            }
        }
    }
}
