using Biblioteka.Models;
using Biblioteka.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Connection string
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=LibraryDb;Trusted_Connection=True;MultipleActiveResultSets=true";

builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddControllersWithViews();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

// SEED danych testowych
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<LibraryDbContext>();
    db.Database.Migrate();

    if (!db.Categories.Any())
    {
        var cat = new Category { Name = "Informatyka" };
        db.Categories.Add(cat);
        db.Books.Add(new Book
        {
            Title = "Przykładowa książka",
            Author = "Jan Kowalski",
            ISBN = "978-123",
            Category = cat,
            Stock = 3,
            Description = "Opis przykładowej książki",
            TableOfContents = "Spis treści przykładowej książki"
        });
        db.SaveChanges();
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// DEFAULT → Home/Index
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
