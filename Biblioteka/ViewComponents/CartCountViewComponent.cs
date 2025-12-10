using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace Biblioteka.ViewComponents
{
    public class CartCountViewComponent : ViewComponent
    {
        public IViewComponentResult Invoke()
        {
            var cartJson = HttpContext.Session.GetString("Cart");
            int count = 0;
            
            if (!string.IsNullOrEmpty(cartJson))
            {
                var cart = JsonSerializer.Deserialize<List<Biblioteka.Models.CartItem>>(cartJson);
                count = cart?.Count ?? 0;
            }

            return View(count);
        }
    }
}

