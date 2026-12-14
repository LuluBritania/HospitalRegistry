using System.Globalization;
using HospitalRegistry.Data;
using HospitalRegistry.Models;
using HospitalRegistry.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Українська культура: назви днів тижня, формат дат
var culture = new CultureInfo("uk-UA");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebApplication.CreateBuilder(args);

// MVC + автоматична перевірка антифорджері-токена в усіх POST-формах (захист від CSRF)
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

// Підключення до MS SQL Server через Entity Framework Core
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// Налаштування системи з appsettings.json (розділ "Registry")
builder.Services.Configure<RegistrySettings>(builder.Configuration.GetSection("Registry"));
var settings = builder.Configuration.GetSection("Registry").Get<RegistrySettings>() ?? new RegistrySettings();

// Сервіс бізнес-логіки розкладу
builder.Services.AddScoped<ScheduleService>();

// Автентифікація через cookie
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(settings.SessionHours);
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// Створення БД (якщо її ще немає) та заповнення тестовими даними
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    DbSeeder.Seed(db, scope.ServiceProvider.GetRequiredService<ScheduleService>(), settings);
}

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Home/Error");

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
