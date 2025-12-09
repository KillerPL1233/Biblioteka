using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace Biblioteka.Controllers
{
    [Authorize(Roles = "Administrator,Employee")]
    [Route("employee/admin")]
    public class EmployeeHomeController : Controller
    {
        private readonly LibraryDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public EmployeeHomeController(LibraryDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // Dashboard pracownika
        [HttpGet("")]
        public IActionResult Index()
        {
            // Views/EmployeeHome/Admin/Index.cshtml
            return View("Admin/Index");
        }

        // Lista czytelników
        [HttpGet("users")]
        public async Task<IActionResult> Users()
        {
            var readers = await _userManager.GetUsersInRoleAsync("Reader");
            // Views/EmployeeHome/Admin/Users.cshtml
            return View("Admin/Users", readers);
        }

        // Usuń czytelnika
        [HttpPost("users/delete/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Contains("Administrator") || roles.Contains("Employee"))
                return BadRequest("Nie można usunąć użytkownika z rolą Administrator lub Employee.");

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                TempData["Error"] = "Nie udało się usunąć użytkownika.";
            }
            return RedirectToAction("Users");
        }

        // Lista wypożyczeń
        [HttpGet("rentals")]
        public async Task<IActionResult> Rentals()
        {
            var rentals = await _db.Rentals
                .Include(r => r.Book)
                .Include(r => r.ApplicationUser)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            // Views/EmployeeHome/Admin/Rentals.cshtml
            return View("Admin/Rentals", rentals);
        }
    }
}
