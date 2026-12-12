using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinik.Data;
using VeterinerKlinik.Models;
using VeterinerKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Kültür (dil) ayarı ----------
// Tarih ve gün adları Türkçe olsun (tr-TR), ama ondalık ayırıcı nokta olsun.
// Sebep: HTML number input'ları ve jQuery Validation sayıları "750.50" biçiminde gönderir;
// tr-TR'de nokta binlik ayırıcı olduğu için "750.50" yanlışlıkla 75050 okunurdu.
var kultur = (CultureInfo)CultureInfo.GetCultureInfo("tr-TR").Clone();
kultur.NumberFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
CultureInfo.DefaultThreadCurrentCulture = kultur;
CultureInfo.DefaultThreadCurrentUICulture = kultur;

// ---------- Veritabanı ----------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("'DefaultConnection' bağlantı dizesi bulunamadı.");
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// ---------- Identity (üyelik ve roller) ----------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Hocanın verdiği admin şifresi "sau" olduğu için şifre kuralları gevşetildi
        options.Password.RequiredLength = 3;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false; // e-posta doğrulaması yok
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// Giriş yapmamış kullanıcı yetkili bir sayfaya girerse giriş sayfasına,
// rolü yetmeyen kullanıcı ise "erişim engellendi" sayfasına yönlendirilir
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Hesap/Giris";
    options.LogoutPath = "/Hesap/Cikis";
    options.AccessDeniedPath = "/Hesap/ErisimEngellendi";
});

builder.Services.AddControllersWithViews();

// ---------- Servis katmanı ----------
// İş kuralları burada; MVC, REST API ve MCP aynı servisleri kullanır.
builder.Services.AddScoped<EvcilHayvanServisi>();
builder.Services.AddScoped<FotografServisi>();
builder.Services.AddScoped<RandevuServisi>();

var app = builder.Build();

// Uygulama açılırken bekleyen migration'lar uygulanır, roller ve admin hesabı oluşturulur
await BaslangicVerisi.OlusturAsync(app.Services);

// ---------- HTTP istek hattı ----------
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// 404 gibi hata kodlarında boş sayfa yerine Türkçe hata sayfası göster
app.UseStatusCodePagesWithReExecute("/Home/Durum/{0}");

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication(); // Kim olduğunu belirle (çerez)
app.UseAuthorization();  // Neye yetkisi olduğunu kontrol et (rol)

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
