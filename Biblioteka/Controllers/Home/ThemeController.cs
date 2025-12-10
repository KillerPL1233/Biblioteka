using Microsoft.AspNetCore.Mvc;

namespace Biblioteka.Controllers
{
    public class ThemeController : Controller
    {
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetTheme(string theme)
        {
            if (theme == "light" || theme == "dark" || theme == "blue")
            {
                Response.Cookies.Append("Theme", theme, new CookieOptions
                {
                    Expires = DateTimeOffset.Now.AddYears(1),
                    HttpOnly = false,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax
                });
            }
            var returnUrl = Request.Headers["Referer"].ToString();
            if (string.IsNullOrEmpty(returnUrl) || !Url.IsLocalUrl(returnUrl))
                returnUrl = "/";
            return Redirect(returnUrl);
        }
    }
}

