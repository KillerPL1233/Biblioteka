using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Biblioteka.Services.Cart
{
    public class SessionCartService : ICartService
    {
        private const string CartSessionKey = "cart:books";
        private readonly IHttpContextAccessor _httpContextAccessor;

        public SessionCartService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public Task<IReadOnlyDictionary<int, int>> GetItemsAsync()
        {
            var session = GetSession();
            var payload = session.GetString(CartSessionKey);
            if (string.IsNullOrWhiteSpace(payload))
            {
                return Task.FromResult<IReadOnlyDictionary<int, int>>(new Dictionary<int, int>());
            }

            var items = JsonSerializer.Deserialize<Dictionary<int, int>>(payload) ?? new Dictionary<int, int>();
            return Task.FromResult<IReadOnlyDictionary<int, int>>(items);
        }

        public async Task AddAsync(int bookId, int quantity = 1)
        {
            if (quantity <= 0)
            {
                return;
            }

            var items = new Dictionary<int, int>(await GetItemsAsync());
            if (items.TryGetValue(bookId, out var current))
            {
                items[bookId] = current + quantity;
            }
            else
            {
                items[bookId] = quantity;
            }

            Save(items);
        }

        public async Task SetQuantityAsync(int bookId, int quantity)
        {
            var items = new Dictionary<int, int>(await GetItemsAsync());

            if (quantity <= 0)
            {
                if (items.Remove(bookId))
                {
                    Save(items);
                }
                return;
            }

            items[bookId] = quantity;
            Save(items);
        }

        public async Task RemoveAsync(int bookId)
        {
            var items = new Dictionary<int, int>(await GetItemsAsync());
            if (items.Remove(bookId))
            {
                Save(items);
            }
        }

        public Task ClearAsync()
        {
            var session = GetSession();
            session.Remove(CartSessionKey);
            return Task.CompletedTask;
        }

        private ISession GetSession()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            if (session == null)
            {
                throw new InvalidOperationException("Session is not available.");
            }

            return session;
        }

        private void Save(IDictionary<int, int> items)
        {
            var session = GetSession();
            session.SetString(CartSessionKey, JsonSerializer.Serialize(items));
        }
    }
}
