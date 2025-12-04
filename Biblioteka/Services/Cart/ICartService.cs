using System.Collections.Generic;
using System.Threading.Tasks;

namespace Biblioteka.Services.Cart
{
    public interface ICartService
    {
        Task<IReadOnlyDictionary<int, int>> GetItemsAsync();
        Task AddAsync(int bookId, int quantity = 1);
        Task SetQuantityAsync(int bookId, int quantity);
        Task RemoveAsync(int bookId);
        Task ClearAsync();
    }
}

