using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Admin
{
    [Authorize(Roles = "Administrator,Employee")]
    public class AdminController : Controller
    {
        private readonly LibraryDbContext _db;

        public AdminController(LibraryDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var stats = new AdminDashboardViewModel
            {
                TotalBooks = await _db.Books.CountAsync(),
                TotalUsers = await _db.Users.CountAsync(),
                TotalRentals = await _db.Rentals.CountAsync(),
                PendingApprovals = await _db.Users.CountAsync(u => !u.IsApproved),
                ActiveRentals = await _db.Rentals.CountAsync(r => r.State == RentalState.Rented),
                WaitingPickup = await _db.Rentals.CountAsync(r => r.State == RentalState.WaitingPickup),
                OverdueRentals = await _db.Rentals.CountAsync(r => r.State == RentalState.Rented && r.DueAt.HasValue && r.DueAt.Value < DateTime.Now),
                IsAdministrator = User.IsInRole("Administrator")
            };

            return View(stats);
        }
    }

    public class AdminDashboardViewModel
    {
        public int TotalBooks { get; set; }
        public int TotalUsers { get; set; }
        public int TotalRentals { get; set; }
        public int PendingApprovals { get; set; }
        public int ActiveRentals { get; set; }
        public int WaitingPickup { get; set; }
        public int OverdueRentals { get; set; }
        public bool IsAdministrator { get; set; }
    }
}

