using Biblioteka.Models;
using Biblioteka.Data;
using Biblioteka.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

// Connection string
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=LibraryDb;Trusted_Connection=True;MultipleActiveResultSets=true";

builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlServer(connectionString));

// Identity configuration
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Konfiguracja opcjonalna - można dostosować
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
})
.AddEntityFrameworkStores<LibraryDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddControllersWithViews();

// Register services
builder.Services.AddScoped<RentalService>();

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

// Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// DEFAULT → Home/Index
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
