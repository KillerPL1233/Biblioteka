using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator")]
    public class AdminMessagesController : Controller
    {
        private readonly LibraryDbContext _db;

        public AdminMessagesController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var messages = await _db.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ToListAsync();
                return View(messages);
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                TempData["Error"] = "Tabela Messages nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                return View(new List<Message>());
            }
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Message message)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    message.CreatedAt = DateTime.Now;
                    _db.Messages.Add(message);
                    await _db.SaveChangesAsync();
                    return RedirectToAction("Index");
                }
                catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
                {
                    TempData["Error"] = "Tabela Messages nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                    return View(message);
                }
            }
            return View(message);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                var message = await _db.Messages.FindAsync(id);
                if (message == null)
                    return NotFound();
                return View(message);
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                TempData["Error"] = "Tabela Messages nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Message message)
        {
            if (id != message.Id)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _db.Entry(message).State = EntityState.Modified;
                    await _db.SaveChangesAsync();
                    return RedirectToAction("Index");
                }
                catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
                {
                    TempData["Error"] = "Tabela Messages nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                    return View(message);
                }
            }
            return View(message);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var message = await _db.Messages.FindAsync(id);
                if (message == null)
                    return NotFound();

                _db.Messages.Remove(message);
                await _db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                TempData["Error"] = "Tabela Messages nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                return RedirectToAction("Index");
            }
        }
    }
}

