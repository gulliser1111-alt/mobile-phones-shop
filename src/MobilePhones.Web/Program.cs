using Microsoft.AspNetCore.Authentication.Cookies;
using MobilePhones.App.Data;
using MobilePhones.App.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Denied";
    });
builder.Services.AddAuthorization();

// Подключение к SQLite — на каждый HTTP-запрос свое (потокобезопасность).
var dbPath = builder.Configuration.GetValue<string>("DatabasePath")
             ?? Path.Combine(builder.Environment.ContentRootPath, "mobilephones.db");
builder.Services.AddScoped(_ => Database.Connect(dbPath));
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<SaleService>();
builder.Services.AddScoped<SupplyService>();
builder.Services.AddScoped<ReportService>();

var app = builder.Build();

// Инициализация БД: схема + тестовые данные при первом запуске.
using (var scope = app.Services.CreateScope())
{
    var conn = scope.ServiceProvider.GetRequiredService<Microsoft.Data.Sqlite.SqliteConnection>();
    if (Db.Long(conn, "SELECT COUNT(*) FROM users") == 0)
        Database.Seed(conn);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
