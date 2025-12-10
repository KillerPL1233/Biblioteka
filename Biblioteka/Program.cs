using Biblioteka.Models;
using Biblioteka.Data;
using Biblioteka.Services;
using Biblioteka.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.Localization;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// Connection string
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=(localdb)\\mssqllocaldb;Database=LibraryDb;Trusted_Connection=True;MultipleActiveResultSets=true";

builder.Services.AddDbContext<LibraryDbContext>(options =>
    options.UseSqlServer(connectionString));

// Identity configuration
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
    options.SignIn.RequireConfirmedEmail = false;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<LibraryDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// Session for cart
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Localization
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supportedCultures = new[] { "pl", "en", "de" };
    options.SetDefaultCulture("pl")
        .AddSupportedCultures(supportedCultures)
        .AddSupportedUICultures(supportedCultures);
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddControllersWithViews()
    .AddViewLocalization(LanguageViewLocationExpanderFormat.Suffix)
    .AddDataAnnotationsLocalization(options =>
    {
        options.DataAnnotationLocalizerProvider = (type, factory) =>
            factory.Create(typeof(SharedResource));
    });

// Konfiguracja lokalizacji widoków dla kontrolerów Admin
builder.Services.Configure<RazorViewEngineOptions>(options =>
{
    // Dodaj lokalizacje widoków dla kontrolerów Admin na początku listy (wyższy priorytet)
    // {1} = nazwa kontrolera, {0} = nazwa widoku
    options.ViewLocationFormats.Insert(0, "/Views/Admin/{1}/{0}.cshtml");
    options.ViewLocationFormats.Insert(1, "/Views/Admin/{1}/{0}.pl.cshtml");
    options.ViewLocationFormats.Insert(2, "/Views/Admin/{1}/{0}.en.cshtml");
    options.ViewLocationFormats.Insert(3, "/Views/Admin/{1}/{0}.de.cshtml");
});

// Email service (using SMTP)
builder.Services.AddSingleton<IEmailService, EmailService>();
builder.Services.AddScoped<IEmailNotificationService, EmailNotificationService>();

// Background service for email notifications
builder.Services.AddHostedService<EmailNotificationBackgroundService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseStaticFiles();

// Request Localization - MUSI być przed UseRouting, żeby kultura była ustawiona przed routingiem
var supportedCultures = new[] { "pl", "en", "de" };
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture("pl")
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);

// Ustaw provider cookie jako pierwszy (najwyższy priorytet)
localizationOptions.RequestCultureProviders.Clear();
localizationOptions.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider
{
    CookieName = CookieRequestCultureProvider.DefaultCookieName
});
// Dodaj QueryStringRequestCultureProvider jako fallback
localizationOptions.RequestCultureProviders.Add(new QueryStringRequestCultureProvider());

app.UseRequestLocalization(localizationOptions);

// Ustaw kulturę dla wątku przed routingiem - UseRequestLocalization już to robi, ale upewniamy się
app.Use(async (context, next) =>
{
    var requestCultureFeature = context.Features.Get<Microsoft.AspNetCore.Localization.IRequestCultureFeature>();
    if (requestCultureFeature != null)
    {
        var requestCulture = requestCultureFeature.RequestCulture;
        System.Globalization.CultureInfo.CurrentCulture = requestCulture.Culture;
        System.Globalization.CultureInfo.CurrentUICulture = requestCulture.UICulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = requestCulture.Culture;
        System.Threading.Thread.CurrentThread.CurrentUICulture = requestCulture.UICulture;
    }
    await next();
});

// Routing
app.UseRouting();

// Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// Session
app.UseSession();

// SEED danych testowych i ustawień systemowych
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<LibraryDbContext>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var logger = services.GetRequiredService<ILogger<Program>>();
    
    try
    {
        db.Database.Migrate();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Błąd podczas aplikowania migracji.");
        throw;
    }

    // Utwórz role jeśli nie istnieją
    if (!await roleManager.RoleExistsAsync("Administrator"))
        await roleManager.CreateAsync(new IdentityRole("Administrator"));
    if (!await roleManager.RoleExistsAsync("Employee"))
        await roleManager.CreateAsync(new IdentityRole("Employee"));
    if (!await roleManager.RoleExistsAsync("Reader"))
        await roleManager.CreateAsync(new IdentityRole("Reader"));

    // Utwórz domyślnego administratora
    if (!userManager.Users.Any(u => u.UserName == "admin"))
    {
        var admin = new ApplicationUser
        {
            UserName = "admin",
            Email = "admin@biblioteka.pl",
            FirstName = "Admin",
            LastName = "System",
            IsApproved = true
        };
        var result = await userManager.CreateAsync(admin, "Admin123!");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(admin, "Administrator");
        }
    }

    // Utwórz domyślne ustawienia systemowe (tylko jeśli tabela istnieje)
    try
    {
        var pendingMigrations = db.Database.GetPendingMigrations().ToList();
        if (pendingMigrations.Any())
        {
            logger.LogWarning($"Istnieją oczekujące migracje: {string.Join(", ", pendingMigrations)}. Uruchom 'Update-Database' przed inicjalizacją danych.");
        }
        else
        {
            // Spróbuj zainicjalizować ustawienia - jeśli tabela nie istnieje, zostanie złapany wyjątek
            try
            {
                var settingsCount = await db.SystemSettings.CountAsync();
                if (settingsCount == 0)
                {
                    await db.SystemSettings.AddRangeAsync(new[]
                    {
                        new SystemSettings { Key = "MaxBooksPerUser", Value = "5", Description = "Maksymalna liczba jednocześnie wypożyczonych książek" },
                        new SystemSettings { Key = "MaxWaitingBooks", Value = "3", Description = "Maksymalna liczba książek oczekujących na odbiór" },
                        new SystemSettings { Key = "PickupTimeLimitDays", Value = "7", Description = "Czas na odebranie książki (dni)" },
                        new SystemSettings { Key = "MaxRentalDays", Value = "30", Description = "Maksymalny czas wypożyczenia (dni)" },
                        new SystemSettings { Key = "FinePerDay", Value = "2.00", Description = "Kara za dzień przetrzymywania (PLN)" },
                        new SystemSettings { Key = "ReminderDaysBeforePickup", Value = "1", Description = "Liczba dni przed terminem odbioru na przypomnienie" },
                        new SystemSettings { Key = "RentalPeriodDays", Value = "30", Description = "Okres wypożyczenia (dni)" }
                    });
                    await db.SaveChangesAsync();
                    logger.LogInformation("Domyślne ustawienia systemowe zostały zainicjalizowane.");
                }
            }
            catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
            {
                // Tabela nie istnieje - to jest OK, migracje mogą nie być zastosowane
                logger.LogWarning("Tabela SystemSettings nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.");
            }
        }
    }
    catch (Microsoft.Data.SqlClient.SqlException sqlEx) when (sqlEx.Number == 208) // Invalid object name
    {
        logger.LogWarning("Tabela SystemSettings nie istnieje. Uruchom 'Update-Database' aby zastosować migracje.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Błąd podczas inicjalizacji ustawień systemowych. Upewnij się, że migracje zostały zastosowane.");
    }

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

// Mapowanie kontrolerów i routy - MUSI być na końcu
app.MapControllers();

// Routing dla kontrolerów Admin (przed domyślnym routingiem)
app.MapControllerRoute(
    name: "admin-books",
    pattern: "Admin/AdminBooks/{action=Index}/{id?}",
    defaults: new { controller = "AdminBooks" }
);

app.MapControllerRoute(
    name: "admin-users",
    pattern: "Admin/AdminUsers/{action=Index}/{id?}",
    defaults: new { controller = "AdminUsers" }
);

app.MapControllerRoute(
    name: "admin-rentals",
    pattern: "Admin/AdminRentals/{action=Index}/{id?}",
    defaults: new { controller = "AdminRentals" }
);

app.MapControllerRoute(
    name: "admin-settings",
    pattern: "Admin/AdminSettings/{action=Index}/{id?}",
    defaults: new { controller = "AdminSettings" }
);

app.MapControllerRoute(
    name: "admin-messages",
    pattern: "Admin/AdminMessages/{action=Index}/{id?}",
    defaults: new { controller = "AdminMessages" }
);

app.MapControllerRoute(
    name: "admin-categories",
    pattern: "Admin/AdminCategories/{action=Index}/{id?}",
    defaults: new { controller = "AdminCategories" }
);

app.MapControllerRoute(
    name: "admin-tags",
    pattern: "Admin/AdminTags/{action=Index}/{id?}",
    defaults: new { controller = "AdminTags" }
);

app.MapControllerRoute(
    name: "admin",
    pattern: "Admin/{action=Index}/{id?}",
    defaults: new { controller = "Admin" }
);

app.MapControllerRoute(
    name: "language",
    pattern: "Language/{action=SetLanguage}",
    defaults: new { controller = "Language", action = "SetLanguage" }
);

app.MapControllerRoute(
    name: "theme",
    pattern: "Theme/{action=SetTheme}",
    defaults: new { controller = "Theme" }
);

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
