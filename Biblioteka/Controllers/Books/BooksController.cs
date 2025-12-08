using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
    }
}
