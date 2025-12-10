using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace Biblioteka.Controllers
{
    public class LanguageController : Controller
    {
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetLanguage(string culture, string returnUrl)
        {
            if (string.IsNullOrEmpty(culture))
                culture = "pl";

            // Waliduj kulturę
            var supportedCultures = new[] { "pl", "en", "de" };
            if (!supportedCultures.Contains(culture))
                culture = "pl";

            // Usuń stare cookie
            Response.Cookies.Delete(CookieRequestCultureProvider.DefaultCookieName);
            
            // Utwórz nowe cookie z poprawną wartością - ustaw zarówno kulturę jak i UI kulturę
            var requestCulture = new RequestCulture(culture, culture);
            var cookieValue = CookieRequestCultureProvider.MakeCookieValue(requestCulture);
            
            var cookieOptions = new CookieOptions 
            { 
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                HttpOnly = false,
                Secure = Request.IsHttps // Użyj HTTPS jeśli dostępne
            };
            
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                cookieValue,
                cookieOptions
            );
            
            // Debug: loguj ustawioną kulturę
            System.Diagnostics.Debug.WriteLine($"LanguageController: Setting culture to {culture}");
            System.Diagnostics.Debug.WriteLine($"LanguageController: Cookie value: {cookieValue}");
            System.Diagnostics.Debug.WriteLine($"LanguageController: Cookie name: {CookieRequestCultureProvider.DefaultCookieName}");

            if (string.IsNullOrEmpty(returnUrl))
                returnUrl = "/";
            
            // Upewnij się, że returnUrl jest lokalny (zapobiega atakom open redirect)
            if (!Url.IsLocalUrl(returnUrl))
                returnUrl = "/";

            return LocalRedirect(returnUrl);
        }
    }
}

