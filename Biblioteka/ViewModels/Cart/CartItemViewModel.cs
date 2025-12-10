using Biblioteka.Models;

namespace Biblioteka.ViewModels.Cart
{
    public class CartItemViewModel
    {
        public Book Book { get; set; }
        public bool IsAvailable { get; set; }
        public string StatusMessage { get; set; } = string.Empty;
    }

    public class CartViewModel
    {
        public List<CartItemViewModel> Items { get; set; } = new();
        public int TotalItems => Items.Count;
        public int AvailableItems => Items.Count(i => i.IsAvailable);
        public int UnavailableItems => Items.Count(i => !i.IsAvailable);
    }
}

