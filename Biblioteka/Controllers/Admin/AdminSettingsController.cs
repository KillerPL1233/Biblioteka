using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator")]
    public class AdminSettingsController : Controller
    {
        private readonly LibraryDbContext _db;

        public AdminSettingsController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                var settings = await _db.SystemSettings.ToListAsync();
                return View(settings);
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                TempData["Error"] = "Tabela SystemSettings nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                return View(new List<SystemSettings>());
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateSettings(Dictionary<string, string> settings)
        {
            try
            {
                foreach (var kvp in settings)
                {
                    var setting = await _db.SystemSettings.FirstOrDefaultAsync(s => s.Key == kvp.Key);
                    if (setting != null)
                    {
                        setting.Value = kvp.Value;
                    }
                }

                await _db.SaveChangesAsync();
                TempData["Success"] = "Ustawienia zostały zaktualizowane.";
                return RedirectToAction("Index");
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                TempData["Error"] = "Tabela SystemSettings nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.";
                return RedirectToAction("Index");
            }
        }
    }
}

