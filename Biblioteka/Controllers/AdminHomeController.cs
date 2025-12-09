using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Biblioteka.Controllers
{
    [Authorize(Roles = "Administrator")]
    public class AdminHomeController : Controller
    {
        public IActionResult Index()
        {
            // tutaj możesz dodać statystyki: liczba książek, wypożyczeń itp.
            return View(); // utwórz Views/AdminHome/Index.cshtml
        }
    }
}
