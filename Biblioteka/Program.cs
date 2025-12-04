using Biblioteka.Data;
using Biblioteka.Models;
using Biblioteka.Services.Cart;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System;

var builder = WebApplication.CreateBuilder(args);

// Connection string
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=LibraryDb;Trusted_Connection=True;MultipleActiveResultSets=true";

builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<LibraryDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICartService, SessionCartService>();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

// SEED danych testowych
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<LibraryDbContext>();
    db.Database.Migrate();

    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

    var roles = new[] { "Administrator", "Employee", "Reader" };
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }

    var adminEmail = "admin@library.local";
    var admin = await userManager.FindByEmailAsync(adminEmail);
    if (admin == null)
    {
        admin = new ApplicationUser
        {
            UserName = "admin",
            Email = adminEmail,
            EmailConfirmed = true,
            FirstName = "Admin",
            LastName = "System"
        };

        var createResult = userManager.CreateAsync(admin, "Admin!234").GetAwaiter().GetResult();
        await userManager.AddToRoleAsync(admin, "Administrator");
    }

    if (!db.Books.Any())
    {
        var categories = new[]
        {
            new Category { Name = "Informatyka" },
            new Category { Name = "Literatura piękna" },
            new Category { Name = "Historia" }
        };

        db.Categories.AddRange(categories);

        var books = new List<Book>
        {
            new()
            {
                Title = "Programowanie w C# 12",
                Author = "Michał Nowak",
                ISBN = "978-001",
                Category = categories[0],
                Stock = 5,
                Description = "Praktyczny przewodnik po nowościach platformy .NET 8.",
                TableOfContents = "1. Język C#\n2. Platforma .NET\n3. Aplikacje webowe"
            },
            new()
            {
                Title = "Algorytmy i struktury danych",
                Author = "Anna Lis",
                ISBN = "978-002",
                Category = categories[0],
                Stock = 2,
                Description = "Kompendium algorytmów wraz z przykładami implementacji.",
                TableOfContents = "1. Wprowadzenie\n2. Sortowanie\n3. Grafy"
            },
            new()
            {
                Title = "Ballady i romanse",
                Author = "Adam Mickiewicz",
                ISBN = "978-003",
                Category = categories[1],
                Stock = 4,
                Description = "Klasyczny zbiór poezji w nowym wydaniu krytycznym.",
                TableOfContents = "1. Romantyczność\n2. Świtezianka\n3. Lilie"
            },
            new()
            {
                Title = "Historia średniowiecznej Europy",
                Author = "Piotr Malinowski",
                ISBN = "978-004",
                Category = categories[2],
                Stock = 3,
                Description = "Przejrzysty opis kluczowych wydarzeń średniowiecza.",
                TableOfContents = "1. Wczesne średniowiecze\n2. Krucjaty\n3. Odrodzenie"
            },
            new()
            {
                Title = "Architektura systemów rozproszonych",
                Author = "Joanna Bąk",
                ISBN = "978-005",
                Category = categories[0],
                Stock = 1,
                Description = "Projektowanie niezawodnych usług mikroserwisowych.",
                TableOfContents = "1. Podstawy\n2. Komunikacja\n3. Obserwowalność"
            }
        };

        db.Books.AddRange(books);
        db.SaveChanges();
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();


// DEFAULT → Home/Index
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
