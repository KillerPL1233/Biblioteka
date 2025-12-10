using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Biblioteka.ViewControllers.Books
{
    public class BooksController : Controller
    {
        private readonly LibraryDbContext _db;

        public BooksController(LibraryDbContext db)
        {
            _db = db;
        }

        // Lista książek
        public async Task<IActionResult> Index(int? categoryId, int[] tagIds)
        {
            var query = _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .AsQueryable();

            // Filtrowanie po kategorii (z podkategoriami)
            if (categoryId.HasValue)
            {
                var categoryIds = new List<int> { categoryId.Value };
                categoryIds.AddRange(GetAllSubcategoryIds(categoryId.Value));
                query = query.Where(b => categoryIds.Contains(b.CategoryId));
            }

            // Filtrowanie po tagach (AND - wszystkie tagi muszą być przypisane)
            if (tagIds != null && tagIds.Length > 0)
            {
                query = query.Where(b => tagIds.All(tagId => b.BookTags.Any(bt => bt.TagId == tagId)));
            }

            var books = await query.ToListAsync();

            // Pobierz kategorie dla drzewa i tagi dla filtra
            // Najpierw pobierz wszystkie kategorie
            var allCategories = await _db.Categories.ToListAsync();
            
            // Zbuduj drzewo w pamięci
            var categories = allCategories
                .Where(c => c.ParentCategoryId == null)
                .ToList();
            
            // Rekurencyjnie przypisz dzieci
            foreach (var category in categories)
            {
                LoadCategoryChildren(category, allCategories);
            }

            var tags = await _db.Tags
                .OrderBy(t => t.Name)
                .ToListAsync();

            ViewBag.Categories = categories;
            ViewBag.Tags = tags;
            ViewBag.SelectedCategoryId = categoryId;
            ViewBag.SelectedTagIds = tagIds ?? Array.Empty<int>();

            return View(books);
        }

        private List<int> GetAllSubcategoryIds(int categoryId)
        {
            var subcategoryIds = new List<int>();
            var directChildren = _db.Categories
                .Where(c => c.ParentCategoryId == categoryId)
                .Select(c => c.Id)
                .ToList();

            foreach (var childId in directChildren)
            {
                subcategoryIds.Add(childId);
                subcategoryIds.AddRange(GetAllSubcategoryIds(childId));
            }

            return subcategoryIds;
        }

        private void LoadCategoryChildren(Category category, List<Category> allCategories)
        {
            category.Children = allCategories
                .Where(c => c.ParentCategoryId == category.Id)
                .ToList();

            foreach (var child in category.Children)
            {
                LoadCategoryChildren(child, allCategories);
            }
        }

        // Szczegóły książki
        public async Task<IActionResult> Details(int id)
        {
            var book = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .Include(b => b.Files)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null)
                return NotFound();

            return View(book);
        }

        // Wyszukiwanie z operatorami logicznymi
        [HttpGet]
        public async Task<IActionResult> Search(string query, string operatorType = "AND")
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                ViewBag.Books = new List<Book>();
                return View();
            }

            var books = await SearchBooks(query, operatorType);
            ViewBag.Books = books;
            ViewBag.Query = query;
            ViewBag.OperatorType = operatorType;

            // Zapisz wyszukiwanie jeśli użytkownik jest zalogowany (tylko jeśli są wyniki)
            if (User.Identity?.IsAuthenticated == true && books.Any())
            {
                var userId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
                var searchHistory = new SearchHistory
                {
                    ApplicationUserId = userId,
                    Query = query,
                    SavedAt = DateTime.Now,
                    SearchResultsJson = System.Text.Json.JsonSerializer.Serialize(books.Select(b => new { b.Id, b.Title, b.Author }))
                };
                _db.SearchHistories.Add(searchHistory);
                await _db.SaveChangesAsync();
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSearch(string query, string operatorType)
        {
            if (!User.Identity?.IsAuthenticated == true)
                return Unauthorized();

            var userId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
            var books = await SearchBooks(query, operatorType);
            
            var searchHistory = new SearchHistory
            {
                ApplicationUserId = userId,
                Query = query,
                SavedAt = DateTime.Now,
                SearchResultsJson = System.Text.Json.JsonSerializer.Serialize(books.Select(b => new { b.Id, b.Title, b.Author }))
            };
            _db.SearchHistories.Add(searchHistory);
            await _db.SaveChangesAsync();

            return RedirectToAction("SearchHistory", "Account");
        }

        private async Task<List<Book>> SearchBooks(string query, string operatorType)
        {
            var terms = query.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim().ToLower())
                .Where(t => !string.IsNullOrEmpty(t))
                .ToList();

            if (terms.Count == 0)
                return new List<Book>();

            var allBooks = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .ToListAsync();

            IQueryable<Book> resultQuery = _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag);

            if (operatorType == "OR")
            {
                // OR - książka musi spełniać przynajmniej jeden warunek
                resultQuery = resultQuery.Where(b =>
                    terms.Any(term =>
                        b.Title.ToLower().Contains(term) ||
                        b.Author.ToLower().Contains(term) ||
                        b.ISBN.ToLower().Contains(term) ||
                        b.Description.ToLower().Contains(term)));
            }
            else if (operatorType == "NOT")
            {
                // NOT - książka nie może spełniać żadnego warunku
                resultQuery = resultQuery.Where(b =>
                    !terms.Any(term =>
                        b.Title.ToLower().Contains(term) ||
                        b.Author.ToLower().Contains(term) ||
                        b.ISBN.ToLower().Contains(term) ||
                        b.Description.ToLower().Contains(term)));
            }
            else // AND (domyślnie)
            {
                // AND - książka musi spełniać wszystkie warunki
                foreach (var term in terms)
                {
                    resultQuery = resultQuery.Where(b =>
                        b.Title.ToLower().Contains(term) ||
                        b.Author.ToLower().Contains(term) ||
                        b.ISBN.ToLower().Contains(term) ||
                        b.Description.ToLower().Contains(term));
                }
            }

            return await resultQuery.ToListAsync();
        }
    }
}
