using Biblioteka.Data;
using Biblioteka.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;

namespace Biblioteka.Controllers.Api
{
    [ApiController]
    [Route("api/books/{bookId}/files")]
    public class BookFilesController : ControllerBase
    {
        private readonly LibraryDbContext _db;
        private readonly IWebHostEnvironment _env;
        private const string UploadsFolder = "uploads/books";

        public BookFilesController(LibraryDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        /// <summary>
        /// Pobiera wszystkie pliki dla danej książki
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetFiles(int bookId)
        {
            var book = await _db.Books.FindAsync(bookId);
            if (book == null)
                return NotFound($"Książka o ID {bookId} nie została znaleziona.");

            var files = await _db.BookFiles
                .Where(f => f.BookId == bookId)
                .ToListAsync();

            return Ok(files);
        }

        /// <summary>
        /// Pobiera szczegóły pliku
        /// </summary>
        [HttpGet("{fileId:int}")]
        public async Task<IActionResult> GetFile(int bookId, int fileId)
        {
            var file = await _db.BookFiles
                .FirstOrDefaultAsync(f => f.Id == fileId && f.BookId == bookId);

            if (file == null)
                return NotFound();

            return Ok(file);
        }

        /// <summary>
        /// Dodaje nowy plik do książki
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UploadFile(int bookId, [FromForm] IFormFile file, [FromForm] string description)
        {
            var book = await _db.Books.FindAsync(bookId);
            if (book == null)
                return NotFound($"Książka o ID {bookId} nie została znaleziona.");

            if (file == null || file.Length == 0)
                return BadRequest("Plik nie został przesłany.");

            // Utwórz folder jeśli nie istnieje
            var uploadsPath = Path.Combine(_env.WebRootPath, UploadsFolder, bookId.ToString());
            Directory.CreateDirectory(uploadsPath);

            // Generuj unikalną nazwę pliku
            var fileName = $"{Guid.NewGuid()}_{file.FileName}";
            var filePath = Path.Combine(uploadsPath, fileName);

            // Zapisz plik
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // Zapisz informacje o pliku w bazie danych
            var bookFile = new BookFile
            {
                BookId = bookId,
                FileName = file.FileName,
                Url = $"/{UploadsFolder}/{bookId}/{fileName}",
                Description = description ?? string.Empty
            };

            _db.BookFiles.Add(bookFile);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetFile), new { bookId, fileId = bookFile.Id }, bookFile);
        }

        /// <summary>
        /// Usuwa plik z książki
        /// </summary>
        [HttpDelete("{fileId:int}")]
        public async Task<IActionResult> DeleteFile(int bookId, int fileId)
        {
            var file = await _db.BookFiles
                .FirstOrDefaultAsync(f => f.Id == fileId && f.BookId == bookId);

            if (file == null)
                return NotFound();

            // Usuń plik z dysku
            var filePath = Path.Combine(_env.WebRootPath, file.Url.TrimStart('/'));
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            // Usuń rekord z bazy danych
            _db.BookFiles.Remove(file);
            await _db.SaveChangesAsync();

            return NoContent();
        }

        /// <summary>
        /// Pobiera plik (download)
        /// </summary>
        [HttpGet("{fileId:int}/download")]
        public async Task<IActionResult> DownloadFile(int bookId, int fileId)
        {
            var file = await _db.BookFiles
                .FirstOrDefaultAsync(f => f.Id == fileId && f.BookId == bookId);

            if (file == null)
                return NotFound();

            var filePath = Path.Combine(_env.WebRootPath, file.Url.TrimStart('/'));
            if (!System.IO.File.Exists(filePath))
                return NotFound("Plik nie został znaleziony na serwerze.");

            var fileBytes = await System.IO.File.ReadAllBytesAsync(filePath);
            return File(fileBytes, "application/octet-stream", file.FileName);
        }
    }
}

