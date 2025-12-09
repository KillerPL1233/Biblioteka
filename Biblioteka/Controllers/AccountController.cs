using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Biblioteka.Models;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    // ================================
    //      QUICK LOGIN
    // ================================
    [HttpGet("Account/QuickLogin/{role}")]
    public async Task<IActionResult> QuickLogin(string role)
    {
        if (string.IsNullOrWhiteSpace(role))
            return BadRequest("Brak roli");

        string roleName = "";
        string email = "";

        switch (role.ToLower())
        {
            case "admin":
                roleName = "Administrator";
                email = "admin@library.local";
                break;

            case "employee":
                roleName = "Employee";
                email = "employee@library.local";
                break;

            default:
                return NotFound("Nieznana rola");
        }

        // 1. Upewnij się, że rola istnieje
        if (!await _roleManager.RoleExistsAsync(roleName))
            await _roleManager.CreateAsync(new IdentityRole(roleName));

        // 2. Pobierz użytkownika
        var user = await _userManager.FindByEmailAsync(email);

        // 3. Jeśli nie istnieje — utwórz
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = role.ToLower(),
                Email = email,
                EmailConfirmed = true,
                FirstName = roleName,
                LastName = "User"
            };

            var result = await _userManager.CreateAsync(user, "Test!234");
            if (!result.Succeeded)
                return BadRequest("Nie udało się stworzyć użytkownika.");
        }

        // 4. Upewnij się, że użytkownik ma poprawną rolę
        if (!await _userManager.IsInRoleAsync(user, roleName))
            await _userManager.AddToRoleAsync(user, roleName);

        // 5. Zaloguj
        await _signInManager.SignInAsync(user, isPersistent: false);

        // 6. Przekierowanie
        if (role == "admin")
            return RedirectToAction("Index", "AdminHome");

        if (role == "employee")
            return RedirectToAction("Index", "EmployeeHome");

        return RedirectToAction("Index", "Home");
    }


    // ================================
    //      ACCESS DENIED
    // ================================
    [HttpGet("Account/AccessDenied")]
    public IActionResult AccessDenied(string returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }
}
