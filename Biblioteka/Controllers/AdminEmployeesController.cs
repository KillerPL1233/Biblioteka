using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Biblioteka.Models;
using System.Threading.Tasks;
using System.Linq;

namespace Biblioteka.Controllers
{
    [Route("admin/employees")]
    public class AdminEmployeesController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminEmployeesController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var users = _userManager.Users.ToList();
            var employees = new List<ApplicationUser>();

            foreach (var user in users)
            {
                if (await _userManager.IsInRoleAsync(user, "Employee"))
                    employees.Add(user);
            }

            return View(employees);
        }



        [HttpGet("create")]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost("create")]
        public async Task<IActionResult> Create(ApplicationUser model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _userManager.CreateAsync(model, "DefaultPassword123!");
            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(model, "Employee");
                return RedirectToAction("Index");
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        [HttpPost("delete/{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null)
                await _userManager.DeleteAsync(user);

            return RedirectToAction("Index");
        }
    }
}
