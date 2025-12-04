using Biblioteka.Models;

namespace Biblioteka.ViewModels.Cart
{
    public class CartItemViewModel
    {
        public Book Book { get; init; } = default!;
        public int Quantity { get; init; }
    }
}

