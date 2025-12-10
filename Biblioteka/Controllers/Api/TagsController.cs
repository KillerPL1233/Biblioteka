using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Biblioteka.Controllers.Api
{
    [ApiController]
    [Route("api/[controller]")]
    public class TagsController : ControllerBase
    {
        private readonly LibraryDbContext _db;

        public TagsController(LibraryDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Pobiera wszystkie tagi
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var tags = await _db.Tags
                .OrderBy(t => t.Name)
                .ToListAsync();
            return Ok(tags);
        }

        /// <summary>
        /// Pobiera tag wraz z liczbą książek
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id)
        {
            var tag = await _db.Tags
                .Include(t => t.BookTags)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tag == null)
                return NotFound();

            return Ok(new
            {
                tag.Id,
                tag.Name,
                BookCount = tag.BookTags?.Count ?? 0
            });
        }

        /// <summary>
        /// Pobiera wszystkie książki z danym tagiem
        /// </summary>
        [HttpGet("{id:int}/books")]
        public async Task<IActionResult> GetBooks(int id)
        {
            var tag = await _db.Tags.FindAsync(id);
            if (tag == null)
                return NotFound();

            var books = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .Where(b => b.BookTags.Any(bt => bt.TagId == id))
                .ToListAsync();

            return Ok(books);
        }

        /// <summary>
        /// Pobiera książki z wieloma tagami (AND - wszystkie tagi muszą być przypisane)
        /// </summary>
        [HttpPost("books")]
        public async Task<IActionResult> GetBooksByTags([FromBody] int[] tagIds)
        {
            if (tagIds == null || tagIds.Length == 0)
                return BadRequest("Podaj przynajmniej jeden tag");

            var books = await _db.Books
                .Include(b => b.Category)
                .Include(b => b.BookTags)
                    .ThenInclude(bt => bt.Tag)
                .Where(b => tagIds.All(tagId => b.BookTags.Any(bt => bt.TagId == tagId)))
                .ToListAsync();

            return Ok(books);
        }
    }
}



