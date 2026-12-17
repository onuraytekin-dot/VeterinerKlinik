using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using VeterinerKlinik.Mcp;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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

    // REST API isteklerinde HTML sayfasına yönlendirme yerine 401 / 403 kodu döndür
    options.Events.OnRedirectToLogin = ctx => ApiIstegiMi(ctx.Request)
        ? Durum(ctx.Response, StatusCodes.Status401Unauthorized, "Bu işlem için giriş yapmalısınız.")
        : Yonlendir(ctx);
    options.Events.OnRedirectToAccessDenied = ctx => ApiIstegiMi(ctx.Request)
        ? Durum(ctx.Response, StatusCodes.Status403Forbidden, "Bu işlem için yetkiniz yok.")
        : Yonlendir(ctx);

    static Task Yonlendir(Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> ctx)
    {
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    }
    static Task Durum(HttpResponse response, int kod, string mesaj)
    {
        response.StatusCode = kod;
        return response.WriteAsJsonAsync(new VeterinerKlinik.Models.Dtos.HataDto(mesaj));
    }
});

// ---------- Kişisel erişim anahtarı ile kimlik doğrulama (MCP ve REST API için) ----------
// "Authorization: Bearer vk_..." başlığı varsa anahtar doğrulanır, yoksa her zamanki gibi çerez kullanılır.
const string CerezVeyaAnahtar = "CerezVeyaAnahtar";
builder.Services.AddAuthentication(o =>
    {
        o.DefaultAuthenticateScheme = CerezVeyaAnahtar;
        o.DefaultChallengeScheme = CerezVeyaAnahtar;
        o.DefaultForbidScheme = CerezVeyaAnahtar;
    })
    .AddScheme<AuthenticationSchemeOptions, ErisimAnahtariKimlikDogrulama>(ErisimAnahtariKimlikDogrulama.Sema, null)
    .AddPolicyScheme(CerezVeyaAnahtar, "Çerez veya erişim anahtarı", o =>
        o.ForwardDefaultSelector = ctx =>
            ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? ErisimAnahtariKimlikDogrulama.Sema
                : IdentityConstants.ApplicationScheme);

builder.Services.AddControllersWithViews(o =>
    {
        // Model bağlama (tür dönüşümü) hata mesajları Türkçe olsun. Örn. ?durum=abc veya "kilo": "x"
        var m = o.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}' değeri {alan} için geçerli değil.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
        m.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için girilen değer geçerli değil.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Girilen değer geçerli değil.");
        m.SetValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
        m.SetValueMustBeANumberAccessor(alan => $"{alan} alanı sayı olmalıdır.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "Bu alan sayı olmalıdır.");
        m.SetValueMustNotBeNullAccessor(deger => $"'{deger}' değeri boş olamaz.");
        m.SetMissingBindRequiredValueAccessor(alan => $"{alan} değeri eksik.");
        m.SetMissingKeyOrValueAccessor(() => "Değer eksik.");
        m.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi (JSON) boş olamaz.");
    })
    .AddJsonOptions(o =>
    {
        // Randevu durumu JSON'da sayı (0, 1...) yerine ad ("Bekliyor", "Onaylandi") olarak yazılsın
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // Türkçe karakterler ve tırnaklar ç, " gibi kaçış dizilerine çevrilmeden okunaklı yazılsın.
        // (JSON yalnızca API yanıtı olarak gönderiliyor, HTML içine gömülmüyor; bu yüzden güvenli.)
        o.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        // API doğrulama hatası (400) cevabı Türkçe olsun. JSON hiç okunamadıysa
        // (bozuk JSON) teknik ayrıştırıcı mesajı yerine sade bir açıklama döner.
        o.InvalidModelStateResponseFactory = baglam =>
        {
            var durum = baglam.ModelState;
            var bozukJson = durum.TryGetValue("$", out var kok) && kok.Errors.Count > 0;
            var hatalar = bozukJson
                ? new Dictionary<string, string[]> { ["json"] = ["İstek gövdesi geçerli bir JSON değil."] }
                : durum.Where(x => x.Value!.Errors.Count > 0)
                       .ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray());
            return new BadRequestObjectResult(new ValidationProblemDetails(hatalar)
            {
                Title = "Gönderilen veriler geçerli değil.",
                Status = StatusCodes.Status400BadRequest,
            });
        };
    });

// ---------- Servis katmanı ----------
// İş kuralları burada; MVC, REST API ve MCP aynı servisleri kullanır.
builder.Services.AddScoped<EvcilHayvanServisi>();
builder.Services.AddScoped<FotografServisi>();
builder.Services.AddScoped<RandevuServisi>();
builder.Services.AddScoped<KlinikServisi>();
builder.Services.AddScoped<ErisimAnahtariServisi>();

// ---------- MCP sunucusu ----------
// Yapay zekâ istemcileri /mcp adresinden bağlanır (Streamable HTTP). Durumsuz (stateless) çalışır:
// her istek kendi erişim anahtarıyla gelir ve ayrı ayrı doğrulanır.
builder.Services.AddHttpContextAccessor(); // araçların isteği yapan kullanıcıyı öğrenmesi için
builder.Services.AddMcpServer(o =>
    {
        o.ServerInfo = new() { Name = "veteriner-klinik", Version = "1.0.0" };
        o.ServerInstructions =
            "Veteriner kliniği asistanı. Kullanıcı yalnızca kendi evcil hayvanlarını ve randevularını görür. " +
            "Hizmet/hekim adlarını bilmiyorsan önce klinik_bilgisi aracını çağır. Randevu almadan önce uygun_saatler ile boş saatleri kontrol et. " +
            "Tarih ve saatleri kullanıcıya Türkçe biçimde (16.12.2026 Çarşamba 10:00) söyle.";
    })
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<KlinikAraclari>(new JsonSerializerOptions(McpJsonUtilities.DefaultOptions)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Türkçe karakterler okunaklı kalsın
    });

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

// 404 gibi hata kodlarında boş sayfa yerine Türkçe hata sayfası göster.
// REST API istekleri hariç: onlar JSON hata mesajı döndürür, HTML sayfası değil.
app.UseWhen(ctx => !ApiIstegiMi(ctx.Request),
    sayfa => sayfa.UseStatusCodePagesWithReExecute("/Home/Durum/{0}"));

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication(); // Kim olduğunu belirle (çerez)
app.UseAuthorization();  // Neye yetkisi olduğunu kontrol et (rol)

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// MCP uç noktası: YALNIZCA kişisel erişim anahtarıyla (çerezle değil) çağrılabilir
app.MapMcp("/mcp")
    .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = ErisimAnahtariKimlikDogrulama.Sema });

app.Run();

/// <summary>Adres /api veya /mcp ile başlıyorsa makine istemcisidir: HTML sayfası yerine JSON / durum kodu döner.</summary>
static bool ApiIstegiMi(HttpRequest request) =>
    request.Path.StartsWithSegments("/api") || request.Path.StartsWithSegments("/mcp");
