using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Api
{
    [ApiController]
    [Route("api/[controller]")]
    public class CategoriesController : ControllerBase
    {
        private readonly LibraryDbContext _db;

        public CategoriesController(LibraryDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Pobiera wszystkie kategorie w formie drzewa
        /// </summary>
        [HttpGet("tree")]
        public async Task<IActionResult> GetTree()
        {
            // Pobierz wszystkie kategorie
            var allCategories = await _db.Categories.ToListAsync();
            
            // Zbuduj drzewo w pamięci
            var rootCategories = allCategories
                .Where(c => c.ParentCategoryId == null)
                .ToList();
            
            // Rekurencyjnie przypisz dzieci
            foreach (var category in rootCategories)
            {
                LoadCategoryChildren(category, allCategories);
            }

            var tree = rootCategories.Select(c => BuildCategoryTree(c)).ToList();
            return Ok(tree);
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

        /// <summary>
        /// Pobiera wszystkie kategorie (płaska lista)
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var categories = await _db.Categories.ToListAsync();
            return Ok(categories);
        }

        /// <summary>
        /// Pobiera kategorię wraz z dziećmi
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id)
        {
            var category = await _db.Categories
                .Include(c => c.ParentCategory)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
                return NotFound();

            // Załaduj dzieci rekurencyjnie
            var allCategories = await _db.Categories.ToListAsync();
            LoadCategoryChildren(category, allCategories);

            return Ok(category);
        }

        /// <summary>
        /// Pobiera wszystkie książki w danej kategorii (łącznie z podkategoriami)
        /// </summary>
        [HttpGet("{id:int}/books")]
        public async Task<IActionResult> GetBooks(int id, [FromQuery] bool includeSubcategories = true)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            var categoryIds = new List<int> { id };
            
            if (includeSubcategories)
            {
                // Pobierz wszystkie ID podkategorii rekurencyjnie
                categoryIds.AddRange(GetAllSubcategoryIds(id));
            }

            var books = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .Where(b => categoryIds.Contains(b.CategoryId))
                .ToListAsync();

            return Ok(books);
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

        private object BuildCategoryTree(Category category)
        {
            return new
            {
                category.Id,
                category.Name,
                category.ParentCategoryId,
                Children = category.Children?.Select(c => BuildCategoryTree(c)).ToList() ?? new List<object>()
            };
        }
    }
}

